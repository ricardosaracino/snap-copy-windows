param(
    [string]$Version,
    [string]$Publisher,
    [string]$CertificateThumbprint,
    [switch]$SelfSigned,
    [string]$TimestampUrl = 'http://timestamp.digicert.com'
)

$ErrorActionPreference = 'Stop'

$tool = "$PSScriptRoot\Packaging\Tool"
$output = "$PSScriptRoot\releases\latest\download"
$work = "$PSScriptRoot\obj\Sideload\$([guid]::NewGuid().ToString('N'))"
$download = "$work\Download"
$previous = "$work\PreviousDownload"
$documents = 'README.md', 'BUILD.md', 'UPLOAD.md', 'RELEASE-NOTES.md'

function Assert-ReleaseDirectory([string]$Path) {

    $current = [IO.Path]::GetFullPath($Path)

    if (!$current.StartsWith("$PSScriptRoot\", [StringComparison]::OrdinalIgnoreCase)) {
        throw "Directory is outside the project: $current"
    }

    while ($current -ne $PSScriptRoot) {
        if ((Test-Path -LiteralPath $current) -and
            ((Get-Item -LiteralPath $current -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Refusing a linked directory: $current"
        }

        $current = [IO.Path]::GetDirectoryName($current)
    }
}

Assert-ReleaseDirectory $work
Assert-ReleaseDirectory $output

foreach ($name in $documents) {
    if (!(Test-Path -LiteralPath "$output\$name" -PathType Leaf)) {
        throw "Missing release document: $name"
    }
}

$manifest = [xml](Get-Content -LiteralPath "$PSScriptRoot\Packaging\Package.appxmanifest" -Raw -Encoding UTF8)
$identity = $manifest.Package.Identity

if (!$Version) {
    $Version = $identity.Version
}

if (($SelfSigned -or $CertificateThumbprint) -and ([uri]$TimestampUrl).Scheme -notin 'http', 'https') {
    throw 'Use an HTTP or HTTPS timestamp service.'
}

if ($CertificateThumbprint) {
    $CertificateThumbprint = $CertificateThumbprint.Replace(' ', '')

    if ($CertificateThumbprint -notmatch '^[A-Fa-f0-9]{40}$') {
        throw 'Invalid certificate thumbprint.'
    }

    $certificate = Get-Item -LiteralPath "Cert:\CurrentUser\My\$CertificateThumbprint"

    if (!$certificate.HasPrivateKey -or $certificate.NotAfter -le (Get-Date) -or $certificate.NotBefore -gt (Get-Date) -or
        $certificate.EnhancedKeyUsageList.ObjectId -notcontains '1.3.6.1.5.5.7.3.3') {
        throw 'Use a valid code-signing certificate with an accessible private key.'
    }

    if ($SelfSigned -and $certificate.Subject -cne $certificate.Issuer) {
        throw 'Expected a self-signed test certificate.'
    }

    if ($Publisher -and $Publisher -cne $certificate.Subject) {
        throw 'Publisher must exactly match the certificate subject.'
    }

    $Publisher = $certificate.Subject
}

if (!$Publisher) {
    $Publisher = $identity.Publisher
}

$replaced = $false

try {

    # Windows PowerShell strips literal quotes from native arguments without escaping.
    $subject = if ($PSVersionTable.PSEdition -eq 'Desktop') {
        $Publisher.Replace('"', '\"')
    } else {
        $Publisher
    }

    dotnet run --project $tool -c Release -- sideload $work $Version $subject

    if ($LASTEXITCODE) {
        throw 'Sideload build failed. See the errors above.'
    }

    if ($SelfSigned -and !$CertificateThumbprint) {
        $certificate = New-SelfSignedCertificate -Type Custom -Subject $Publisher `
            -FriendlyName 'Snap Copy sideload test signing' -CertStoreLocation 'Cert:\CurrentUser\My' `
            -KeyAlgorithm RSA -KeyLength 3072 -HashAlgorithm SHA256 -KeyUsage DigitalSignature `
            -KeyExportPolicy NonExportable -NotAfter (Get-Date).AddYears(1) `
            -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}')
        $CertificateThumbprint = $certificate.Thumbprint

        Write-Output "Created test certificate in CurrentUser\My: $CertificateThumbprint"

        if ($certificate.Subject -cne $Publisher) {
            throw 'Publisher must exactly match the certificate subject.'
        }
    }

    $package = "$download\SnapCopyExplorer-x64.msix"
    $signingStatus = 'UNSIGNED - signing required before installation or public release.'
    $certificateHash = $null

    if ($CertificateThumbprint) {
        $signtool = "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.0.19041.0\x64\signtool.exe"

        & $signtool sign /fd SHA256 /sha1 $CertificateThumbprint /s My /tr $TimestampUrl /td SHA256 $package

        if ($LASTEXITCODE) {
            throw 'Package signing failed.'
        }

        if ($SelfSigned) {
            $signature = Get-AuthenticodeSignature -LiteralPath $package

            # Allow only CERT_E_UNTRUSTEDROOT for the exact test signer.
            $untrusted = [ComponentModel.Win32Exception]::new(-2146762487).Message.Trim()
            $expected = $signature.Status -in 'UnknownError', 'NotTrusted' -and $signature.StatusMessage.Trim() -eq $untrusted

            if ($signature.SignerCertificate.Thumbprint -ne $CertificateThumbprint -or
                ($signature.Status -ne 'Valid' -and !$expected)) {
                throw "Test signature verification failed: $($signature.StatusMessage)"
            }

            $public = "$download\SnapCopyExplorer.cer"
            Export-Certificate -Cert $certificate -FilePath $public -Type CERT | Out-Null
            $certificateHash = (Get-FileHash -LiteralPath $public).Hash
            $signingStatus = 'SELF-SIGNED TEST BUILD - manual certificate trust required.'
        } else {
            & $signtool verify /pa /v $package

            if ($LASTEXITCODE) {
                throw 'Signature verification failed.'
            }

            $signingStatus = 'SIGNED - trust verified locally. A clean-PC installation test is still required.'
        }
    }

    foreach ($name in $documents) {
        Copy-Item -LiteralPath "$output\$name" -Destination $download
    }

    Copy-Item -LiteralPath "$PSScriptRoot\LICENSE" -Destination $download

    $commit = git -C $PSScriptRoot rev-parse HEAD

    if ($LASTEXITCODE) {
        throw 'Cannot read source commit.'
    }

    $changes = @(git -C $PSScriptRoot status --porcelain)

    if ($LASTEXITCODE) {
        throw 'Cannot read working tree status.'
    }

    $info = [ordered]@{
        version = $Version
        tag = 'v' + ([version]$Version).ToString(3)
        architecture = 'x64'
        configuration = 'Release'
        packageName = $identity.Name
        publisher = $Publisher
        signingStatus = $signingStatus
        sourceCommit = $commit
        certificateThumbprint = $CertificateThumbprint
        selfSigned = [bool]$SelfSigned
        certificateSha256 = $certificateHash
        workingTreeChanges = $changes
        builtUtc = [DateTime]::UtcNow.ToString('o')
        cleanMachineInstallTest = 'Not run'
        published = $false
    }

    [IO.File]::WriteAllText("$download\build-info.json", ($info | ConvertTo-Json))

    dotnet run --project $tool -c Release --no-build -- bundle $download

    if ($LASTEXITCODE) {
        throw 'Sideload bundle verification failed.'
    }

    Assert-ReleaseDirectory $output
    Assert-ReleaseDirectory $download
    Assert-ReleaseDirectory $previous

    [IO.Directory]::Move($output, $previous)

    try {

        [IO.Directory]::Move($download, $output)
        $replaced = $true

    } catch {

        [IO.Directory]::Move($previous, $output)

        throw
    }

    Write-Output "Built $output\SnapCopyExplorer-x64.zip"
    Write-Output $signingStatus

} finally {

    if (Test-Path -LiteralPath $work) {
        Assert-ReleaseDirectory $work

        if ((Test-Path -LiteralPath $previous) -and !$replaced) {
            Write-Warning "Previous release retained for recovery: $previous"
        } else {
            Remove-Item -LiteralPath $work -Recurse -Force
        }
    }
}
