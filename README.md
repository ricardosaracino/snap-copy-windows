# Snap Copy for Windows

Send files from your Windows PC or receive them from a phone or another device. Scan a QR code or copy a link. Choose Secure Copy when you want to protect the files with a separate key. No account is required.

**[Download Snap Copy for Windows from the Microsoft Store](https://apps.microsoft.com/detail/9N5R51NHG5RN)** · [Share files](#share-files) · [Receive files](#receive-files) · [Architecture](#architecture) · [Install from source](#install-from-source) · [Store build](#microsoft-store-build) · [Support](mailto:support@snapcopy.cc)

[Privacy policy](PRIVACY.md) · [MIT license](LICENSE) · [Agent guide](AGENTS.md) · [Changelog](CHANGES.md)

<table>
  <tr>
    <td>
      <a href="docs/store/01-choose-files.png">
        <img src="docs/store/01-choose-files.png" alt="Snap Copy with the Send with Standard Copy menu and Choose files below the drop area" />
      </a>
    </td>
    <td>
      <a href="docs/store/02-review-files.png">
        <img src="docs/store/02-review-files.png" alt="One sender list with thumbnails, upload totals, Burn all and delete controls" />
      </a>
    </td>
  </tr>
  <tr>
    <td>
      <a href="docs/store/03-photo-preview.png">
        <img src="docs/store/03-photo-preview.png" alt="A larger photo preview over the list of selected files" />
      </a>
    </td>
    <td>
      <a href="docs/store/04-uploading-files.png">
        <img src="docs/store/04-uploading-files.png" alt="Cancel, Pause and progress above the files, with upload totals below the main buttons" />
      </a>
    </td>
  </tr>
  <tr>
    <td colspan="2">
      <a href="docs/store/05-ready-to-share.png">
        <img src="docs/store/05-ready-to-share.png" alt="Ready to share dialog over the file list with the QR code, Close and Copy link" />
      </a>
    </td>
  </tr>
</table>

The Store screenshots show [14 sample photos](tests/fixtures/photos/README.md). [See Reverse Copy on Windows](docs/snap-copy-windows.png). The example links and QR codes are inactive.

## Share files

Install [Snap Copy](https://apps.microsoft.com/detail/9N5R51NHG5RN) on **Windows 10 build 17763 or later, or Windows 11, x64**. The Microsoft Store handles updates. Uploads and downloads require an internet connection.

| Where you start   | What to do                                                                                                         |
| ----------------- | ------------------------------------------------------------------------------------------------------------------ |
| Start → Snap Copy | [Drop files into the window](docs/store/01-choose-files.png) or select **Choose files**.                           |
| File Explorer     | Choose **Share with Snap Copy**. For the first batch, choose the copy mode. Further selections join the open link. |
| Windows Share     | Select **Share → Snap Copy**, then choose a copy mode for the new transfer.                                        |

**After approval, files upload as soon as you add them.** Anyone with the current link and, for Secure Copy, the key can access later additions. Select the Snap Copy logo to start a separate transfer before adding files for someone else.

Choose individual files or compress a folder into a ZIP first. Snap Copy lists files from oldest to newest by modification time. It keeps the first file with a given name, ignoring capitalization. Rename one to include both copies.

### Choose who can read the files

| Mode                        | What you send                                 | Who can read the files                          |
| --------------------------- | --------------------------------------------- | ----------------------------------------------- |
| **Standard Copy** (default) | A link or QR code                             | The service and anyone with the link or QR code |
| **Secure Copy**             | A link or QR code, plus a key sent separately | Recipients with both the link and key           |

Open the [transfer menu](docs/transfer-menu.png) at the top right. It shows the current mode, initially **Send with Standard Copy**. Choose **Send with Secure Copy** before adding files. Enter your own key or select **Generate passphrase**. Snap Copy encrypts the files, names and supported image previews on your PC before upload.

**Save the key before copying the link.** With the key visible, press **Ctrl+C** or choose **Copy key**. Paste it into **Confirm key** and select **Continue**. Copying the link replaces the key on the clipboard. Snap Copy cannot recover a lost key. Switching back to **Send with Standard Copy** discards the key after confirmation and ends the current transfer in this window.

<table>
  <tr>
    <td>
      <a href="docs/secure-key.png">
        <img src="docs/secure-key.png" alt="Set a Secure Copy key or generate a passphrase, then confirm the key" />
      </a>
    </td>
    <td>
      <a href="docs/secure-upload.png">
        <img src="docs/secure-upload.png" alt="Secure Copy file list with Cancel, Pause and progress above the rows and totals at the bottom" />
      </a>
    </td>
    <td>
      <a href="docs/secure-ready.png">
        <img src="docs/secure-ready.png" alt="Secure Copy QR dialog with Close and Copy link above the original file list" />
      </a>
    </td>
  </tr>
</table>

### Review and upload

1. Choose a mode before selecting files. On the first upload, review the automatic-upload notice and choose **Upload**. **Cancel** discards the new batch without sending it. An earlier approval for manual uploads won’t start automatic uploads.
2. [Check the list](docs/store/02-review-files.png) as files upload. Hover over a thumbnail for a [larger preview](docs/store/03-photo-preview.png). Add more files with **Choose files**, drag and drop or File Explorer. Snap Copy keeps the same link and key.
3. Leave burn off for repeated downloads. Select a file’s flame or **Burn all** at the top right to remove shared copies after the first confirmed download. A browser may confirm before saving to disk, even if the user cancels the save.
4. Keep the window open. A bar near the bottom shows when Snap Copy is reading your selection. [Upload progress](docs/store/04-uploading-files.png), deletions and burn changes appear above the files without moving the list. Snap Copy retries temporary failures once. Select **Pause** at the top left to [pause the upload](docs/upload-paused.png). **Resume** restarts the interrupted file and skips completed files.
5. Choose **Standard share** or **Secure share** to open [Ready to share](docs/store/05-ready-to-share.png). Scan the QR code or choose **Copy link**. The button shows **Copied** for two seconds after the last copy. Send a Secure Copy key separately. **Close** returns to the list.
6. Check the [uploaded, failed, transferred and burned counts](docs/transfer-status.png) at the bottom of the window. You can still change burn settings for files that haven’t transferred.
7. Select **×** to remove a queued or failed file. For an uploaded file, confirm **Delete** to remove its shared copy from Snap Copy. To revoke the link, select **Delete all** to the left of **Burn all** and confirm. Neither action changes originals or copies already saved by recipients.

To stop uploading, select **Cancel** and then **Stop upload**. Earlier uploads remain available under the same link. **Continue** dismisses the confirmation and preserves the current running or paused state.

### Switch modes or return home

The top-right menu changes modes. The **Snap Copy** logo starts over. Snap Copy [asks before leaving a link](docs/switch-mode.png), stopping an upload or discarding a key. **Cancel** keeps your work. Copy the link before you leave. In Windows Share, choose the mode before uploading and select **Done** to return to the calling app.

### Start another transfer from File Explorer

When no sender session is open, [choose Standard Copy or Secure Copy](docs/new-transfer.png). Enter a key before uploading in Secure Copy.

- **Share with Snap Copy** adds files to the existing sender list when it is open. The current recipients can access these files.
- **Receive with Snap Copy** asks before leaving a sender session. **Continue** stops unfinished uploads and starts receiving in the chosen folder.

To create another link, use the Snap Copy logo first. Files already uploaded remain available through the previous link until they expire, burn or are deleted.

If you cancel Secure Copy key entry, the new selection stays on your PC.

### Check the result

The sender list shows the original size, local expiration date and time, and status below each filename. A gray flame means burn is off. An orange flame means it’s on. The totals below the main buttons use light gray, with a nonzero failure count in red.

- **Uploaded** appears in green when Snap Copy accepts the file.
- **Transferred** appears in green when a recipient’s app confirms a download. Each file counts once. This does not identify the recipient or prove they opened the file.
- A confirmed burn removes the shared row and increments the transferred and burned counts. Your original stays on disk. The counts remain visible after the last shared copy burns.
- **Failed** appears in red with a reason in the affected row. Remove the failed row, correct the problem and add the file again.
- The share button becomes available when Snap Copy can match an upload receipt to an available file. A temporary status error triggers another check.
- Files expire individually, normally after an hour. If a recipient still needs a file, add the original again.

## Receive files

Windows receives files through **Reverse Copy**. The sender can see which files you save. An orange flame means Snap Copy removes the shared copy after Windows confirms the save. Your saved file stays on your PC.

**From File Explorer**, right-click a folder or empty space inside it and choose **Receive with Snap Copy**. Standard Copy opens with that folder as the destination. Nothing is saved until you choose a download action. Switching to Secure Copy keeps the same destination.

1. To start from the app, open the transfer menu at the top right and choose **Receive with Standard Copy** or **Receive with Secure Copy**. The first time you download, select your Windows **Downloads** folder and choose **Use Downloads**. Snap Copy remembers this location for both modes. Files appear directly in Downloads.
2. On the sending device, scan the QR code or open the private upload link from **Copy link**. Choose the files there and start the upload. Keep the Windows app open.
3. For Secure Copy, enter the sender’s key on Windows. Use the eye button to check it, then select **Continue**.
4. Review the files as they arrive. Select a file’s download arrow to save it individually. To save a group, clear the checkboxes for any files you want to skip and choose **Download** or **Sequential**.
5. Check the status under each filename. **Pending** is orange, **Saved** is green and **Failed** is red. **Burned** appears briefly in red before the row disappears. If Windows cannot confirm a save, check the destination before saving again. Use the download arrow to retry a file. If a name is already taken, Windows gives the new file a unique name and keeps the original intact.
6. Once you’ve saved your files, select the **Snap Copy** logo or press **Esc** to close the invitation. Confirm before leaving behind unsaved files. During a download, choose **Cancel** at the top left or press **Esc** to stop the active downloads first.

| Download option                                        | While files are saving                                                                                                                   |
| ------------------------------------------------------ | ---------------------------------------------------------------------------------------------------------------------------------------- |
| [Download](docs/download-active.png) or a file’s arrow | Save up to three files at once. Only the rows being saved are disabled. You can start another file or uncheck a waiting file to skip it. |
| [Sequential](docs/sequential-active.png)               | Save one file at a time in list order. The list and navigation stay locked until the queue finishes or you select **Cancel**.            |

**Keep the invitation private.** Anyone with the receive QR code or link can add, replace or delete files and end the session. The sender’s deadline appears below the instructions on the invitation and above **Key** on the unlock screen. The saved, failed and burned counts appear below **Sequential** and **Download**. During a download, a progress bar stays above the files as you scroll. The bar disappears without shifting the list when the last active download finishes, even if other files are pending. Burned files still count as saved after their rows disappear. The invitation expires within ten minutes. You can still save files until their individual expiry times. The app checks automatically if live updates stop. If you leave before any files arrive, **Cancel** closes the invitation.

<table>
  <tr>
    <td>
      <a href="docs/receive.png">
        <img src="docs/receive.png" alt="Receive files with a private QR code, upload deadline and Copy link button" />
      </a>
    </td>
    <td>
      <a href="docs/receive-unlock.png">
        <img src="docs/receive-unlock.png" alt="Secure Copy instructions explaining that the key stays on this device, with the sender’s deadline above the Key field" />
      </a>
    </td>
    <td>
      <a href="docs/received-files.png">
        <img src="docs/received-files.png" alt="One saved photo and two pending photos, with totals at the bottom and no active download" />
      </a>
    </td>
  </tr>
</table>

If File Explorer sends a new selection while you’re receiving, **Cancel** keeps the session open. **Continue** stops receiving, cancels unfinished downloads and opens the mode chooser for the new selection. Files you’ve already saved stay on your PC.

## Troubleshooting a transfer

| What you see                | What to do                                                                                                                                            |
| --------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------- |
| **Failed** during upload    | Read the error under the file, remove that row and add the original again.                                                                            |
| An error under **Key**      | Check the key with the sender, enter it again and select **Continue**. Keep the key separate from the link.                                           |
| **Failed** under a filename | Check your connection, the destination folder and free space. Select the download arrow on that row to retry. Files marked **Saved** stay on your PC. |

<table>
  <tr>
    <td>
      <a href="docs/upload-error.png">
        <img src="docs/upload-error.png" alt="File upload error in the affected row and a red failure count at the bottom" />
      </a>
    </td>
    <td>
      <a href="docs/receive-key-error.png">
        <img src="docs/receive-key-error.png" alt="Secure Copy with an unlock error below the Key field" />
      </a>
    </td>
    <td>
      <a href="docs/download-errors.png">
        <img src="docs/download-errors.png" alt="Two failed downloads with individual retry arrows, one saved photo and one pending photo" />
      </a>
    </td>
  </tr>
</table>

If the sender replaces or removes a file while it downloads, Snap Copy discards the unfinished copy. Review the refreshed list before choosing the new file. An expired file must be shared again.

## Privacy and upload approval

1. Select **Private by Design** inside the card at the bottom right of the start screen or file list.
2. In **Privacy & sharing**, select **Ask before uploading again** to restore the notice for both modes. Scroll down to see this link if you have saved approval. Choose **Close** to keep your current setting.

<table>
  <tr>
    <td>
      <a href="docs/privacy-start.png">
        <img src="docs/privacy-start.png" width="340" alt="Snap Copy start screen with Private by Design at the bottom right inside the card" />
      </a>
    </td>
    <td>
      <a href="docs/privacy-and-sharing.png">
        <img src="docs/privacy-and-sharing.png" width="340" alt="Privacy and sharing dialog explaining automatic uploads and who can access the files" />
      </a>
    </td>
  </tr>
</table>

Resetting approval changes future prompts and leaves existing uploads in place. Read the [Windows privacy policy](PRIVACY.md) and the [service privacy policy](https://snapcopy.cc/privacy-policy).

## Architecture

[`App`](App.xaml.cs) opens [`PreviewView`](PreviewView.xaml.cs) from Start, the [Explorer commands](ShellExtension/ShareCommand.cpp) or Windows Share. The [packaging manifest](Packaging/Package.appxmanifest) registers `ShareCommand` for files and `ReceiveCommand` for folders and folder backgrounds. Both use `ActivateForFile`. The `SnapCopyReceive` verb passes a single Windows folder to the [preview](PreviewView.xaml), which opens Standard Copy in [`ReceiveView`](ReceiveView.xaml.cs). The preview loads [public limits](TransferSettings.cs) and maintains the [file selection](FileSelection.cs). After [approval](UploadPrivacy.cs), [`Transfer`](Transfer.cs) queues new files for automatic upload. The [queue](UploadQueue.cs) tracks [progress](TransferProgress.cs) and preserves completed files across a pause. The same sender session handles additions, receipt updates and deletion. The [QR dialog](ShareView.xaml) reads the active download link on demand. Closing the dialog leaves the list and session intact.

The [shared header](TransferHeader.xaml) displays the active mode and [handles menu and logo clicks](TransferHeader.xaml.cs) on the start screen, [key setup](SecureKeyView.xaml), sender list and receive screen. The host screen checks for unsaved work before switching.

These screens share an [error section](ErrorSection.xaml) for page messages below the heading or header. Its [presentation logic](ErrorSection.xaml.cs) lists skipped files individually. Upload and download failures stay in the affected rows. Key errors appear under the affected input. File Explorer and Windows Share retain their native error dialogs.

[`PreviewView`](PreviewView.xaml.cs) serializes additions from File Explorer and reuses the open transfer. [`ReceiveView`](ReceiveView.xaml.cs) asks before leaving a receive session. The sender keeps its grants and any Secure Copy key in memory until the transfer ends. The [share dialog](ShareView.xaml.cs) only displays and copies the public link.

[`ReceiveController`](ReceiveController.cs) manages a [`ReceiveSession`](ReceiveSession.cs) and listens for changes through [`TransferEvents`](TransferEvents.cs). Notifications trigger a fresh HTTP check. The [receive screen](ReceiveView.xaml) displays [file rows](ReceiveItem.cs) from the resulting list. [`DownloadQueue`](DownloadQueue.cs) combines individual and bulk requests, schedules each file once and limits concurrent saves. The screen refreshes the listing after the last request finishes. [`TransferApi`](TransferApi.cs) handles the shared file listing and [streams downloads](ReceiveFiles.cs).

Each [`ReceivedFile`](ReceiveFiles.cs) carries the transfer UUID, file UUID and stored filename separately. The controller indexes current files by UUID and tracks the next expiry. [Download progress](ReceiveView.xaml.cs) tracks the bytes saved in the current group of downloads. The counts cover the whole invitation. A burn setting change updates the flame and its description in place. The row keeps its preview, selection and download status. The app still checks the reviewed burn setting before saving. Replacing a file gives it a new UUID, even if the name, size and expiry are identical.

For app sessions, [`DownloadDestination`](DownloadDestination.cs) checks the folder in the [Windows future-access list](https://learn.microsoft.com/en-us/windows/uwp/files/how-to-track-recently-used-files-and-folders#future-access-list) against [the current Downloads path](https://learn.microsoft.com/en-us/uwp/api/windows.storage.userdatapaths.downloads). It opens the folder picker only when a matching grant is unavailable. Explorer sessions use the supplied `StorageFolder`. Both directions draw their codes with [`TransferQr`](TransferQr.cs).

Dashed arrows mark the Secure Copy path.

**Windows entry points**

```mermaid
flowchart TD
  explorer[File Explorer] --> ShareCommand
  explorer -->|Folder or background| ReceiveCommand
  ShareCommand -->|SnapCopyShare| App
  ReceiveCommand -->|SnapCopyReceive| App
  Start --> App
  share[Windows Share] --> App
  App --> PreviewView
  PreviewView -->|Receive mode or folder| ReceiveView
  PreviewView -.-> SecureKeyView
  PreviewView --> FileSelection
  PreviewView --> TransferSettings
  TransferSettings -->|Public limits| TransferApi
```

**Sending and private status**

```mermaid
flowchart TD
  PreviewView --> UploadPrivacy
  PreviewView -->|Approved additions| Transfer
  Transfer --> UploadQueue
  Transfer --> TransferProgress
  Transfer -->|Update rows| FileSelection
  PreviewView -->|Share button| ShareView
  ShareView -->|Read active link| Transfer
  ShareView --> TransferQr
  FileSelection --> SharedFile
  Transfer -->|Upload, change burn or delete| TransferApi
  TransferApi -->|Policy and receipt| SharedFile
  SecureKeyView -.-> SecureTransfer
  Transfer -.-> SecureUpload
  SecureUpload -.-> SecureTransfer
  TransferApi -->|/api/v2| backend[Snap Copy API]
  TransferApi -.->|/api/v2/secure| backend
```

**Receiving and saving**

```mermaid
flowchart TD
  ReceiveView --> ReceiveController
  ReceiveController --> ReceiveSession
  ReceiveView --> TransferQr
  ReceiveView --> ReceiveItem
  ReceiveItem --> ReceivedFile
  ReceiveController --> TransferApi
  ReceiveItem -->|Preview| TransferApi
  TransferApi -->|Listing by UUID| ReceivedFile
  TransferApi -.->|Verify originals and previews| SecureTransfer
  ReceiveView -->|Schedule saves| DownloadQueue
  DownloadQueue -->|Available slot| ReceiveView
  ReceiveView --> DownloadDestination
  DownloadDestination --> FolderPicker
  DownloadDestination --> FutureAccessList
  ReceiveView -->|Destination folder| TransferApi
  TransferApi -->|Save files| StorageFolder
TransferApi -->|Confirm after rename or release a failed download| Claims[Snap Copy API]
```

**Live updates**

```mermaid
flowchart TD
  Transfer -->|Read private status| TransferApi
  ReceiveController -->|Check invitation| ReceiveSession
  TransferApi -->|Receipt ticket| TransferControl
  ReceiveSession -->|Receive ticket| TransferControl
  TransferControl -->|/api/v2/event-tickets| backend[Snap Copy API]
  TransferControl -->|/api/v2/receive| backend
  TransferControl -->|One-use ticket| TransferEvents
  TransferEvents <-->|Ticket and validated events| TransferSocket
  TransferSocket <-->|wss /api/v2/events| backend
  TransferEvents -->|receipt.changed| Transfer
  TransferEvents -->|receive.changed| ReceiveController
```

[`SecureKeyView`](SecureKeyView.xaml.cs) creates a [`SecureTransfer`](SecureTransfer.cs) session. [`SecureUpload`](SecureUpload.cs) stages one encrypted file at a time and prepares optional encrypted WebP previews. A network retry reuses the encrypted filename and prepared bytes. When Windows receives a Secure Copy, [the download code](SecureDownload.cs) unlocks the manifest with the sender’s key. It uses the encrypted `filename` to decrypt the name and authenticate both the original and the preview.

### Requests and download links

Production requests use `https://snapcopy.cc/api/v2`. The initial `GET /environment` loads public limits once per app session. All routes below are relative to that API base. Windows 2.2.0.0 requires a [file UUID](handoffs/file-uuids.md) in every upload receipt and every entry in `files`.

| Operation                   | Standard Copy                                            | Secure Copy                                                     |
| --------------------------- | -------------------------------------------------------- | --------------------------------------------------------------- |
| Create transfer             | `PUT /transfer/{transferUuid}`                           | `PUT /secure/transfer/{transferUuid}`                           |
| Publish encryption settings | —                                                        | `PUT /secure/manifest/{transferUuid}`                           |
| Upload a file               | `POST /upload/{transferUuid}`                            | `POST /secure/upload/{transferUuid}`                            |
| Read private sender status  | `GET /transfer/{transferUuid}/status`                    | `GET /secure/transfer/{transferUuid}/status`                    |
| Change burn settings        | `PUT /transfer/{transferUuid}/burn`                      | `PUT /secure/transfer/{transferUuid}/burn`                      |
| Delete one shared copy      | `DELETE /upload/{transferUuid}/{fileUuid}`               | `DELETE /secure/upload/{transferUuid}/{fileUuid}`               |
| Delete all and revoke link  | `DELETE /transfer/{transferUuid}`                        | `DELETE /secure/transfer/{transferUuid}`                        |
| List available files        | `GET /download/{transferUuid}`                           | `GET /secure/download/{transferUuid}`                           |
| Download a file             | `GET /download/{transferUuid}/{fileUuid}`                | `GET /secure/download/{transferUuid}/{fileUuid}`                |
| Confirm a save              | `POST /transfer/{transferUuid}/claim/{fileUuid}/confirm` | `POST /secure/transfer/{transferUuid}/claim/{fileUuid}/confirm` |
| Release a claim             | `DELETE /transfer/{transferUuid}/claim/{fileUuid}`       | `DELETE /secure/transfer/{transferUuid}/claim/{fileUuid}`       |
| Fetch a preview             | `GET /thumbnail/{transferUuid}/{fileUuid}`               | `GET /secure/thumbnail/{transferUuid}/{fileUuid}`               |
| Read encryption settings    | —                                                        | `GET /secure/manifest/{transferUuid}`                           |
| Recheck the deadline        | `HEAD /transfer/{transferUuid}`                          | `HEAD /secure/transfer/{transferUuid}`                          |

[Sender status](SenderStatus.cs) reconciles the private file list and receipts by file UUID. A transfer grant must include distinct `writeToken` and `receiptToken` values. The write token authorizes uploads, manifest publication, burn changes and deletion. [Transfer](Transfer.cs) queues edits and deletions alongside receipt checks. Both delete requests send an empty body and require HTTP 204. Deleting one file leaves the transfer intact and does not count as a burn. Protected uploads include `X-Snap-Copy-Burn: 1`. All upload responses and file entries require a Boolean `burn` flag. Public listings contain only `files`. Both directions use the same original download and confirmation routes.

[TransferControl](TransferControl.cs) requests a fresh ticket for each connection. [TransferSocket](TransferSocket.cs) opens the WebSocket and checks the subscription ID, event type, epoch and revision. Outgoing transfers use `receipt.changed` and invitations use `receive.changed`.

[TransferEvents](TransferEvents.cs) groups changes over 200 ms and discards pending updates when the connection closes. While the view is active, it retries a lost connection with delays of up to 30 seconds. On subscription and after changes, Windows checks the invitation or reads [private sender status](SenderStatus.cs) over HTTP. A reconnect starts with a fresh check. Updates retain the QR code and selection. Only a confirmed burn receipt counts as a burn.

The app draws the QR code locally from the same public address as **Copy link**, either `/download/{transferUuid}` or `/secure/download/{transferUuid}`. Neither includes a key or sender grant. The window discards browser recovery credentials and clears the remaining tokens when the transfer ends.

### Reverse Copy requests

- `POST /receive` starts a session with mode `standard` or `secure`. The invitation opens `/send/{transferUuid}#<writeToken>` or `/secure/send/{transferUuid}#<writeToken>` on the website. The QR code and copied link include the write token in the URL fragment.
- Windows uses the token as a bearer credential for `GET` and `DELETE /receive/{transferUuid}?mode={mode}` and `POST /event-tickets`. The GET response also supplies a distinct `receiptToken` for the sender. Windows validates it and uses the invitation credential for receive updates. Each WebSocket subscription at `wss://snapcopy.cc/api/v2/events` uses a fresh, single-use ticket. The app rechecks status after subscribing, after changes and when receiving ends. If live updates fail, it checks over HTTP every ten seconds while the view is open, respecting the server’s retry delay.
- Closing the invitation ends write and sender status access. Listings, manifests, previews and downloads use the public read routes above. Each original GET returns `X-Snap-Copy-Claim` and, for protected files only, `X-Snap-Copy-Burn: 1`. Previews never claim a file.
- [ReceiveFiles](ReceiveFiles.cs) verifies the bytes and rechecks the UUID, metadata, burn setting and expiry before renaming the temporary file. It sends the claim header to confirm after the rename or releases the claim on failure or cancellation. A lost confirmation can be retried with the same claim.

## Install from source

Enable Windows Developer Mode for local registration. Install Visual Studio 2022 or Build Tools with UWP C# tools, Windows Application Packaging Project tools, MSVC v143 x64/x86 and Windows SDK 10.0.19041.0. The Store packaging tool and console tests use the .NET 9 SDK.

From the repository root, run this command in Windows PowerShell.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Run-SnapCopy.ps1
```

[Run-SnapCopy.ps1](Run-SnapCopy.ps1) builds the Debug x64 package, registers it for the current user, refreshes Explorer and launches Snap Copy. Run it again to update. Finish any transfers first because registration closes the running app. Use `-NoLaunch` to skip opening the window or `-SkipBuild` to register the last local build. Keep the registered layout in `bin\x64\Debug\PackagedLocal` in place.

For local server testing, start the API on port 3000 and the web app on port 4200, then run the following command.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Run-SnapCopy.ps1 -LocalServer
```

This Debug deployment enables loopback for `SnapCopy.Explorer` and connects directly to `http://localhost:3000` without the web proxy prefix. The event socket uses `ws://localhost:3000/events`. Upload invitations, download links and QR codes open `http://localhost:4200` and work only on the same PC. The upload notice identifies the local server, and the app remembers local approval separately. **Privacy & sharing** describes the Microsoft Store app and links to the [production privacy policy](https://snapcopy.cc/privacy-policy).

The local server build uses `bin\x64\Debug\PackagedLocalServer`. Pass both `-LocalServer` and `-SkipBuild` to reuse that build. Omit `-LocalServer` to return to snapcopy.cc. To remove the development loopback exemption, run `CheckNetIsolation.exe LoopbackExempt -d "-n=$((Get-AppxPackage SnapCopy.Explorer).PackageFamilyName)"`.

The local app (`SnapCopy.Explorer`) and Store app (`SnapCopy.SnapCopy`) have separate settings. Installing both can show duplicate share commands. Check which build you are testing before sharing files.

If Windows reports [`0x80073CFB`](https://learn.microsoft.com/en-us/windows/win32/appxpkg/troubleshooting) during local registration, check `Get-AppxPackage -Name SnapCopy.Explorer | Select-Object Version, IsDevelopmentMode`. A previously installed package with the same identity can block development registration. Finish any transfers and save anything you need before removing that older installation. Uninstalling can clear its local settings.

In Visual Studio, open [snap-copy-windows.sln](snap-copy-windows.sln), select **Debug**, **x64** and **Local Machine**, then deploy **SnapCopy.Package**. To build without registering the app, run this command in Visual Studio 2022 Developer PowerShell.

```powershell
msbuild .\Packaging\SnapCopy.Package.wapproj /restore /p:Configuration=Debug /p:Platform=x64
```

## Development

- Both Explorer commands use `IExplorerCommand` in a Windows COM surrogate. The reserved `.snapcopy` association enables activation without claiming common file types. The [packaging manifest](Packaging/Package.appxmanifest) adds packaged COM registration and `runFullTrust` to the [app contracts](Package.appxmanifest). The [app project](snap-copy-windows.csproj) tracks the manifest content and native build inputs so repeated packaging steps can reuse the commands safely across builds.
- Both modes share [progress tracking](TransferProgress.cs) and a [single retry for temporary failures](UploadRetry.cs). Uploads use a multipart `file` field and an optional encrypted `thumbnail`.
- Secure Copy uses libsodium to wrap a random transfer key with Argon2id and XChaCha20-Poly1305, encrypt filenames and stream 1 MiB records. It publishes the v2 manifest before uploading files.

### Checks

Follow [AGENTS.md](AGENTS.md) for formatting, lint and build checks. Run the offline suites from the repository root.

```powershell
dotnet run --project tests/UploadRetry.Tests
dotnet run --project tests/Transfer.Tests
dotnet run --project tests/ActivationError.Tests
dotnet run --project tests/Packaging.Tests
```

Each suite uses the [shared assertions](tests/Assertions.cs) and prints a count of passing checks. The [sender tests](tests/Transfer.Tests/SenderTests.cs) cover automatic uploads, additions to an open link, cancellation, burn settings, deletion and revocation in both modes. The [receive tests](tests/Transfer.Tests/ReceiveTests.cs) simulate responses locally, including a file expiring during a save, a replacement with the same name and overlapping requests for the same row. No files leave the PC. The other checks cover selection, previews, secure transfers, retries, activation, package manifests, runtime dependencies, checksums and listing files.

To test the Explorer commands before installation, pass a trusted local `.msix` or `.msixupload` to `dotnet run --project tests/ShellExtension.Tests -- --package <path-to-package>`. The [Store guide](docs/store/SUBMISSION.md#validate-and-certify) covers release package checks.

For UI changes, check drag-and-drop, scrolling, file removal, duplicate names, thumbnail placement near the edges, and narrow windows. Try all three entry points. Confirm that canceling the upload notice discards the new batch and sends no files. Confirm that the next approved batch joins the same link and closing the QR dialog keeps the list intact. Try receiving in both modes. Disconnect and reconnect, check that the list recovers automatically, save one file with the download arrow and verify the progress bar disappears while other files stay pending. Repeat with overlapping downloads and **Sequential**. Press **Esc** to return to Start. Use non-sensitive samples for any live test.

## Microsoft Store build

Microsoft Store is the distribution channel for Snap Copy. Use a preview to exercise Store packaging with a separate identity and no Partner Center configuration.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build-Store.ps1 -Preview
```

The [packaging tool](Packaging/Tool/Program.cs) verifies the upload archive and companion test package under `bin\Store\Preview`. It leaves the registered app unchanged. For a release, follow the [submission guide](docs/store/SUBMISSION.md) to configure the reserved identity, review the [listing and seven images](docs/store/LISTING.md#listing-assets), build the upload and complete certification checks.

<a id="credits-and-license"></a>

## License

[MIT License](LICENSE) · Copyright © 2026 Ricardo Saracino

Snap Copy for Windows works with the [web app](https://github.com/ricardosaracino/snap-copy-web) and [API](https://github.com/ricardosaracino/snap-copy-api). The [Windows icons](Assets/README.md) derive from the [web app icon](https://github.com/ricardosaracino/snap-copy-web/blob/main/src/icon.png) under its [MIT license](Assets/LICENSE.txt). See the [artwork guide](docs/README.md) for the Windows, Store and GitHub graphics and the [sample photo list](tests/fixtures/photos/README.md) for photo credits.

The package includes notices for [Open Sans](Licenses/OpenSans.txt), [libsodium](Licenses/libsodium.txt), [WebP](Licenses/WebP.txt), the [English passphrase list](Licenses/Bip39.txt), [QRCoder](Licenses/QRCoder.txt), [.NET](Licenses/DotNet.txt) and [third-party components](Licenses/DotNet-ThirdParty.txt).
