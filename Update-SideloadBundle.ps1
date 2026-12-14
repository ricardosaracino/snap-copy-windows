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
    if (!(Test-Path -LiteralPath (Join-Path $bundle $name) -PathType Leaf)) {
        throw "Missing bundle file: $name"
    }
}

Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem

$zipPath = Join-Path $bundle 'SnapCopyExplorer-x64.zip'
$dependencies = Join-Path $bundle 'Dependencies\x64'

function Read-PackageManifest([IO.Stream]$stream) {

    try {

        $archive = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Read, $true)

        try {

            $reader = [IO.StreamReader]::new($archive.GetEntry('AppxManifest.xml').Open())

            try {

                return [xml]$reader.ReadToEnd()

            } finally {

                $reader.Dispose()
            }

        } finally {

            $archive.Dispose()
        }

    } finally {

        $stream.Dispose()
    }
}

function Find-CompatibleRuntime($dependency, $candidates) {

    $candidates | Where-Object {
        $_.Identity.Name -ceq $dependency.Name -and $_.Identity.Publisher -ceq $dependency.Publisher -and
        [version]$_.Identity.Version -ge [version]$dependency.MinVersion -and
        $_.Identity.ProcessorArchitecture -in @('x64', 'neutral')
    } | Sort-Object { [version]$_.Identity.Version } -Descending | Select-Object -First 1 -ExpandProperty File
}

function Get-ArchiveEntryHash($entry) {

    $stream = $entry.Open()

    try {

        return (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash

    } finally {

        $stream.Dispose()
    }
}

$manifest = Read-PackageManifest ([IO.File]::OpenRead((Join-Path $bundle 'SnapCopyExplorer-x64.msix')))

$localPackages = @(
    if (Test-Path -LiteralPath $dependencies -PathType Container) {
        foreach ($file in Get-ChildItem -LiteralPath $dependencies -File) {
            if ($file.Extension -notin @('.appx', '.msix')) {
                continue
            }

            $package = Read-PackageManifest ($file.OpenRead())

            [pscustomobject]@{ File = $file; Identity = $package.Package.Identity }
        }
    }
)

$runtimeFiles = @()
$missing = @(
    foreach ($dependency in $manifest.Package.Dependencies.PackageDependency) {
        $file = Find-CompatibleRuntime $dependency $localPackages

        if ($file) {
            $runtimeFiles += $file
        } else {
            $dependency
        }
    }
)

$fileHashes = @{}

# Read the previous ZIP only if the local inputs cannot satisfy the new MSIX.
if ($missing.Count) {
    $existingArchive = $null

    try {

        $candidates = @()

        if (Test-Path -LiteralPath $zipPath -PathType Leaf) {
            $existingArchive = [IO.Compression.ZipFile]::OpenRead($zipPath)
            $checksumEntry = $existingArchive.GetEntry('SHA256SUMS.txt')

            if (!$checksumEntry) {
                throw 'The existing ZIP is missing its runtime checksums.'
            }

            $reader = [IO.StreamReader]::new($checksumEntry.Open())

            try {

                $checksumText = $reader.ReadToEnd()

            } finally {

                $reader.Dispose()
            }

            $runtimeChecksums = @{}

            foreach ($line in ($checksumText -split '\r?\n')) {
                if ($line -match '^([a-fA-F0-9]{64})  (Dependencies/x64/[^/\\]+\.(?:appx|msix))$') {
                    $runtimeChecksums[$Matches[2]] = $Matches[1]
                }
            }

            foreach ($entry in $existingArchive.Entries) {
                if ($entry.FullName -notmatch '^Dependencies/x64/[^/\\]+\.(?:appx|msix)$') {
                    continue
                }

                if ($entry.Name.IndexOfAny([IO.Path]::GetInvalidFileNameChars()) -ge 0) {
                    throw 'Invalid runtime filename in ZIP.'
                }

                if (Test-Path -LiteralPath (Join-Path $dependencies $entry.Name)) {
                    continue
                }

                $hash = Get-ArchiveEntryHash $entry

                if ($hash -ine $runtimeChecksums[$entry.FullName]) {
                    throw "The existing ZIP has an invalid runtime checksum: $($entry.FullName)"
                }

                $package = Read-PackageManifest ($entry.Open())

                $candidates += [pscustomobject]@{ File = $entry; Identity = $package.Package.Identity }
            }
        }

        # An old ZIP can have valid checksums but lack a newly required version.
        # Resolve every missing identity before extracting anything to Dependencies.
        $restore = @(
            foreach ($dependency in $missing) {
                $entry = Find-CompatibleRuntime $dependency $candidates

                if (!$entry) {
                    throw "Missing required runtime: $($dependency.Name). Rebuild with Build-Sideload.ps1 or restore it from the matching installation ZIP."
                }

                $entry
            }
        )

        [IO.Directory]::CreateDirectory($dependencies) | Out-Null

        foreach ($entry in $restore) {
            $destination = Join-Path $dependencies $entry.Name

            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $destination)

            $runtimeFiles += Get-Item -LiteralPath $destination
            $fileHashes[$entry.FullName] = $runtimeChecksums[$entry.FullName].ToLowerInvariant()
        }

    } finally {

        if ($existingArchive) {
            $existingArchive.Dispose()
        }
    }
}

