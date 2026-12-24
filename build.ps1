param([switch]$Test)
$ErrorActionPreference='Stop'
$saveTemp=$env:TEMP
$saveTmp=$env:TMP
Push-Location -LiteralPath $PSScriptRoot
try {
    $null=New-Item -ItemType Directory -Force -Path '.\build'
    $env:TEMP=$env:TMP=Join-Path $PSScriptRoot 'build'
    $fx=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
    $csc=Join-Path $fx 'csc.exe'
    $opts=@('/nologo','/noconfig','/optimize+','/platform:x64','/codepage:65001','/langversion:5',
        '/win32manifest:src\app.manifest','/win32icon:assets\MathSnap.ico',
        '/resource:assets\support.jpg,support','/resource:assets\MathSnap.ico,icon','/resource:assets\surface.png,surface','/resource:src\Main.xaml,window')
    foreach ($lib in 'System','System.Core','System.Net.Http','System.Web.Extensions','System.Security','System.Xml','System.Xaml','System.Drawing','System.Windows.Forms','WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework') {
        $opts+="/reference:$fx\$lib.dll"
    }
    $files=@(Get-ChildItem -LiteralPath 'src' -Filter '*.cs' | ForEach-Object {$_.FullName})
    if ($Test) {
        $opts+='/define:TESTS','/target:exe','/main:MathSnap.Tests','/out:build\Checks.exe'
        $files+=@(Get-ChildItem -LiteralPath 'tests' -Filter '*.cs' | ForEach-Object {$_.FullName})
    } else {
        $opts+='/target:winexe','/main:MathSnap.Program','/out:build\MathSnap.exe'
    }
    & $csc @opts @files
    if ($LASTEXITCODE -ne 0) { throw '编译失败' }
    if ($Test) {
        & .\build\Checks.exe
        if ($LASTEXITCODE -ne 0) { throw '验证未通过' }
    } else {
        Copy-Item -LiteralPath '.\build\MathSnap.exe' -Destination '.\MathSnap.exe' -Force
        Write-Output "已生成 $PSScriptRoot\MathSnap.exe"
    }
} finally {
    $env:TEMP=$saveTemp
    $env:TMP=$saveTmp
    Pop-Location
}
