#include <windows.h>
#include <appmodel.h>
#include <shobjidl.h>
#include <shlwapi.h>
#include <strsafe.h>
#include <wrl.h>
#include <wrl/module.h>
#include "PackageIdentity.h"

using namespace Microsoft::WRL;

static HMODULE moduleHandle;

// Both commands activate the same app, regardless of the package identity used for this build.
static HRESULT GetApplicationId(PWSTR appId, size_t capacity) {
    PACKAGE_ID identity = {};

    identity.name = const_cast<PWSTR>(SNAPCOPY_PACKAGE_NAME);
    identity.publisher = const_cast<PWSTR>(SNAPCOPY_PACKAGE_PUBLISHER);

    WCHAR family[PACKAGE_FAMILY_NAME_MAX_LENGTH + 1];
    UINT32 length = ARRAYSIZE(family);
    LONG error = PackageFamilyNameFromId(&identity, &length, family);

    if (error != ERROR_SUCCESS) {
        return HRESULT_FROM_WIN32(error);
    }

    return StringCchPrintfW(appId, capacity, L"%s!%s", family, SNAPCOPY_APPLICATION_ID);
}

template <typename Command, bool receive>
class ExplorerCommand : public RuntimeClass<RuntimeClassFlags<ClassicCom>, IExplorerCommand, IObjectWithSite> {

    ComPtr<IUnknown> site;

    HRESULT GetDestination(IShellItemArray* items, DWORD count, IShellItem** destination) {
        if (count == 1) {
            return items->GetItemAt(0, destination);
        }

        if (count || !site) {
            return E_INVALIDARG;
        }

        // A background click has no selection. Ask the originating Explorer view for its folder.
        ComPtr<IFolderView> view;
        HRESULT result = IUnknown_QueryService(site.Get(), __uuidof(IFolderView), IID_PPV_ARGS(&view));
        if (FAILED(result)) {
            return result;
        }

        ComPtr<IPersistFolder2> folder;
        result = view->GetFolder(IID_PPV_ARGS(&folder));
        if (FAILED(result)) {
            return result;
        }

        PIDLIST_ABSOLUTE pidl = nullptr;
        result = folder->GetCurFolder(&pidl);
        if (SUCCEEDED(result)) {
            result = SHCreateItemFromIDList(pidl, IID_PPV_ARGS(destination));
        }
        CoTaskMemFree(pidl);
        return result;
    }

    HRESULT GetStateAndDestination(IShellItemArray* items, EXPCMDSTATE* state, IShellItem** destination) {
        *state = ECS_HIDDEN;
        DWORD count = 0;
        HRESULT result = items ? items->GetCount(&count) : S_OK;
        if (FAILED(result)) {
            return result;
        }

        // Menu construction must not open files or use the network.
        if constexpr (receive) {
            if (FAILED(GetDestination(items, count, destination))) {
                return S_OK;
            }

            constexpr SFGAOF required = SFGAO_FOLDER | SFGAO_FILESYSTEM;
            SFGAOF attributes = 0;
            result = (*destination)->GetAttributes(required | SFGAO_STREAM, &attributes);
            if (SUCCEEDED(result) && attributes == required) {
                *state = ECS_ENABLED;
            }
        } else if (count) {
            // One query is enough for a single item. A mixed selection must exclude every folder.
            if (count > 1) {
                SFGAOF folders = 0;
                result = items->GetAttributes(SIATTRIBFLAGS_OR, SFGAO_FOLDER, &folders);
                if (FAILED(result) || (folders & SFGAO_FOLDER)) {
                    return result;
                }
            }

            SFGAOF attributes = 0;
            result = items->GetAttributes(SIATTRIBFLAGS_AND, SFGAO_FILESYSTEM | SFGAO_FOLDER, &attributes);
            if (SUCCEEDED(result) && attributes == SFGAO_FILESYSTEM) {
                *state = ECS_ENABLED;
            }
        }

        return FAILED(result) ? result : S_OK;
    }

public:
    IFACEMETHODIMP GetTitle(IShellItemArray*, PWSTR* title) override {

        if (!title) {
            return E_POINTER;
        }

        return SHStrDupW(receive ? L"Receive with Snap Copy" : L"Share with Snap Copy", title);
    }

    IFACEMETHODIMP GetIcon(IShellItemArray*, PWSTR* icon) override {

        if (!icon) {
            return E_POINTER;
        }

        *icon = nullptr;

        WCHAR location[MAX_PATH + 16];
        DWORD length = GetModuleFileNameW(moduleHandle, location, MAX_PATH);

        if (!length || length >= MAX_PATH) {
            return E_FAIL;
        }

        HRESULT result = StringCchCopyW(location + length, ARRAYSIZE(location) - length, L",-101");

        return FAILED(result) ? result : SHStrDupW(location, icon);
    }