# An explicit allowlist keeps release guides, build records, and private keys out.
$files = @(
    foreach ($name in ($required + @('SnapCopyExplorer.cer'))) {
        $path = Join-Path $bundle $name

        if (Test-Path -LiteralPath $path -PathType Leaf) {
            Get-Item -LiteralPath $path
        }
    }

    $runtimeFiles
) | Sort-Object FullName

$checksums = @($files | ForEach-Object {
    $relative = $_.FullName.Substring($bundle.Length + 1).Replace('\', '/')

    if (!$fileHashes.ContainsKey($relative)) {
        $fileHashes[$relative] = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    }

    $fileHashes[$relative] + '  ' + $relative
})

# Keep the ZIP and both checksum files together if a destination is locked.
$prefix = Join-Path $bundle ('.SnapCopyExplorer-' + [Guid]::NewGuid().ToString('N'))
$staged = [ordered]@{
    'SHA256SUMS.txt' = "$prefix-files.tmp"
    'SnapCopyExplorer-x64.zip.sha256' = "$prefix-hash.tmp"
    'SnapCopyExplorer-x64.zip' = "$prefix-zip.tmp"
}

$checksumPath = $staged['SHA256SUMS.txt']
$temporaryZip = $staged['SnapCopyExplorer-x64.zip']

try {

    [IO.File]::WriteAllText($checksumPath, (($checksums -join "`n") + "`n"), $utf8)

    $fileHashes['SHA256SUMS.txt'] = (Get-FileHash -LiteralPath $checksumPath -Algorithm SHA256).Hash
    $archive = [IO.Compression.ZipFile]::Open($temporaryZip, [IO.Compression.ZipArchiveMode]::Create)

    try {

        foreach ($file in $files) {
            $relative = $file.FullName.Substring($bundle.Length + 1).Replace('\', '/')

            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $archive,
                $file.FullName,
                $relative,
                [IO.Compression.CompressionLevel]::Optimal
            ) | Out-Null
        }

        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $checksumPath, 'SHA256SUMS.txt') | Out-Null

    } finally {

        $archive.Dispose()
    }

    $archive = [IO.Compression.ZipFile]::OpenRead($temporaryZip)

    try {

        if ($archive.Entries.Count -ne $fileHashes.Count) {
            throw 'ZIP file count mismatch.'
        }

        foreach ($entry in $archive.Entries) {
            if ((Get-ArchiveEntryHash $entry) -ine $fileHashes[$entry.FullName]) {
                throw ('ZIP checksum mismatch: ' + $entry.FullName)
            }
        }

    } finally {

        $archive.Dispose()
    }

    $zipHash = (Get-FileHash -LiteralPath $temporaryZip -Algorithm SHA256).Hash.ToLowerInvariant()

    [IO.File]::WriteAllText(
        $staged['SnapCopyExplorer-x64.zip.sha256'],
        ($zipHash + '  SnapCopyExplorer-x64.zip' + "`n"),
        $utf8
    )

    $backups = @{}

    try {

        foreach ($name in $staged.Keys) {
            $target = Join-Path $bundle $name

            if ([IO.File]::Exists($target)) {
                $backup = "$prefix-$name.tmp"

                [IO.File]::Replace($staged[$name], $target, $backup)
                $backups[$name] = $backup
            } else {
                [IO.File]::Move($staged[$name], $target)
                $backups[$name] = $null
            }
        }

    } catch {

        foreach ($savedName in $backups.Keys) {
            $savedTarget = Join-Path $bundle $savedName

            if ($backups[$savedName]) {
                [IO.File]::Replace($backups[$savedName], $savedTarget, $staged[$savedName])
            } else {
                [IO.File]::Move($savedTarget, $staged[$savedName])
            }
        }

        throw "Cannot update $name. $($_.Exception.Message)"
    }

    foreach ($backup in $backups.Values) {
        if ($backup) {
            Remove-Item -LiteralPath $backup
        }
    }

} finally {

    foreach ($path in $staged.Values) {
        if (Test-Path -LiteralPath $path) {
            Remove-Item -LiteralPath $path
        }
    }
}

Write-Output "Bundle: $zipPath ($($fileHashes.Count) verified entries)"
