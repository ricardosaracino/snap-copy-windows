$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$repo = Split-Path -Parent $PSScriptRoot
$update = Join-Path $repo 'Update-SideloadBundle.ps1'
$testParent = Join-Path $repo 'bin\SideloadBundle.Tests'
$testRoot = Join-Path $testParent ([guid]::NewGuid().ToString('N'))
$utf8 = [Text.UTF8Encoding]::new($false)
$checks = 0

function Check([bool]$condition, [string]$message) {
    if (!$condition) { throw $message }
    $script:checks++
    Write-Output "PASS: $message"
}

function Set-ZipText([string]$path, [string]$name, [string]$text) {
    $mode = if (Test-Path -LiteralPath $path) { [IO.Compression.ZipArchiveMode]::Update } else { [IO.Compression.ZipArchiveMode]::Create }
    $archive = [IO.Compression.ZipFile]::Open($path, $mode)
    try {
        if ($mode -eq [IO.Compression.ZipArchiveMode]::Update) {
            $old = $archive.GetEntry($name)
            if ($old) { $old.Delete() }
        }
        $writer = [IO.StreamWriter]::new($archive.CreateEntry($name).Open(), $utf8)
        try { $writer.Write($text) } finally { $writer.Dispose() }
    } finally { $archive.Dispose() }
}

function New-Runtime([string]$path, [string]$name, [string]$version = '2.0.0.0', [string]$architecture = 'x64', [string]$publisher = 'CN=BundleTests') {
    Set-ZipText $path 'AppxManifest.xml' "<Package><Identity Name='$name' Publisher='$publisher' Version='$version' ProcessorArchitecture='$architecture'/></Package>"
}

function New-Bundle([string]$name) {
    $directory = Join-Path $testRoot $name
    $runtimeDirectory = Join-Path $directory 'Dependencies\x64'
    [IO.Directory]::CreateDirectory($runtimeDirectory) | Out-Null
    Set-ZipText (Join-Path $directory 'SnapCopyExplorer-x64.msix') 'AppxManifest.xml' @'
<Package><Dependencies>
<PackageDependency Name="Test.Framework" Publisher="CN=BundleTests" MinVersion="2.0.0.0"/>
<PackageDependency Name="Test.Runtime" Publisher="CN=BundleTests" MinVersion="1.0.0.0"/>
</Dependencies></Package>
'@
    New-Runtime (Join-Path $runtimeDirectory 'framework.appx') 'Test.Framework'
    New-Runtime (Join-Path $runtimeDirectory 'runtime.appx') 'Test.Runtime' '1.0.0.0' 'neutral'
    foreach ($file in @('README.md', 'LICENSE', 'SnapCopyExplorer.cer', 'BUILD.md', 'build-info.json', 'test.key')) {
        [IO.File]::WriteAllText((Join-Path $directory $file), "Synthetic test fixture: $file", $utf8)
    }
    return $directory
}

