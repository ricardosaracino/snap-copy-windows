param(
    [Parameter(Mandatory = $true)][string]$PackagePath,
    [string]$ConfigPath
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
if (!$ConfigPath) { $ConfigPath = Join-Path $repo 'Packaging\StoreConfig.json' }
$config = Get-Content -LiteralPath $ConfigPath -Raw -Encoding UTF8 | ConvertFrom-Json
$package = (Resolve-Path -LiteralPath $PackagePath).Path
$check = Join-Path $repo 'Test-StorePackage.ps1'
$build = Join-Path $repo 'Build-Store.ps1'
$expected = @{
    ExpectedName = $config.packageName
    ExpectedPublisher = $config.publisher
    ExpectedVersion = $config.version
    ExpectedPublisherDisplayName = $config.publisherDisplayName
    ExpectedPrivacyPolicyUrl = $config.privacyPolicyUrl
}
function Must-Fail([scriptblock]$action, [string]$errorPattern, [string]$description) {
    $rejected = $false
    try { & $action | Out-Null } catch {
        if ($_.Exception.Message -notmatch $errorPattern) { throw }
        $rejected = $true
    }
    if (!$rejected) { throw "Validation accepted $description" }
    Write-Output "PASS: Rejects $description"
}

function Write-ZipXml($archive, [xml]$manifest) {
    $writer = [IO.StreamWriter]::new($archive.CreateEntry('AppxManifest.xml').Open())
    try { $manifest.Save($writer) } finally { $writer.Dispose() }
}

# Exercise the real archive checker before testing intentionally damaged copies.
& $check -PackagePath $package @expected | Out-Null
Write-Output 'PASS: Submission archive matches the complete configuration.'
$examplePath = Join-Path $repo 'Packaging\StoreConfig.example.json'
& $build -ValidateOnly -ConfigPath $examplePath | Out-Null
$example = Get-Content -LiteralPath $examplePath -Raw -Encoding UTF8 | ConvertFrom-Json
$source = [xml](Get-Content -LiteralPath (Join-Path $repo 'Package.appxmanifest') -Raw -Encoding UTF8)
$settings = Get-Content -LiteralPath (Join-Path $repo 'AppSettings.json') -Raw -Encoding UTF8 | ConvertFrom-Json
if ($source.Package.Identity.Version -cne $example.version -or $settings.privacyPolicyUrl -cne $example.privacyPolicyUrl) {
    throw 'The checked-in Store configuration is out of sync with the source version or privacy policy.'
}
Write-Output 'PASS: Store example matches the current release version and privacy policy.'
$testDirectory = Join-Path $repo ('bin\StoreValidation\' + [guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($testDirectory) | Out-Null
$testConfigPath = Join-Path $testDirectory 'config.json'
$original = Join-Path $testDirectory 'original.msix'
$changed = Join-Path $testDirectory 'changed.msix'
$noSymbols = Join-Path $testDirectory 'changed.msixupload'
$runtime = Join-Path $testDirectory 'stale.appx'
Add-Type -AssemblyName System.IO.Compression.FileSystem
try {
    $outer = [IO.Compression.ZipFile]::OpenRead($package)
    try {
        $entry = @($outer.Entries | Where-Object { $_.FullName -match '\.msix$' })
        if ($entry.Count -ne 1) { throw 'Pass the generated .msixupload archive.' }
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry[0], $original)
    } finally { $outer.Dispose() }

    Copy-Item -LiteralPath $package -Destination $noSymbols
    $archive = [IO.Compression.ZipFile]::Open($noSymbols, [IO.Compression.ZipArchiveMode]::Update)
    try { ($archive.Entries | Where-Object { $_.Name -like '*.appxsym' }).Delete() } finally { $archive.Dispose() }
    Must-Fail { & $check -PackagePath $noSymbols @expected } 'symbols archive' 'an upload without symbols'

    foreach ($case in @(
        @{ Field = 'version'; Value = '1.2.1.1'; Error = 'final component'; Description = 'a nonzero Store revision' },
        @{ Field = 'version'; Value = '1.2.1.0'; Error = 'older than the source'; Description = 'a stale Store configuration' },
        @{ Field = 'privacyPolicyUrl'; Value = ''; Error = 'missing'; Description = 'a missing privacy URL' },
        @{ Field = 'privacyPolicyUrl'; Value = 'http://snapcopy.cc/'; Error = 'HTTPS'; Description = 'an HTTP privacy URL' },
        @{ Field = 'privacyPolicyUrl'; Value = 'https://example.com/privacy'; Error = 'HTTPS'; Description = 'a placeholder privacy URL' },
        @{ Field = 'privacyPolicyUrl'; Value = 'https://snapcopy.cc/'; Error = 'direct privacy policy'; Description = 'the old homepage link' },
        @{ Field = 'privacyPolicyUrl'; Value = 'https://localhost/privacy'; Error = 'public HTTPS'; Description = 'a loopback privacy URL' },
        @{ Field = 'packageName'; Value = 'SnapCopy.Explorer'; Error = 'local development identity'; Description = 'a local development identity' }
    )) {
        $invalid = $config | ConvertTo-Json | ConvertFrom-Json
        $invalid.($case.Field) = $case.Value
        $invalid | ConvertTo-Json | Set-Content -LiteralPath $testConfigPath -Encoding UTF8
        Must-Fail { & $build -ConfigPath $testConfigPath -ValidateOnly } $case.Error $case.Description
    }

    foreach ($case in @(
        @{ Field = 'ExpectedName'; Value = 'Wrong.Identity'; Error = 'Package identity'; Description = 'an unexpected package identity' },
        @{ Field = 'ExpectedVersion'; Value = '99.0.0.0'; Error = 'Package version'; Description = 'a stale package version' },
        @{ Field = 'ExpectedPublisherDisplayName'; Value = 'Wrong publisher'; Error = 'Publisher display name'; Description = 'a stale publisher display name' },
        @{ Field = 'ExpectedPrivacyPolicyUrl'; Value = 'https://snapcopy.cc/different-policy'; Error = 'Privacy URL'; Description = 'a stale privacy URL' }
    )) {
        $wrong = $expected.Clone()
        $wrong[$case.Field] = $case.Value
        Must-Fail { & $check -PackagePath $original @wrong } $case.Error $case.Description
    }

    foreach ($case in @(
        @{ Path = 'ShellExtension/SnapCopy.ShellExtension.dll'; Error = 'DLL'; Description = 'a missing Explorer DLL' },
        @{ Path = 'Assets/StoreLogo.scale-100.png'; Error = 'Base image'; Description = 'a missing Store logo' },
        @{ Path = 'Licenses/QRCoder.txt'; Error = 'License notice'; Description = 'a missing dependency license' }
    )) {
        Copy-Item -LiteralPath $original -Destination $changed -Force
        $archive = [IO.Compression.ZipFile]::Open($changed, [IO.Compression.ZipArchiveMode]::Update)
        try { $archive.GetEntry($case.Path).Delete() } finally { $archive.Dispose() }
        Must-Fail { & $check -PackagePath $changed @expected } $case.Error $case.Description
    }

    Copy-Item -LiteralPath $original -Destination $changed -Force
    $archive = [IO.Compression.ZipFile]::Open($changed, [IO.Compression.ZipArchiveMode]::Update)
    try {
        $stream = $archive.GetEntry('SnapCopy.exe').Open()
        try {
            $stream.Position = 65536
            $byte = $stream.ReadByte()
            $stream.Position = 65536
            $stream.WriteByte($byte -bxor 1)
        } finally { $stream.Dispose() }
    } finally { $archive.Dispose() }
    Must-Fail { & $check -PackagePath $changed @expected } 'Block map hash mismatch' 'an executable with a damaged second block'

    $archive = [IO.Compression.ZipFile]::OpenRead($original)
    try {
        $reader = [IO.StreamReader]::new($archive.GetEntry('AppxManifest.xml').Open())
        try { $manifest = [xml]$reader.ReadToEnd() } finally { $reader.Dispose() }
    } finally { $archive.Dispose() }

    # Supply an otherwise matching runtime whose version is too low for the package.
    $dependency = $manifest.Package.Dependencies.PackageDependency[0]
    $fixture = [xml]'<Package><Identity ProcessorArchitecture="x64" Version="0.0.0.0" /></Package>'
    $fixture.Package.Identity.SetAttribute('Name', $dependency.Name)
    $fixture.Package.Identity.SetAttribute('Publisher', $dependency.Publisher)
    $archive = [IO.Compression.ZipFile]::Open($runtime, [IO.Compression.ZipArchiveMode]::Create)
    try { Write-ZipXml $archive $fixture } finally { $archive.Dispose() }
    Must-Fail { & $check -PackagePath $original -DependencyPath $testDirectory @expected } "Test dependencies include $($dependency.Name)" 'an outdated native runtime'

    foreach ($case in @('extra capability', 'missing internet access', 'wrong identity')) {
        $modified = $manifest.CloneNode($true)
        $wrong = $expected.Clone()
        $capabilities = $modified.Package.Capabilities
        switch ($case) {
            'extra capability' {
                $extra = $capabilities.LastChild.CloneNode($true)
                $extra.SetAttribute('Name', 'broadFileSystemAccess')
                $capabilities.AppendChild($extra) | Out-Null
                $errorPattern = 'reviewed capabilities'
            }
            'missing internet access' {
                $capabilities.RemoveChild($capabilities.FirstChild) | Out-Null
                $errorPattern = 'Internet access'
            }
            'wrong identity' {
                $wrong.ExpectedName = 'Changed.PackageIdentity'
                $modified.Package.Identity.Name = $wrong.ExpectedName
                $errorPattern = 'Native command'
            }
        }
        Copy-Item -LiteralPath $original -Destination $changed -Force
        $archive = [IO.Compression.ZipFile]::Open($changed, [IO.Compression.ZipArchiveMode]::Update)
        try {
            $archive.GetEntry('AppxManifest.xml').Delete()
            Write-ZipXml $archive $modified
        } finally { $archive.Dispose() }
        Must-Fail { & $check -PackagePath $changed @wrong } $errorPattern $case
    }
} finally {
    # Remove only this test's known files, never recursively delete a computed directory.
    foreach ($file in @($original, $changed, $testConfigPath, $runtime, $noSymbols)) {
        if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file }
    }
    Remove-Item -LiteralPath $testDirectory
}