    IFACEMETHODIMP GetToolTip(IShellItemArray*, PWSTR* tooltip) override {

        if (!tooltip) {
            return E_POINTER;
        }

        constexpr PCWSTR receiveText = L"Receive files in this folder with Standard Copy.";
        constexpr PCWSTR shareText =
            L"Upload automatically after approval. Files join the current link if a transfer is open.";
        return SHStrDupW(receive ? receiveText : shareText, tooltip);
    }

    IFACEMETHODIMP GetCanonicalName(GUID* name) override {

        if (!name) {
            return E_POINTER;
        }

        *name = __uuidof(Command);

        return S_OK;
    }

    IFACEMETHODIMP GetState(IShellItemArray* items, BOOL, EXPCMDSTATE* state) override {

        if (!state) {
            return E_POINTER;
        }

        ComPtr<IShellItem> destination;
        return GetStateAndDestination(items, state, &destination);
    }

    IFACEMETHODIMP Invoke(IShellItemArray* items, IBindCtx*) override {

        EXPCMDSTATE state;
        ComPtr<IShellItem> destination;
        HRESULT result = GetStateAndDestination(items, &state, &destination);

        if (FAILED(result)) {
            return result;
        }

        if (state != ECS_ENABLED) {
            return E_INVALIDARG;
        }

        ComPtr<IShellItemArray> folderItems;
        if constexpr (receive) {
            result = SHCreateShellItemArrayFromShellItem(destination.Get(), IID_PPV_ARGS(&folderItems));
            if (FAILED(result)) {
                return result;
            }
            items = folderItems.Get();
        }

        WCHAR appId[APPLICATION_USER_MODEL_ID_MAX_LENGTH + 1];
        result = GetApplicationId(appId, ARRAYSIZE(appId));
        if (FAILED(result)) {
            return result;
        }

        ComPtr<IApplicationActivationManager> activation;

        result = CoCreateInstance(
            CLSID_ApplicationActivationManager, nullptr, CLSCTX_LOCAL_SERVER, IID_PPV_ARGS(&activation));

        if (SUCCEEDED(result)) {
            CoAllowSetForegroundWindow(activation.Get(), nullptr);

            DWORD processId;

            // Windows brokers access to the selected files or destination folder.
            result =
                activation->ActivateForFile(appId, items, receive ? L"SnapCopyReceive" : L"SnapCopyShare", &processId);
        }

        if (FAILED(result)) {
            HWND owner = nullptr;

            if (site) {
                IUnknown_GetWindow(site.Get(), &owner);
            }

            constexpr PCWSTR receiveError =
                L"Couldn’t open Snap Copy (0x%08X). Open Snap Copy from Start to receive files.";
            constexpr PCWSTR shareError =
                L"Couldn’t open Snap Copy (0x%08X). Try Share > Snap Copy or check for updates in Microsoft Store.";
            WCHAR message[256];

            StringCchPrintfW(
                message, ARRAYSIZE(message), receive ? receiveError : shareError, static_cast<unsigned int>(result));
            MessageBoxW(owner, message, L"Snap Copy", MB_OK | MB_ICONERROR);
        }

        return result;
    }

    IFACEMETHODIMP GetFlags(EXPCMDFLAGS* flags) override {

        if (!flags) {
            return E_POINTER;
        }

        *flags = ECF_DEFAULT;

        return S_OK;
    }

    IFACEMETHODIMP EnumSubCommands(IEnumExplorerCommand** commands) override {

        if (!commands) {
            return E_POINTER;
        }

        *commands = nullptr;

        return E_NOTIMPL;
    }

    IFACEMETHODIMP SetSite(IUnknown* siteObject) override {

        site = siteObject;

        return S_OK;
    }

    IFACEMETHODIMP GetSite(REFIID iid, void** object) override {

        if (!object) {
            return E_POINTER;
        }

        *object = nullptr;

        return site ? site->QueryInterface(iid, object) : E_FAIL;
    }
};

class __declspec(uuid("f671511c-2c34-4ef6-bafe-de89cff5cb09")) ShareCommand final
    : public ExplorerCommand<ShareCommand, false> {};

class __declspec(uuid("6938ed37-5e2c-4eb5-8287-41ac6330ce4f")) ReceiveCommand final
    : public ExplorerCommand<ReceiveCommand, true> {};

CoCreatableClass(ShareCommand);
CoCreatableClass(ReceiveCommand);

BOOL WINAPI DllMain(HINSTANCE instance, DWORD reason, LPVOID) {

    if (reason == DLL_PROCESS_ATTACH) {
        moduleHandle = instance;
    }

    return TRUE;
}

STDAPI DllGetClassObject(REFCLSID clsid, REFIID iid, void** result) {

    return Module<InProc>::GetModule().GetClassObject(clsid, iid, result);
}

STDAPI DllCanUnloadNow() {

    return Module<InProc>::GetModule().GetObjectCount() == 0 ? S_OK : S_FALSE;
}
