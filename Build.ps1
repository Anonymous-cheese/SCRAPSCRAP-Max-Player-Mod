[CmdletBinding()]
param([switch]$Test)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $payloads = @{
        'payload\BepInEx-793-win-x64.zip' = '5B63D7D0E92A2448CCD13B738FF95FF1CC1026C6D718555D4DF8E6C824953AC4'
        'payload\ScrapMore.dll' = 'BA6330ACD7187C8DC7EB9D0DBABA307D259BF83C06DE0528B11D06C91CA748EB'
    }
    foreach ($file in $payloads.Keys) {
        if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $payloads[$file]) {
            throw "Package integrity check failed for $file"
        }
    }
    New-Item -ItemType Directory -Path bin -Force | Out-Null
    $wpf = Join-Path (Split-Path $compiler) 'WPF'
    $options = @('/nologo','/platform:x64','/optimize+','/debug-','/codepage:65001',
        '/r:System.IO.Compression.dll','/r:System.Xaml.dll',"/r:$wpf\WindowsBase.dll",
        "/r:$wpf\PresentationCore.dll","/r:$wpf\PresentationFramework.dll",
        '/resource:src\Panel.xaml,Panel.xaml','/resource:payload\BepInEx-793-win-x64.zip,Loader.zip',
        '/resource:payload\ScrapMore.dll,ScrapMore.dll',
        '/resource:notices\BepInEx-LICENSE.txt,LoaderLicense.txt')
    $sources = @(Get-ChildItem src -Filter '*.cs' | ForEach-Object { $_.FullName })
    & $compiler @options /target:winexe /win32icon:src\ScrapMore.ico /win32manifest:src\app.manifest /out:bin\SCRAPSCRAP-Max-Player-Mod.exe @sources
    if ($LASTEXITCODE) { throw 'Installer compilation failed.' }
    if ($Test) {
        & $compiler @options /target:exe /main:ScrapMoreSetup.Checks /out:bin\Checks.exe @sources tests\Checks.cs
        if ($LASTEXITCODE) { throw 'Test compilation failed.' }
        & .\bin\Checks.exe
        if ($LASTEXITCODE) { throw 'Installer checks failed.' }
    }
    Get-FileHash bin\SCRAPSCRAP-Max-Player-Mod.exe -Algorithm SHA256
} finally { Pop-Location }