function Check-Archive([string]$directory) {
    $zipPath = Join-Path $directory 'SnapCopyExplorer-x64.zip'
    $archive = [IO.Compression.ZipFile]::OpenRead($zipPath)
    try {
        $names = @($archive.Entries | ForEach-Object { $_.FullName } | Sort-Object)
        $expected = @('Dependencies/x64/framework.appx', 'Dependencies/x64/runtime.appx', 'LICENSE', 'README.md', 'SHA256SUMS.txt', 'SnapCopyExplorer-x64.msix', 'SnapCopyExplorer.cer') | Sort-Object
        Check (($names -join '|') -ceq ($expected -join '|')) 'The ZIP contains only installation files and the required runtimes.'
        $reader = [IO.StreamReader]::new($archive.GetEntry('SHA256SUMS.txt').Open())
        try { $checksums = $reader.ReadToEnd() } finally { $reader.Dispose() }
        $lines = @($checksums -split '\n' | Where-Object { $_ })
        Check ($lines.Count -eq $expected.Count - 1 -and !$checksums.Contains("`r")) 'The checksum list covers every installation file and uses LF endings.'
        $covered = foreach ($line in $lines) {
            if ($line -notmatch '^([a-f0-9]{64})  (.+)$') { throw 'Invalid checksum line.' }
            $hash = $Matches[1]
            $entry = $archive.GetEntry($Matches[2])
            $stream = $entry.Open()
            $sha256 = [Security.Cryptography.SHA256]::Create()
            try { $actual = [BitConverter]::ToString($sha256.ComputeHash($stream)).Replace('-', '') }
            finally { $stream.Dispose(); $sha256.Dispose() }
            if ($actual -ine $hash) { throw "Incorrect checksum: $($entry.FullName)" }
            $entry.FullName
        }
        $payload = $expected | Where-Object { $_ -ne 'SHA256SUMS.txt' }
        Check ((($covered | Sort-Object) -join '|') -ceq ($payload -join '|')) 'Every installation file has exactly one matching checksum.'
        $reader = [IO.StreamReader]::new($archive.GetEntry('README.md').Open())
        try { $readme = $reader.ReadToEnd() } finally { $reader.Dispose() }
        Check ($readme -ceq [IO.File]::ReadAllText((Join-Path $directory 'README.md'))) 'The ZIP includes the current installation README.'
    } finally { $archive.Dispose() }
    $expectedHash = [IO.File]::ReadAllText($zipPath + '.sha256').Split(' ')[0]
    Check ((Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash -ieq $expectedHash) 'The published ZIP checksum matches the archive.'
}

function Must-Fail([string]$directory, [string]$pattern, [string]$message) {
    $rejected = $false
    try { & $update -Directory $directory | Out-Null } catch {
        if ($_.Exception.Message -notmatch $pattern) { throw }
        $rejected = $true
    }
    Check $rejected $message
}

try {
    $bundle = New-Bundle 'restore'
    & $update -Directory $bundle | Out-Null
    Check-Archive $bundle
    $framework = Join-Path $bundle 'Dependencies\x64\framework.appx'
    $runtime = Join-Path $bundle 'Dependencies\x64\runtime.appx'

    # A fresh checkout has no loose runtime inputs. Edited docs must survive recovery.
    Remove-Item -LiteralPath $framework, $runtime
    Remove-Item -LiteralPath (Join-Path $bundle 'Dependencies\x64')
    Remove-Item -LiteralPath (Join-Path $bundle 'Dependencies')
    [IO.File]::WriteAllText((Join-Path $bundle 'README.md'), 'Updated installation instructions.', $utf8)
    & $update -Directory $bundle | Out-Null
    Check ((Test-Path -LiteralPath $framework) -and (Test-Path -LiteralPath $runtime)) 'A fresh checkout restores all runtime inputs from the ZIP.'
    Check-Archive $bundle

    # A partially restored checkout must recover missing inputs without overwriting newer ones.
    New-Runtime $framework 'Test.Framework' '3.0.0.0'
    $frameworkHash = (Get-FileHash -LiteralPath $framework).Hash
    Remove-Item -LiteralPath $runtime
    & $update -Directory $bundle | Out-Null
    Check (Test-Path -LiteralPath $runtime) 'A partial runtime restore recovers the missing package.'
    Check ((Get-FileHash -LiteralPath $framework).Hash -eq $frameworkHash) 'Recovery preserves existing runtime inputs.'

    New-Runtime (Join-Path $bundle 'Dependencies\x64\unused.appx') 'Unrelated.Runtime'
    New-Runtime (Join-Path $bundle 'Dependencies\x64\framework-old.appx') 'Test.Framework' '2.0.0.0'
    & $update -Directory $bundle | Out-Null
    Check-Archive $bundle

    # Validate every missing runtime before extracting any of them.
    $zipPath = Join-Path $bundle 'SnapCopyExplorer-x64.zip'
    Set-ZipText $zipPath 'Dependencies/x64/runtime.appx' 'Corrupted runtime contents.'
    $zipHash = (Get-FileHash -LiteralPath $zipPath).Hash
    Remove-Item -LiteralPath $framework, $runtime
    Must-Fail $bundle 'invalid runtime checksum' 'A corrupted archived runtime is rejected.'
    Check (!(Test-Path -LiteralPath $framework) -and !(Test-Path -LiteralPath $runtime)) 'Failed verification does not leave a partial runtime restore.'
    Check ((Get-FileHash -LiteralPath $zipPath).Hash -eq $zipHash) 'Failed recovery leaves the existing ZIP untouched.'

    $complete = New-Bundle 'damaged-zip'
    [IO.File]::WriteAllText((Join-Path $complete 'SnapCopyExplorer-x64.zip'), 'Damaged ZIP.', $utf8)
    & $update -Directory $complete | Out-Null
    Check-Archive $complete

    $missingChecksums = New-Bundle 'missing-checksums'
    Set-ZipText (Join-Path $missingChecksums 'SnapCopyExplorer-x64.zip') 'Dependencies/x64/runtime.appx' 'Runtime without checksum.'
    Remove-Item -LiteralPath (Join-Path $missingChecksums 'Dependencies\x64\runtime.appx')
    Must-Fail $missingChecksums 'missing its runtime checksums' 'Recovery refuses an archive without runtime checksums.'

    # A replacement installer can require a newer runtime than the previous ZIP provides.
    $stale = New-Bundle 'stale'
    & $update -Directory $stale | Out-Null
    $staleInputs = Join-Path $stale 'Dependencies\x64'
    Remove-Item -LiteralPath (Join-Path $staleInputs 'framework.appx'), (Join-Path $staleInputs 'runtime.appx')
    Set-ZipText (Join-Path $stale 'SnapCopyExplorer-x64.msix') 'AppxManifest.xml' @'
<Package><Dependencies>
<PackageDependency Name="Test.Runtime" Publisher="CN=BundleTests" MinVersion="1.0.0.0"/>
<PackageDependency Name="Test.Framework" Publisher="CN=BundleTests" MinVersion="3.0.0.0"/>
</Dependencies></Package>
'@
    Must-Fail $stale 'Missing required runtime: Test.Framework' 'The old ZIP cannot satisfy a higher minimum version.'
    Check (@(Get-ChildItem -LiteralPath $staleInputs -File).Count -eq 0) 'Incompatible recovery leaves no stale or partially restored inputs.'

    $renamed = New-Bundle 'alternate-name'
    & $update -Directory $renamed | Out-Null
    $alternativeInputs = Join-Path $renamed 'Dependencies\x64'
    $oldFramework = Join-Path $alternativeInputs 'framework.appx'
    Remove-Item -LiteralPath $oldFramework, (Join-Path $alternativeInputs 'runtime.appx')
    New-Runtime (Join-Path $alternativeInputs 'newer-framework.appx') 'Test.Framework' '3.0.0.0'
    & $update -Directory $renamed | Out-Null
    Check (!(Test-Path -LiteralPath $oldFramework) -and (Test-Path -LiteralPath (Join-Path $alternativeInputs 'runtime.appx'))) 'Recovery skips a framework already satisfied under another filename.'

    $locked = New-Bundle 'locked-checksum'
    & $update -Directory $locked | Out-Null
    $published = Join-Path $locked 'SnapCopyExplorer-x64.zip'
    $publishedHash = (Get-FileHash -LiteralPath $published).Hash
    $sums = Join-Path $locked 'SHA256SUMS.txt'
    $originalSums = [IO.File]::ReadAllText($sums)
    [IO.File]::WriteAllText((Join-Path $locked 'README.md'), 'A newer README.', $utf8)
    $lock = [IO.File]::OpenRead($published + '.sha256')
    try {
        Must-Fail $locked 'sha256' 'A locked ZIP checksum stops the refresh.'
    } finally { $lock.Dispose() }
    Check ((Get-FileHash -LiteralPath $published).Hash -eq $publishedHash) 'The old ZIP remains intact when its checksum cannot be replaced.'
    $lock = [IO.File]::OpenRead($published)
    try {
        Must-Fail $locked 'SnapCopyExplorer-x64\.zip' 'A locked ZIP stops the refresh.'
    } finally { $lock.Dispose() }
    Check ([IO.File]::ReadAllText($sums) -ceq $originalSums -and [IO.File]::ReadAllText($published + '.sha256').Split(' ')[0] -ieq $publishedHash) 'Both checksum files roll back when the ZIP cannot be replaced.'
    Check (@(Get-ChildItem -LiteralPath $locked -Filter '.SnapCopyExplorer-*.tmp' -Force).Count -eq 0) 'A failed refresh cleans up its staging files.'
    & $update -Directory $locked | Out-Null
    Check-Archive $locked

    foreach ($case in @(
        @{ Name = 'version'; Version = '1.0.0.0'; Architecture = 'x64'; Publisher = 'CN=BundleTests' },
        @{ Name = 'architecture'; Version = '2.0.0.0'; Architecture = 'x86'; Publisher = 'CN=BundleTests' },
        @{ Name = 'publisher'; Version = '2.0.0.0'; Architecture = 'x64'; Publisher = 'CN=WrongPublisher' }
    )) {
        $invalid = New-Bundle $case.Name
        New-Runtime (Join-Path $invalid 'Dependencies\x64\framework.appx') 'Test.Framework' $case.Version $case.Architecture $case.Publisher
        Must-Fail $invalid 'Missing required runtime: Test.Framework' "Rejects a runtime with an incompatible $($case.Name)."
        Check (!(Test-Path -LiteralPath (Join-Path $invalid 'SnapCopyExplorer-x64.zip'))) 'Invalid runtime inputs do not produce a download ZIP.'
    }
    Write-Output "Passed $checks sideload bundle checks. No packages were installed or uploaded."
} finally {
    if (Test-Path -LiteralPath $testRoot) {
        $resolved = (Resolve-Path -LiteralPath $testRoot).Path
        if (!$resolved.StartsWith([IO.Path]::GetFullPath($testParent) + '\', [StringComparison]::OrdinalIgnoreCase)) {
            throw "Refusing to clean an unexpected test directory: $resolved"
        }
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
