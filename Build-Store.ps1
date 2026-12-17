param(
    [string]$ConfigPath = (Join-Path $PSScriptRoot 'Packaging\StoreConfig.json'),
    [switch]$Development,
    [switch]$ValidateOnly
)

$ErrorActionPreference = 'Stop'

$baseManifest = [xml](Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Packaging\Package.appxmanifest') -Raw -Encoding UTF8)
$appManifest = [xml](Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Package.appxmanifest') -Raw -Encoding UTF8)
$sourceVersion = $baseManifest.Package.Identity.Version

if ($appManifest.Package.Identity.Version -cne $sourceVersion) {
    throw 'The app and packaging manifests must have the same release version.'
}

if ($Development) {
    # A separate identity prevents a packaging check from replacing the installed app.
    $settings = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'AppSettings.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    $config = [pscustomobject]@{
        packageName = 'SnapCopy.StorePreview'
        publisher = 'CN=SnapCopy'
        publisherDisplayName = 'Snap Copy Development'
        version = $sourceVersion
        privacyPolicyUrl = $settings.privacyPolicyUrl
    }
} else {
    if (!(Test-Path -LiteralPath $ConfigPath)) {
        throw 'Copy Packaging/StoreConfig.example.json to Packaging/StoreConfig.json and fill in the exact Partner Center identity and published privacy-policy URL. Use -Development for a Release packaging check with a test identity.'
    }

    $config = Get-Content -LiteralPath $ConfigPath -Raw -Encoding UTF8 | ConvertFrom-Json

    foreach ($field in @('packageName', 'publisher', 'publisherDisplayName', 'version', 'privacyPolicyUrl')) {
        if ([string]::IsNullOrWhiteSpace($config.$field)) {
            throw "Store configuration is missing '$field'."
        }
    }

    if ($config.packageName -in @('SnapCopy.Explorer', 'SnapCopy.StorePreview') -or $config.publisher -eq 'CN=SnapCopy') {
        throw 'The local development identity cannot be submitted. Enter the exact identity assigned by Partner Center.'
    }
}

$policy = $null

if (![uri]::TryCreate($config.privacyPolicyUrl, [UriKind]::Absolute, [ref]$policy) -or
    $policy.Scheme -ne 'https' -or $policy.IsLoopback -or $policy.UserInfo -or
    $policy.Host -match '(^|\.)example\.(com|org|net)$') {
    throw 'privacyPolicyUrl must be the public HTTPS URL of your published policy.'
}

if ($policy.Host -eq 'snapcopy.cc' -and $policy.AbsolutePath -eq '/') {
    throw 'Use the direct privacy policy URL https://snapcopy.cc/privacy-policy instead of the homepage.'
}

if ($config.packageName -notmatch '^[A-Za-z0-9.-]{3,50}$') {
    throw 'packageName must be a valid Microsoft package identity name (3-50 letters, digits, dots, or hyphens).'
}

if ($config.publisher -notmatch '^CN=.+') {
    throw 'publisher must contain the complete Publisher value from Partner Center, starting with CN=.'
}

$version = $null

if (![version]::TryParse($config.version, [ref]$version) -or $version.Revision -ne 0 -or
    $version.Major -lt 1 -or $version.Major -gt 65535 -or
    $version.Minor -gt 65535 -or $version.Build -lt 0 -or $version.Build -gt 65535) {
    throw 'Use a four-part package version. The Store reserves the final component, which must be 0.'
}

if ($version -lt [version]$sourceVersion) {
    throw "Store version $version is older than the source release $sourceVersion. Update version in $ConfigPath."
}

if ($ValidateOnly) {
    Write-Output "Valid configuration for $($config.packageName) $version ($($config.privacyPolicyUrl))."

    return
}

$mode = if ($Development) {
    'Development'
} else {
    'Submission'
}

$generated = Join-Path $PSScriptRoot "obj\Store\$mode"

[IO.Directory]::CreateDirectory($generated) | Out-Null

foreach ($entry in @(
    @{ Input = 'Package.appxmanifest'; Output = 'App.appxmanifest' },
    @{ Input = 'Packaging\Package.appxmanifest'; Output = 'Package.appxmanifest' }
)) {
    $manifest = [xml](Get-Content -LiteralPath (Join-Path $PSScriptRoot $entry.Input) -Raw -Encoding UTF8)

    $manifest.Package.Identity.SetAttribute('Name', $config.packageName)
    $manifest.Package.Identity.SetAttribute('Publisher', $config.publisher)
    $manifest.Package.Identity.SetAttribute('Version', $config.version)
    $manifest.Package.Properties.PublisherDisplayName = $config.publisherDisplayName
    $manifest.Save((Join-Path $generated $entry.Output))
}

$settingsPath = Join-Path $generated 'AppSettings.json'

[IO.File]::WriteAllText($settingsPath, (@{ privacyPolicyUrl = $config.privacyPolicyUrl } | ConvertTo-Json))

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$install = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.ComponentGroup.UWP.BuildTools -property installationPath

if (!$install) {
    throw 'Install Visual Studio UWP Build Tools and Windows Application Packaging Project tools.'
}

$msbuild = Join-Path $install 'MSBuild\Current\Bin\amd64\MSBuild.exe'
$output = Join-Path $PSScriptRoot "bin\Store\$mode"
$buildStarted = Get-Date

# WAP reuses an upload staging directory across identities and configurations.
# Rebuild clears cached manifests and payloads before creating the upload archive.
$arguments = @(
    (Join-Path $PSScriptRoot 'Packaging\SnapCopy.Package.wapproj'), '/restore', '/t:Rebuild',
    '/p:Configuration=Release', '/p:Platform=x64',
    '/p:AppxPackageSigningEnabled=false', '/p:UapAppxPackageBuildMode=StoreUpload', "/p:AppxPackageDir=$output\",
    "/p:SnapCopyAppManifest=$(Join-Path $generated 'App.appxmanifest')",
    "/p:SnapCopyPackageManifest=$(Join-Path $generated 'Package.appxmanifest')",
    "/p:SnapCopyAppSettings=$settingsPath", '/v:minimal'
)

& $msbuild @arguments

if ($LASTEXITCODE) {
    throw "Store packaging failed with exit code $LASTEXITCODE."
}

$baseName = "SnapCopy.Package_$($version)_x64"
$artifact = Join-Path $output "$baseName.msixupload"
$testPackage = Join-Path $output "$($baseName)_Test\$baseName.msix"
$expected = @{
    ExpectedName = $config.packageName
    ExpectedPublisher = $config.publisher
    ExpectedVersion = $config.version
    ExpectedPublisherDisplayName = $config.publisherDisplayName
    ExpectedPrivacyPolicyUrl = $config.privacyPolicyUrl
    Development = $Development
}

foreach ($path in @($artifact, $testPackage)) {
    if (!(Test-Path -LiteralPath $path -PathType Leaf) -or (Get-Item -LiteralPath $path).LastWriteTime -lt $buildStarted.AddSeconds(-2)) {
        throw "The build did not produce a fresh $path."
    }
}

$check = Join-Path $PSScriptRoot 'Test-StorePackage.ps1'
$dependencies = Join-Path (Split-Path -Parent $testPackage) 'Dependencies\x64'
& $check -PackagePath $artifact @expected
& $check -PackagePath $testPackage -DependencyPath $dependencies @expected

if (!$Development) {
    & (Join-Path $PSScriptRoot 'Packaging\Export-StoreListing.ps1') -OutputDirectory (Join-Path $output 'Listing')
}

$hash = (Get-FileHash -LiteralPath $artifact -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$artifact.sha256", "$hash  $baseName.msixupload" + [char]10)

Write-Output "Built $mode package: $artifact"
Write-Output "SHA256: $hash"
Write-Output "Certification test package: $testPackage"
Write-Output 'Windows App Certification Kit and Partner Center certification have not been run by this build command.'
