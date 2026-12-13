param([string]$Directory = (Join-Path $PSScriptRoot 'releases\latest\download'))
$ErrorActionPreference = 'Stop'
$bundle = (Resolve-Path -LiteralPath $Directory).Path.TrimEnd('\')
$projectRoot = (Resolve-Path -LiteralPath $PSScriptRoot).Path.TrimEnd('\')
if (!$bundle.StartsWith($projectRoot + '\', [StringComparison]::OrdinalIgnoreCase)) {
    throw 'The sideload bundle must be inside this project.'
}
$utf8 = [Text.UTF8Encoding]::new($false)
$required = @('SnapCopyExplorer-x64.msix', 'README.md', 'BUILD.md', 'UPLOAD.md', 'RELEASE-NOTES.md', 'build-info.json', 'LICENSE')
foreach ($name in $required) {
    if (!(Test-Path -LiteralPath (Join-Path $bundle $name) -PathType Leaf)) { throw "Missing bundle file: $name" }
}
$files = @(
    foreach ($name in ($required + @('SnapCopyExplorer.cer', 'TEST-RESULTS.md'))) {
        $path = Join-Path $bundle $name
        if (Test-Path -LiteralPath $path -PathType Leaf) { Get-Item -LiteralPath $path }
    }
    foreach ($name in @('Dependencies', 'Validation')) {
        $path = Join-Path $bundle $name
        if (Test-Path -LiteralPath $path -PathType Container) { Get-ChildItem -LiteralPath $path -Recurse -File }
    }
) | Sort-Object FullName
if (@($files | Where-Object { $_.Extension -in @('.pfx', '.p12', '.key') }).Count) {
    throw 'Private key files must not be included in the bundle.'
}
$checksums = @($files | ForEach-Object {
    $relative = $_.FullName.Substring($bundle.Length + 1).Replace('\', '/')
    (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant() + '  ' + $relative
})
$checksumPath = Join-Path $bundle 'SHA256SUMS.txt'
[IO.File]::WriteAllLines($checksumPath, $checksums, $utf8)
$files = @($files) + @(Get-Item -LiteralPath $checksumPath)
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$zipPath = Join-Path $bundle 'SnapCopyExplorer-x64.zip'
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
    [IO.File]::WriteAllText(($zipPath + '.sha256'), ($zipHash + '  SnapCopyExplorer-x64.zip' + [Environment]::NewLine), $utf8)
} finally {
    if (Test-Path -LiteralPath $temporaryZip) { Remove-Item -LiteralPath $temporaryZip -Force }
}
Write-Output "Bundle: $zipPath ($($files.Count) verified entries)"
