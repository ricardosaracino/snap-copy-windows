param([string]$Directory = (Join-Path $PSScriptRoot 'releases\latest\download'))
$ErrorActionPreference = 'Stop'
$bundle = (Resolve-Path -LiteralPath $Directory).Path.TrimEnd('\')
$projectRoot = (Resolve-Path -LiteralPath $PSScriptRoot).Path.TrimEnd('\')
if (!$bundle.StartsWith($projectRoot + '\', [StringComparison]::OrdinalIgnoreCase)) {
    throw 'The sideload bundle must be inside this project.'
}
$utf8 = [Text.UTF8Encoding]::new($false)
$required = @('SnapCopyExplorer-x64.msix', 'README.md', 'LICENSE')
foreach ($name in $required) {
    if (!(Test-Path -LiteralPath (Join-Path $bundle $name) -PathType Leaf)) { throw "Missing bundle file: $name" }
}
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$zipPath = Join-Path $bundle 'SnapCopyExplorer-x64.zip'
$dependencies = Join-Path $bundle 'Dependencies\x64'
function Get-RuntimeFiles {
    if (Test-Path -LiteralPath $dependencies -PathType Container) {
        Get-ChildItem -LiteralPath $dependencies -File | Where-Object { $_.Extension -in @('.appx', '.msix') }
    }
}

# A checkout contains runtimes only in the ZIP. Restore the local build inputs
# without extracting over the edited README or the standalone installer.
$runtimeFiles = @(Get-RuntimeFiles)
if (!$runtimeFiles.Count -and (Test-Path -LiteralPath $zipPath -PathType Leaf)) {
    $existingArchive = [IO.Compression.ZipFile]::OpenRead($zipPath)
    try {
        $checksumEntry = $existingArchive.GetEntry('SHA256SUMS.txt')
        if (!$checksumEntry) { throw 'The existing ZIP is missing its runtime checksums.' }
        $reader = [IO.StreamReader]::new($checksumEntry.Open())
        try { $checksumText = $reader.ReadToEnd() } finally { $reader.Dispose() }
        $runtimeChecksums = @{}
        foreach ($line in ($checksumText -split '\r?\n')) {
            if ($line -match '^([a-fA-F0-9]{64})  (Dependencies/x64/[^/\\]+\.(?:appx|msix))$') {
                $runtimeChecksums[$Matches[2]] = $Matches[1]
            }
        }
        foreach ($entry in $existingArchive.Entries) {
            if ($entry.FullName -notmatch '^Dependencies/x64/[^/\\]+\.(?:appx|msix)$') { continue }
            $stream = $entry.Open()
            $sha256 = [Security.Cryptography.SHA256]::Create()
            try { $entryHash = [BitConverter]::ToString($sha256.ComputeHash($stream)).Replace('-', '') }
            finally { $stream.Dispose(); $sha256.Dispose() }
            if ($entryHash -ine $runtimeChecksums[$entry.FullName]) {
                throw "The existing ZIP has an invalid runtime checksum: $($entry.FullName)"
            }
            [IO.Directory]::CreateDirectory($dependencies) | Out-Null
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, (Join-Path $dependencies $entry.Name))
        }
    } finally { $existingArchive.Dispose() }
    $runtimeFiles = @(Get-RuntimeFiles)
}

function Read-PackageManifest([string]$path) {
    $packageArchive = [IO.Compression.ZipFile]::OpenRead($path)
    try {
        $reader = [IO.StreamReader]::new($packageArchive.GetEntry('AppxManifest.xml').Open())
        try { return [xml]$reader.ReadToEnd() } finally { $reader.Dispose() }
    } finally { $packageArchive.Dispose() }
}
$manifest = Read-PackageManifest (Join-Path $bundle 'SnapCopyExplorer-x64.msix')
$runtimeManifests = @($runtimeFiles | ForEach-Object { Read-PackageManifest $_.FullName })
foreach ($dependency in $manifest.Package.Dependencies.PackageDependency) {
    $matchesRuntime = @($runtimeManifests | Where-Object {
        $_.Package.Identity.Name -ceq $dependency.Name -and $_.Package.Identity.Publisher -ceq $dependency.Publisher -and
        [version]$_.Package.Identity.Version -ge [version]$dependency.MinVersion -and
        $_.Package.Identity.ProcessorArchitecture -in @('x64', 'neutral')
    })
    if (!$matchesRuntime.Count) { throw "Missing required runtime: $($dependency.Name). Rebuild with Build-Sideload.ps1 or restore it from the matching installation ZIP." }
}
$files = @(
    foreach ($name in ($required + @('SnapCopyExplorer.cer'))) {
        $path = Join-Path $bundle $name
        if (Test-Path -LiteralPath $path -PathType Leaf) { Get-Item -LiteralPath $path }
    }
    $runtimeFiles
) | Sort-Object FullName
if (@($files | Where-Object { $_.Extension -in @('.pfx', '.p12', '.key') }).Count) {
    throw 'Private key files must not be included in the bundle.'
}
$checksums = @($files | ForEach-Object {
    $relative = $_.FullName.Substring($bundle.Length + 1).Replace('\', '/')
    (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant() + '  ' + $relative
})
$checksumPath = Join-Path $bundle 'SHA256SUMS.txt'
[IO.File]::WriteAllText($checksumPath, (($checksums -join "`n") + "`n"), $utf8)
$files = @($files) + @(Get-Item -LiteralPath $checksumPath)
$temporaryZip = Join-Path $bundle ('.SnapCopyExplorer-' + [Guid]::NewGuid().ToString('N') + '.tmp')
try {
    $archive = [IO.Compression.ZipFile]::Open($temporaryZip, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($file in $files) {
            $relative = $file.FullName.Substring($bundle.Length + 1).Replace('\', '/')
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $relative, [IO.Compression.CompressionLevel]::Optimal) | Out-Null
        }
    } finally { $archive.Dispose() }
    $archive = [IO.Compression.ZipFile]::OpenRead($temporaryZip)
    try {
        if ($archive.Entries.Count -ne $files.Count) { throw 'ZIP file count mismatch.' }
        foreach ($entry in $archive.Entries) {
            $stream = $entry.Open()
            $sha256 = [Security.Cryptography.SHA256]::Create()
            try { $actual = [BitConverter]::ToString($sha256.ComputeHash($stream)).Replace('-', '') }
            finally { $stream.Dispose(); $sha256.Dispose() }
            if ($actual -ne (Get-FileHash -LiteralPath (Join-Path $bundle $entry.FullName) -Algorithm SHA256).Hash) {
                throw ('ZIP checksum mismatch: ' + $entry.FullName)
            }
        }
    } finally { $archive.Dispose() }
    Move-Item -LiteralPath $temporaryZip -Destination $zipPath -Force
    $zipHash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText(($zipPath + '.sha256'), ($zipHash + '  SnapCopyExplorer-x64.zip' + "`n"), $utf8)
} finally {
    if (Test-Path -LiteralPath $temporaryZip) { Remove-Item -LiteralPath $temporaryZip -Force }
}
Write-Output "Bundle: $zipPath ($($files.Count) verified entries)"
