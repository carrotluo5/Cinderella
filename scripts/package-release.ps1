param(
    [Parameter(Mandatory)]
    [string]$PublishDirectory,
    [Parameter(Mandatory)]
    [string]$OutputDirectory,
    [Parameter(Mandatory)]
    [string]$InnoCompiler,
    [Parameter(Mandatory)]
    [string]$GitHubRepository
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
& (Join-Path $root 'shared\launcher-kit\scripts\package-windows-release.ps1') `
    -AppRoot $root `
    -AppName 'Cinderella' `
    -PublishDirectory $PublishDirectory `
    -OutputDirectory $OutputDirectory `
    -InnoCompiler $InnoCompiler `
    -GitHubRepository $GitHubRepository `
    -InnoScriptPath 'installer\Cinderella.iss' `
    -AssetsFilePath 'src\Cinderella.Host\obj\project.assets.json' `
    -ForbiddenRuntimePaths @('logs', 'config.json', 'playtime.json', 'WebView2', 'CustomMedia', 'CustomToolIcons', 'accounts', 'AccountSnapshots') `
    -RequiredFiles @(
        'Cinderella.exe',
        'Cinderella.dll',
        'Cinderella.Core.dll',
        'LauncherKit.Core.dll',
        'LauncherKit.Host.Wpf.dll',
        'Cinderella.runtimeconfig.json',
        'Cinderella.deps.json',
        'wwwroot\index.html',
        'Resources\cinderella.ico',
        'coreclr.dll',
        'hostfxr.dll',
        'hostpolicy.dll'
    ) `
    -RequiredNativeDlls @('WebView2Loader.dll') `
    -NuGetNoticePackages @('Microsoft.Web.WebView2') `
    -PayloadTempPrefix '.cinderella-payload-' `
    -EmitLatestJson
exit $LASTEXITCODE
