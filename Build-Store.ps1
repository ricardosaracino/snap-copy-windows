param(
    [string]$ConfigPath,
    [Alias('Development')][switch]$Preview,
    [switch]$ValidateOnly
)

$ErrorActionPreference = 'Stop'

if (!$ConfigPath) {
    $ConfigPath = "$PSScriptRoot\Packaging\StoreConfig.json"
}

$action = if ($ValidateOnly) {
    'validate'
} else {
    'store'
}

$config = if ($Preview) {
    '--preview'
} else {
    $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ConfigPath)
}

dotnet run --project "$PSScriptRoot\Packaging\Tool" -c Release -- $action $config

if ($LASTEXITCODE) {
    throw 'Store packaging failed. See the errors above.'
}
