param(
    [ValidateSet('x64')][string]$Platform = 'x64',
    [string]$ManifestPath,
    [Parameter(Mandatory)][string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'

$output = [IO.Directory]::CreateDirectory($OutputDirectory).FullName
$repo = Split-Path -Parent $PSScriptRoot

if (!$ManifestPath) {
    $ManifestPath = "$repo\Package.appxmanifest"
}

$tools = $env:SNAPCOPY_VCTOOLS_PATH

if (!$tools) {
    $locator = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    $vs = & $locator -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath

    $msvc = if ($vs) {
        "$vs\VC\Tools\MSVC"
    } else {
        "$repo\bin\NativeTools\Contents\VC\Tools\MSVC"
    }

    if (Test-Path -LiteralPath $msvc) {
        $tools = Get-ChildItem -LiteralPath $msvc -Directory | Sort-Object { [version]$_.Name } -Descending |
            Select-Object -First 1 -ExpandProperty FullName
    }
}

if (!$tools -or !(Test-Path -LiteralPath "$tools\bin\Hostx64\x64\cl.exe")) {
    throw 'Install MSVC v143 x64/x86 or set SNAPCOPY_VCTOOLS_PATH to the MSVC version directory.'
}

function ConvertTo-CppString([string]$Value) {

    return $Value.Replace('\', '\\').Replace('"', '\"')
}

$manifest = [xml](Get-Content -LiteralPath $ManifestPath -Raw -Encoding UTF8)
$id = $manifest.Package.Identity
$version = ([version]$id.Version).ToString(4)

$header = @"
#define SNAPCOPY_PACKAGE_NAME L"$(ConvertTo-CppString $id.Name)"
#define SNAPCOPY_PACKAGE_PUBLISHER L"$(ConvertTo-CppString $id.Publisher)"
#define SNAPCOPY_APPLICATION_ID L"$(ConvertTo-CppString $manifest.Package.Applications.Application.Id)"
#define SNAPCOPY_VERSION $($version.Replace('.', ','))
#define SNAPCOPY_VERSION_STRING "$version"

"@

[IO.File]::WriteAllText("$output\PackageIdentity.h", $header)

$sdk = "${env:ProgramFiles(x86)}\Windows Kits\10"
$sdkVersion = '10.0.19041.0'

& "$sdk\bin\$sdkVersion\x64\rc.exe" /nologo /I $output /I "$repo\Assets" "/fo$output\SnapCopy.res" "$PSScriptRoot\SnapCopy.rc"

if ($LASTEXITCODE) {
    exit $LASTEXITCODE
}

$arguments = @(
    '/nologo', '/utf-8', '/std:c++17', '/EHsc', '/W4', '/WX', '/O2', '/MT', '/LD', '/DUNICODE', '/D_UNICODE'
    "/I$tools\include", "/I$output"

    foreach ($part in 'ucrt', 'shared', 'um', 'winrt') {
        "/I$sdk\Include\$sdkVersion\$part"
    }

    "/Fo$output\ShareCommand.obj", "$PSScriptRoot\ShareCommand.cpp", "$output\SnapCopy.res"
    '/link', "/DEF:$PSScriptRoot\SnapCopy.ShellExtension.def", "/OUT:$output\SnapCopy.ShellExtension.dll"
    "/IMPLIB:$output\SnapCopy.ShellExtension.lib", '/DYNAMICBASE', '/NXCOMPAT'
    "/LIBPATH:$tools\lib\x64", "/LIBPATH:$sdk\Lib\$sdkVersion\ucrt\x64", "/LIBPATH:$sdk\Lib\$sdkVersion\um\x64"
    'ole32.lib', 'shell32.lib', 'shlwapi.lib', 'user32.lib', 'runtimeobject.lib'
)

& "$tools\bin\Hostx64\x64\cl.exe" @arguments

if ($LASTEXITCODE) {
    exit $LASTEXITCODE
}
