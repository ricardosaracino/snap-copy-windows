param([switch]$SkipBuild, [switch]$NoLaunch, [switch]$LocalServer)

$ErrorActionPreference = 'Stop'

$packageDir = "$PSScriptRoot\bin\x64\Debug\PackagedLocal"

if ($LocalServer) {
    # Never reuse the public-service MSIX when running with -SkipBuild.
    $packageDir += 'Server'
}

if (!$SkipBuild) {
    $locator = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    $vs = & $locator -latest -products '*' -requires Microsoft.VisualStudio.ComponentGroup.UWP.BuildTools -property installationPath

    if (!$vs) {
        throw 'Install Visual Studio UWP Build Tools to build Snap Copy.'
    }

    & "$vs\MSBuild\Current\Bin\amd64\MSBuild.exe" "$PSScriptRoot\Packaging\SnapCopy.Package.wapproj" `
        /restore /p:Configuration=Debug /p:Platform=x64 "/p:SnapCopyLocalServer=$($LocalServer.IsPresent)" `
        "/p:AppxPackageDir=$packageDir\" /v:minimal

    if ($LASTEXITCODE) {
        exit $LASTEXITCODE
    }
}

$msix = Get-ChildItem -LiteralPath $packageDir -File -Recurse -Filter 'SnapCopy.Package_*_x64_Debug.msix' |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1

if (!$msix) {
    throw "No Debug MSIX found in $packageDir"
}

$layout = Join-Path $packageDir (Get-FileHash -LiteralPath $msix.FullName).Hash
$package = Get-AppxPackage -Name SnapCopy.Explorer

if (!$package -or $package.InstallLocation -ne $layout) {
    $sdk = "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.0.19041.0\x64"

    & "$sdk\makeappx.exe" unpack /p $msix.FullName /d $layout /o

    if ($LASTEXITCODE) {
        exit $LASTEXITCODE
    }

    $manifestPath = "$layout\AppxManifest.xml"
    $manifest = [xml](Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8)

    foreach ($dependency in $manifest.Package.Dependencies.PackageDependency | Sort-Object Name -Descending) {
        $installed = Get-AppxPackage $dependency.Name | Where-Object {
            $_.Architecture -eq 'X64' -and $_.Version -ge [version]$dependency.MinVersion
        }

        if (!$installed) {
            $name = $dependency.Name.Replace('Microsoft.VCLibs.140.00.Debug', 'Microsoft.VCLibs.x64.Debug.14.00')
            $name = $name.Replace('.UWPDesktop', '.Desktop')

            Add-AppxPackage -Path "$($msix.DirectoryName)\Dependencies\x64\$name.appx"
        }
    }

    # Bump the local revision to refresh the COM registration when the layout changes.
    if ($package -and [version]$package.Version -ge [version]$manifest.Package.Identity.Version) {
        $version = [version]$package.Version

        if ($version.Revision -ge 65535) {
            throw 'Increment the package version before deploying another development revision.'
        }

        $manifest.Package.Identity.Version = "$($version.ToString(3)).$($version.Revision + 1)"
        $manifest.Save($manifestPath)
    }

    Add-AppxPackage -Register $manifestPath -ForceApplicationShutdown
    $package = Get-AppxPackage -Name SnapCopy.Explorer

    if (!$package -or $package.InstallLocation -ne $layout) {
        throw 'Windows did not register the latest SnapCopy.Explorer build.'
    }
}

if ($LocalServer) {
    & CheckNetIsolation.exe LoopbackExempt -a "-n=$($package.PackageFamilyName)"
    if ($LASTEXITCODE) {
        throw 'Windows could not enable localhost access for the development package.'
    }
    Write-Output 'Local API http://localhost:3000 and download pages http://localhost:4200'
}

if (-not ('SnapCopyShellRefresh' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;

public static class SnapCopyShellRefresh {

    [DllImport("shell32.dll")]
    public static extern void SHChangeNotify(uint change, uint flags, IntPtr item1, IntPtr item2);
}
'@
}

[SnapCopyShellRefresh]::SHChangeNotify(0x08000000, 0, [IntPtr]::Zero, [IntPtr]::Zero)

Write-Output "Deployed Snap Copy $($package.Version), including both Explorer commands."

if (!$NoLaunch) {
    Start-Process explorer.exe -ArgumentList "shell:AppsFolder\$($package.PackageFamilyName)!App"
}
