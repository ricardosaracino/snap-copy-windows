param(
    [string]$Version,
    [string]$Publisher,
    [string]$CertificateThumbprint,
    [switch]$SelfSigned,
    [string]$TimestampUrl = 'http://timestamp.digicert.com'
)
$ErrorActionPreference = 'Stop'
$output = Join-Path $PSScriptRoot 'releases\latest\download'
$releaseDocuments = @('README.md', 'BUILD.md', 'UPLOAD.md', 'RELEASE-NOTES.md')
foreach ($name in $releaseDocuments) {
    if (!(Test-Path -LiteralPath (Join-Path $output $name) -PathType Leaf)) {
        throw "Missing release documentation: $name. Restore it under releases/latest/download before building."
    }
}
$baseManifest = [xml](Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Packaging\Package.appxmanifest') -Raw -Encoding UTF8)
if (!$Version) { $Version = $baseManifest.Package.Identity.Version }
$packageVersion = $null
if (![version]::TryParse($Version, [ref]$packageVersion) -or $packageVersion.Major -lt 1 -or
    $packageVersion.Revision -ne 0 -or $packageVersion.Major -gt 65535 -or
    $packageVersion.Minor -gt 65535 -or $packageVersion.Build -lt 0 -or $packageVersion.Build -gt 65535) {
    throw 'Use a four-part version with a zero revision, such as 1.2.1.0.'
}
$certificate = $null
if ($SelfSigned -and !$CertificateThumbprint) {
    $certificateSubject = if ($Publisher) { $Publisher } else { $baseManifest.Package.Identity.Publisher }
    $certificate = New-SelfSignedCertificate -Type Custom -Subject $certificateSubject `
        -FriendlyName 'Snap Copy sideload test signing' -CertStoreLocation 'Cert:\CurrentUser\My' `
        -KeyAlgorithm RSA -KeyLength 3072 -HashAlgorithm SHA256 -KeyUsage DigitalSignature `
        -KeyExportPolicy NonExportable -NotAfter (Get-Date).AddYears(1) `
        -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}')
    $CertificateThumbprint = $certificate.Thumbprint
    Write-Output "Created self-signed certificate in CurrentUser\My: $CertificateThumbprint"
}
if ($CertificateThumbprint) {
    $CertificateThumbprint = $CertificateThumbprint.Replace(' ', '')
    if ($CertificateThumbprint -notmatch '^[A-Fa-f0-9]{40}$') { throw 'Invalid certificate thumbprint.' }
    $certificate = Get-Item -LiteralPath "Cert:\CurrentUser\My\$CertificateThumbprint"
    if (!$certificate.HasPrivateKey -or $certificate.NotAfter -le (Get-Date) -or $certificate.NotBefore -gt (Get-Date)) {
        throw 'The signing certificate must be valid and have an accessible private key.'
    }
    $codeSigningUsage = $certificate.Extensions | Where-Object {
        $_ -is [Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension]
    } | ForEach-Object { $_.EnhancedKeyUsages } | Where-Object { $_.Value -eq '1.3.6.1.5.5.7.3.3' }
    if (!$codeSigningUsage) {
        throw 'The certificate must allow code signing.'
    }
    if ($SelfSigned -and $certificate.Subject -cne $certificate.Issuer) {
        throw 'SelfSigned is only for a self-signed test certificate.'
    }
    if ($Publisher -and $Publisher -cne $certificate.Subject) { throw 'Publisher must exactly match the signing certificate subject.' }
    $Publisher = $certificate.Subject
    $timestamp = $null
    if (![uri]::TryCreate($TimestampUrl, [UriKind]::Absolute, [ref]$timestamp) -or $timestamp.Scheme -notin @('http', 'https')) {
        throw 'TimestampUrl must be an HTTP or HTTPS timestamp service.'
    }
}
if (!$Publisher) { $Publisher = $baseManifest.Package.Identity.Publisher }
$packageName = $baseManifest.Package.Identity.Name
$runId = (Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + [guid]::NewGuid().ToString('N').Substring(0, 8)
$projectRoot = (Resolve-Path -LiteralPath $PSScriptRoot).Path.TrimEnd('\')
$output = Join-Path $projectRoot 'releases\latest\download'
$workingRoot = Join-Path $projectRoot "obj\Sideload\$runId"
$buildOutput = Join-Path $workingRoot 'Build'
$bundle = Join-Path $workingRoot 'Download'
$generated = Join-Path $workingRoot 'Manifests'
$previousOutput = Join-Path $workingRoot 'PreviousDownload'
$releaseReplaced = $false
function Assert-ProjectDirectory([string]$path) {
    $fullPath = [IO.Path]::GetFullPath($path).TrimEnd('\')
    if (!$fullPath.StartsWith($projectRoot + '\', [StringComparison]::OrdinalIgnoreCase)) {
        throw "Directory is outside the project: $fullPath"
    }
    $current = $fullPath
    while ($current -ne $projectRoot) {
        if (Test-Path -LiteralPath $current) {
            $item = Get-Item -LiteralPath $current -Force
            if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Refusing a linked directory: $current" }
        }
        $current = [IO.Path]::GetDirectoryName($current)
    }
}
Assert-ProjectDirectory $workingRoot
Assert-ProjectDirectory $output
try {
foreach ($directory in @($buildOutput, $bundle, $generated)) { [IO.Directory]::CreateDirectory($directory) | Out-Null }
foreach ($entry in @(
    @{ Input = 'Package.appxmanifest'; Output = 'App.appxmanifest' },
    @{ Input = 'Packaging\Package.appxmanifest'; Output = 'Package.appxmanifest' }
)) {
    $manifest = [xml](Get-Content -LiteralPath (Join-Path $PSScriptRoot $entry.Input) -Raw -Encoding UTF8)
    $manifest.Package.Identity.SetAttribute('Publisher', $Publisher)
    $manifest.Package.Identity.SetAttribute('Version', $Version)
    $manifest.Save((Join-Path $generated $entry.Output))
}
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$install = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.ComponentGroup.UWP.BuildTools -property installationPath
if (!$install) { throw 'Install Visual Studio UWP Build Tools and Windows Application Packaging Project tools.' }
$msbuild = Join-Path $install 'MSBuild\Current\Bin\amd64\MSBuild.exe'
$arguments = @(
    (Join-Path $PSScriptRoot 'Packaging\SnapCopy.Package.wapproj'), '/restore', '/t:Rebuild',
    '/p:Configuration=Release', '/p:Platform=x64', '/p:UapAppxPackageBuildMode=SideloadOnly',
    '/p:AppxBundle=Never', '/p:AppxBundlePlatforms=x64', '/p:AppxPackageSigningEnabled=false',
    "/p:AppxPackageDir=$buildOutput\",
    "/p:SnapCopyAppManifest=$(Join-Path $generated 'App.appxmanifest')",
    "/p:SnapCopyPackageManifest=$(Join-Path $generated 'Package.appxmanifest')", '/v:minimal'
)
& $msbuild @arguments
if ($LASTEXITCODE) { throw "Sideload build failed with exit code $LASTEXITCODE." }
$artifacts = @(Get-ChildItem -LiteralPath $buildOutput -Recurse -Filter 'SnapCopy.Package_*.msix')
if ($artifacts.Count -ne 1) { throw 'Expected exactly one fresh x64 sideload package.' }
$artifact = $artifacts[0]
& (Join-Path $PSScriptRoot 'Test-StorePackage.ps1') -PackagePath $artifact.FullName -ExpectedName $packageName -ExpectedPublisher $Publisher -ExpectedVersion $Version -Development

$packagePath = Join-Path $bundle 'SnapCopyExplorer-x64.msix'
Copy-Item -LiteralPath $artifact.FullName -Destination $packagePath
$dependencySource = Join-Path $artifact.DirectoryName 'Dependencies\x64'
if (Test-Path -LiteralPath $dependencySource) {
    $dependencyTarget = Join-Path $bundle 'Dependencies\x64'
    [IO.Directory]::CreateDirectory($dependencyTarget) | Out-Null
    Get-ChildItem -LiteralPath $dependencySource -File | Where-Object { $_.Extension -in @('.appx', '.msix') } |
        Copy-Item -Destination $dependencyTarget
}

# Validate the bundled runtimes against the actual Release manifest.
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
function Read-PackageManifest([string]$path) {
    $archive = [IO.Compression.ZipFile]::OpenRead($path)
    try {
        $reader = [IO.StreamReader]::new($archive.GetEntry('AppxManifest.xml').Open())
        try { return [xml]$reader.ReadToEnd() } finally { $reader.Dispose() }
    } finally { $archive.Dispose() }
}
$releaseManifest = Read-PackageManifest $packagePath
$runtimeManifests = @(Get-ChildItem -LiteralPath $bundle -Recurse -File | Where-Object {
    $_.Extension -in @('.appx', '.msix') -and $_.FullName -ne $packagePath
} | ForEach-Object { Read-PackageManifest $_.FullName })
foreach ($dependency in $releaseManifest.Package.Dependencies.PackageDependency) {
    $runtimeMatches = @($runtimeManifests | Where-Object {
        $_.Package.Identity.Name -ceq $dependency.Name -and $_.Package.Identity.Publisher -ceq $dependency.Publisher -and
        [version]$_.Package.Identity.Version -ge [version]$dependency.MinVersion -and
        $_.Package.Identity.ProcessorArchitecture -in @('x64', 'neutral')
    })
    if (!$runtimeMatches.Count) { throw "Missing required x64 runtime: $($dependency.Name) $($dependency.MinVersion)" }
}

$signingStatus = 'UNSIGNED - signing is required before installation or public release.'
$certificateHash = $null
if ($certificate) {
    $signtool = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin\10.0.19041.0\x64\signtool.exe'
    & $signtool sign /fd SHA256 /sha1 $CertificateThumbprint /s My /tr $TimestampUrl /td SHA256 $packagePath
    if ($LASTEXITCODE) { throw 'Package signing failed.' }
    if ($SelfSigned) {
        $signature = Get-AuthenticodeSignature -LiteralPath $packagePath
        # MSIX reports CERT_E_UNTRUSTEDROOT (0x800B0109) as UnknownError in Windows PowerShell.
        # Compare Windows' localized error text so no other verification failure is accepted.
        $untrustedRootMessage = [ComponentModel.Win32Exception]::new(-2146762487).Message
        $expectedTrustError = $signature.Status -in @('UnknownError', 'NotTrusted') -and
            $signature.StatusMessage.Trim() -eq $untrustedRootMessage.Trim()
        if (!$signature.SignerCertificate -or $signature.SignerCertificate.Thumbprint -ne $CertificateThumbprint -or
            ($signature.Status -ne 'Valid' -and !$expectedTrustError)) {
            throw "Self-signed package verification failed: $($signature.Status) $($signature.StatusMessage)"
        }
        $publicCertificate = Join-Path $bundle 'SnapCopyExplorer.cer'
        Export-Certificate -Cert $certificate -FilePath $publicCertificate -Type CERT | Out-Null
        $certificateHash = (Get-FileHash -LiteralPath $publicCertificate -Algorithm SHA256).Hash
        $signingStatus = 'SELF-SIGNED TEST BUILD - manual certificate trust is required before installation.'
        Write-Output "PASS: Package signer matches the test certificate (Windows signature status: $($signature.Status))."
    } else {
        & $signtool verify /pa /v $packagePath
        if ($LASTEXITCODE) { throw 'Signature verification failed. Verify the signing certificate trust chain.' }
        $signingStatus = 'SIGNED - signature and trust verified on the build machine; a clean-PC install check is still required.'
    }
}
foreach ($name in $releaseDocuments) {
    Copy-Item -LiteralPath (Join-Path $output $name) -Destination (Join-Path $bundle $name)
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'LICENSE') -Destination (Join-Path $bundle 'LICENSE')
$commit = & git -C $PSScriptRoot rev-parse HEAD
if ($LASTEXITCODE) { throw 'Cannot read source commit.' }
$sourceChanges = @(& git -C $PSScriptRoot status --porcelain)
if ($LASTEXITCODE) { throw 'Cannot read working tree status.' }
$info = [ordered]@{
    version = $Version; tag = 'v' + $packageVersion.ToString(3); architecture = 'x64'; configuration = 'Release'; packageName = $packageName
    publisher = $Publisher; signingStatus = $signingStatus; sourceCommit = $commit
    certificateThumbprint = $CertificateThumbprint; selfSigned = [bool]$SelfSigned
    certificateSha256 = $certificateHash
    workingTreeChanges = $sourceChanges; builtUtc = [DateTime]::UtcNow.ToString('o')
    cleanMachineInstallTest = 'Not run'; published = $false
}
[IO.File]::WriteAllText((Join-Path $bundle 'build-info.json'), ($info | ConvertTo-Json -Depth 4), [Text.UTF8Encoding]::new($false))
& (Join-Path $PSScriptRoot 'Update-SideloadBundle.ps1') -Directory $bundle
[IO.Directory]::CreateDirectory((Split-Path -Parent $output)) | Out-Null
Assert-ProjectDirectory $output
Assert-ProjectDirectory $bundle
Assert-ProjectDirectory $previousOutput
if (Test-Path -LiteralPath $output) { Move-Item -LiteralPath $output -Destination $previousOutput }
try {
    Move-Item -LiteralPath $bundle -Destination $output
    $releaseReplaced = $true
} catch {
    if (Test-Path -LiteralPath $previousOutput) {
        Move-Item -LiteralPath $previousOutput -Destination $output
    }
    throw
}
Write-Output "Built: $(Join-Path $output 'SnapCopyExplorer-x64.msix')"
Write-Output "Bundle: $(Join-Path $output 'SnapCopyExplorer-x64.zip')"
Write-Output "README: $(Join-Path $output 'README.md')"
Write-Output $signingStatus
Write-Output 'This command does not install the package or publish a release.'
} finally {
    if (Test-Path -LiteralPath $workingRoot) {
        Assert-ProjectDirectory $workingRoot
        # Keep the previous release if an interrupted replacement still needs recovery.
        if ((Test-Path -LiteralPath $previousOutput) -and !$releaseReplaced) {
            Write-Warning "Previous release retained for recovery: $previousOutput"
        } else {
            Remove-Item -LiteralPath $workingRoot -Recurse -Force
        }
    }
}
