param(
    [Parameter(Mandatory = $true)][string]$PackagePath,
    [Parameter(Mandatory = $true)][string]$ExpectedName,
    [Parameter(Mandatory = $true)][string]$ExpectedPublisher,
    [string]$ExpectedVersion,
    [string]$ExpectedPublisherDisplayName,
    [string]$ExpectedPrivacyPolicyUrl,
    [string]$DependencyPath,
    [switch]$Development
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
function Assert-Package([bool]$condition, [string]$message) {
    if (!$condition) { throw "Package check failed: $message" }
    Write-Output "PASS: $message"
}
function Read-ZipText($archive, [string]$path) {
    $entry = $archive.GetEntry($path)
    if (!$entry) { throw "Missing package file: $path" }
    $reader = [IO.StreamReader]::new($entry.Open())
    try { return $reader.ReadToEnd() } finally { $reader.Dispose() }
}
function Test-RuntimePackages($dependencies, [string]$directory) {
    $runtimes = foreach ($file in Get-ChildItem -LiteralPath $directory -File -Filter '*.appx') {
        $runtime = [IO.Compression.ZipFile]::OpenRead($file.FullName)
        try {
            $xml = [xml](Read-ZipText $runtime 'AppxManifest.xml')
            $xml.Package.Identity
        } finally { $runtime.Dispose() }
    }
    foreach ($required in $dependencies) {
        $match = $runtimes | Where-Object {
            $_.Name -ceq $required.Name -and $_.Publisher -ceq $required.Publisher -and
            $_.ProcessorArchitecture -in @('x64', 'neutral') -and
            [version]$_.Version -ge [version]$required.MinVersion
        }
        Assert-Package ($null -ne $match) "Test dependencies include $($required.Name) $($required.MinVersion) or later for x64."
    }
}
function Test-PackageBlocks($archive) {
    $map = [xml](Read-ZipText $archive 'AppxBlockMap.xml')
    Assert-Package ($map.BlockMap.HashMethod -eq 'http://www.w3.org/2001/04/xmlenc#sha256' -and
        $map.BlockMap.File.Count -gt 0) 'Package includes a SHA-256 block map.'
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        foreach ($file in $map.BlockMap.File) {
            $entry = $archive.GetEntry($file.Name.Replace('\', '/'))
            if (!$entry -or $entry.Length -ne [long]$file.Size) {
                throw "Block map size mismatch for $($file.Name)."
            }
            # MSIX hashes uncompressed blocks of up to 64 KiB. ReadBytes handles short stream reads.
            $reader = [IO.BinaryReader]::new($entry.Open())
            try {
                foreach ($block in $file.Block) {
                    $bytes = $reader.ReadBytes(65536)
                    if ([Convert]::ToBase64String($sha.ComputeHash($bytes)) -cne $block.Hash) {
                        throw "Block map hash mismatch for $($file.Name)."
                    }
                }
                if ($reader.BaseStream.ReadByte() -ne -1) { throw "Incomplete block map for $($file.Name)." }
            } finally { $reader.Dispose() }
        }
    } finally { $sha.Dispose() }
    Write-Output "PASS: Verified all blocks in $($map.BlockMap.File.Count) mapped files."
}
$outer = [IO.Compression.ZipFile]::OpenRead([IO.Path]::GetFullPath($PackagePath))
$archive = $outer
$memory = $null
try {
    if ([IO.Path]::GetExtension($PackagePath) -eq '.msixupload') {
        $packages = @($outer.Entries | Where-Object { $_.FullName -match '\.msix$' })
        if ($packages.Count -ne 1) { throw 'Expected one x64 MSIX in the upload archive.' }
        $symbolName = [IO.Path]::ChangeExtension($packages[0].FullName, '.appxsym')
        $symbols = $outer.GetEntry($symbolName)
        Assert-Package ($outer.Entries.Count -eq 2 -and $symbols.Length -gt 0) 'Upload contains only the MSIX and its matching symbols archive.'
        $symbolStream = $symbols.Open()
        try {
            $symbolArchive = [IO.Compression.ZipArchive]::new($symbolStream, [IO.Compression.ZipArchiveMode]::Read, $true)
            try {
                Assert-Package ($symbolArchive.GetEntry('SnapCopy.pdb').Length -gt 0) 'Snap Copy debugging symbols are present.'
            } finally { $symbolArchive.Dispose() }
        } finally { $symbolStream.Dispose() }
        $memory = [IO.MemoryStream]::new()
        $stream = $packages[0].Open()
        try { $stream.CopyTo($memory) } finally { $stream.Dispose() }
        $memory.Position = 0
        $archive = [IO.Compression.ZipArchive]::new($memory, [IO.Compression.ZipArchiveMode]::Read, $true)
    }
    $manifest = [xml](Read-ZipText $archive 'AppxManifest.xml')
    $namespaces = [Xml.XmlNamespaceManager]::new($manifest.NameTable)
    $namespaces.AddNamespace('f', 'http://schemas.microsoft.com/appx/manifest/foundation/windows10')
    $namespaces.AddNamespace('uap', 'http://schemas.microsoft.com/appx/manifest/uap/windows10')
    $namespaces.AddNamespace('com', 'http://schemas.microsoft.com/appx/manifest/com/windows10')
    $namespaces.AddNamespace('d5', 'http://schemas.microsoft.com/appx/manifest/desktop/windows10/5')
    $namespaces.AddNamespace('rescap', 'http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities')
    Assert-Package ($manifest.Package.Identity.Name -ceq $ExpectedName -and $manifest.Package.Identity.Publisher -ceq $ExpectedPublisher) 'Package identity matches the requested identity.'
    if ($ExpectedVersion) {
        Assert-Package ($manifest.Package.Identity.Version -ceq $ExpectedVersion) 'Package version matches the requested version.'
    }
    if ($ExpectedPublisherDisplayName) {
        Assert-Package ($manifest.Package.Properties.PublisherDisplayName -ceq $ExpectedPublisherDisplayName) 'Publisher display name matches the configuration.'
    }
    Assert-Package ($manifest.Package.Identity.ProcessorArchitecture -eq 'x64') 'Package architecture is x64.'
    Assert-Package (([version]$manifest.Package.Identity.Version).Revision -eq 0) 'Package version uses the Store-reserved zero revision.'
    $family = $manifest.Package.Dependencies.TargetDeviceFamily
    Assert-Package ($family.Name -eq 'Windows.Desktop' -and $family.MinVersion -eq '10.0.17763.0') 'Package targets Windows desktop devices starting at build 17763.'
    $dependencies = @($manifest.Package.Dependencies.PackageDependency | ForEach-Object { $_.Name })
    Assert-Package (!($dependencies | Where-Object { $_ -match '\.Debug|Microsoft.NET.CoreRuntime|Microsoft.NET.CoreFramework' })) 'Release package has no Debug or managed development runtime dependencies.'
    Assert-Package (($dependencies -match '^Microsoft\.NET\.Native\.Framework\.').Count -eq 1 -and
        ($dependencies -match '^Microsoft\.NET\.Native\.Runtime\.').Count -eq 1 -and
        $dependencies -contains 'Microsoft.VCLibs.140.00') 'Release dependencies include .NET Native and Visual C++.'
    if ($DependencyPath) {
        Test-RuntimePackages $manifest.Package.Dependencies.PackageDependency $DependencyPath
    }
    Assert-Package ($manifest.Package.Applications.Application.EntryPoint -eq 'SnapCopy.App') 'The UWP app remains the entry point.'
    Assert-Package ($manifest.Package.Applications.Application.Id -ceq 'App') 'Application ID matches the Explorer activation target.'
    Assert-Package ($null -ne $manifest.SelectSingleNode('//uap:Extension[@Category="windows.shareTarget"]//uap:SupportsAnyFileType', $namespaces)) 'Windows Share accepts all file types.'
    $fileTypes = $manifest.SelectNodes('//uap:Extension[@Category="windows.fileTypeAssociation"]//uap:FileType', $namespaces)
    Assert-Package ($fileTypes.Count -eq 1 -and $fileTypes[0].InnerText -ceq '.snapcopy') 'Brokered file activation only associates .snapcopy.'
    Assert-Package ($null -ne $manifest.SelectSingleNode('//f:Capability[@Name="internetClient"]', $namespaces)) 'Internet access is declared for uploads.'
    Assert-Package ($null -ne $manifest.SelectSingleNode('//rescap:Capability[@Name="runFullTrust"]', $namespaces)) 'Native Explorer COM capability is declared.'
    Assert-Package ($manifest.SelectNodes('/f:Package/f:Capabilities/*', $namespaces).Count -eq 2) 'Only the two reviewed capabilities are requested.'
    $command = $manifest.SelectSingleNode('//d5:ItemType[@Type="*"]/d5:Verb[@Id="ShareWithSnapCopy"]', $namespaces)
    $server = $manifest.SelectSingleNode('//com:Class', $namespaces)
    Assert-Package ($null -ne $command -and $null -ne $server -and $command.Clsid -eq $server.Id) 'Explorer menu and COM class identifiers match.'
    Assert-Package ($null -ne $archive.GetEntry($server.Path.Replace('\', '/'))) 'Native Explorer DLL is included at its registered path.'
    $nativeStream = $archive.GetEntry($server.Path.Replace('\', '/')).Open()
    $nativeBytes = [IO.MemoryStream]::new()
    try {
        $nativeStream.CopyTo($nativeBytes)
        $nativeStrings = [Text.Encoding]::Unicode.GetString($nativeBytes.ToArray())
        Assert-Package ($nativeStrings.Contains($ExpectedName) -and $nativeStrings.Contains($ExpectedPublisher)) 'Native command is compiled for the same package identity.'
    } finally { $nativeStream.Dispose(); $nativeBytes.Dispose() }
    Assert-Package ($null -ne $archive.GetEntry($manifest.Package.Applications.Application.Executable.Replace('\', '/'))) 'App executable is present.'
    # Release .NET Native packaging merges the XAML resources into resources.pri.
    Assert-Package ($null -ne $archive.GetEntry('resources.pri') -and $archive.GetEntry('resources.pri').Length -gt 0) 'Compiled UI resources are present.'
    foreach ($asset in @('StoreLogo', 'Square44x44Logo', 'Square150x150Logo', 'Square71x71Logo', 'Square310x310Logo', 'Wide310x150Logo')) {
        Assert-Package ($archive.GetEntry("Assets/$asset.scale-100.png").Length -gt 0) "Base image is packaged: $asset"
    }
    Assert-Package ($archive.GetEntry('Assets/Splash.png').Length -gt 0) 'Splash image is packaged.'
    foreach ($notice in @('LICENSE', 'Assets/LICENSE.txt', 'Licenses/QRCoder.txt', 'Licenses/DotNet.txt', 'Licenses/DotNet-ThirdParty.txt')) {
        Assert-Package ($null -ne $archive.GetEntry($notice)) "License notice is included: $notice"
    }
    $settings = Read-ZipText $archive 'AppSettings.json' | ConvertFrom-Json
    if ($ExpectedPrivacyPolicyUrl) {
        Assert-Package ($settings.privacyPolicyUrl -ceq $ExpectedPrivacyPolicyUrl) 'Privacy URL matches the configuration.'
    }
    if (!$Development) {
        $policy = $null
        Assert-Package ([uri]::TryCreate($settings.privacyPolicyUrl, [UriKind]::Absolute, [ref]$policy) -and $policy.Scheme -eq 'https') 'Published privacy-policy URL is included.'
        Assert-Package ($ExpectedName -notin @('SnapCopy.Explorer', 'SnapCopy.StorePreview') -and $ExpectedPublisher -ne 'CN=SnapCopy') 'Package does not use the local development identity.'
    }
    Test-PackageBlocks $archive
    Write-Output 'Package structure checks passed. These checks do not replace Windows App Certification Kit or Store review.'
} finally {
    if ($archive -ne $outer) { $archive.Dispose() }
    if ($memory) { $memory.Dispose() }
    $outer.Dispose()
}
