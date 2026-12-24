$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
$prevTemp=$env:TEMP
$prevTmp=$env:TMP
try {
    $build=Join-Path $PSScriptRoot 'build'
    $env:TEMP=$env:TMP=$build
    $out=Join-Path $PSScriptRoot 'dist'
    $null=New-Item -ItemType Directory -Force -Path $out
    $setup=Join-Path $out 'MathSnap-v1.1.2-Setup.exe'
    $zip=Join-Path $out 'MathSnap-v1.1.2-Portable.zip'
    if((Test-Path -LiteralPath $setup) -or (Test-Path -LiteralPath $zip)){throw '已有发行包，禁止覆盖。请先归档。'}
    if((Get-Content build/test-log.txt -Tail 1) -notmatch '^\d+ checks passed$'){throw '请先运行测试'}
    $csc=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    & $csc /nologo /platform:x64 /codepage:65001 /target:winexe /win32icon:assets\MathSnap.ico /reference:System.Windows.Forms.dll '/resource:MathSnap.exe,MathSnap.exe' '/resource:使用说明.md,使用说明.md' /out:build\Setup.exe Installer.cs
    if($LASTEXITCODE -ne 0){throw '安装器编译失败'}
    $proc=Start-Process -FilePath (Join-Path $build 'Setup.exe') -ArgumentList '--test-local' -Wait -PassThru -WindowStyle Hidden
    if($proc.ExitCode -ne 0){throw '安装自测失败'}
    $testDir=Get-ChildItem -LiteralPath $build -Directory -Filter 'install-test-*' | Sort-Object CreationTime -Descending | Select-Object -First 1
    $files=@('MathSnap.exe','使用说明.md')
    foreach($name in $files){
        if((Get-FileHash -LiteralPath (Join-Path $testDir.FullName $name)).Hash -ne (Get-FileHash -LiteralPath $name).Hash){throw '安装文件不匹配'}
    }
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $z=[IO.Compression.ZipFile]::Open($zip,[IO.Compression.ZipArchiveMode]::Create)
    try{foreach($file in $files){$null=[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z,(Join-Path $PSScriptRoot $file),$file)}}finally{$z.Dispose()}
    $z=[IO.Compression.ZipFile]::OpenRead($zip)
    try{
        if($z.Entries.Count -ne 2){throw 'ZIP entries'}
        foreach($file in $files){
            $stream=$z.GetEntry($file).Open()
            try{if((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath $file).Hash){throw 'archive hash mismatch'}}finally{$stream.Dispose()}
        }
    }finally{$z.Dispose()}
    [IO.File]::Copy((Join-Path $build 'Setup.exe'),$setup)
    Get-FileHash -LiteralPath 'MathSnap.exe',$setup,$zip | ForEach-Object {$_.Hash+'  '+(Split-Path -Leaf $_.Path)} | Set-Content -LiteralPath (Join-Path $out 'SHA256.txt') -Encoding UTF8
    Get-Content -LiteralPath (Join-Path $out 'SHA256.txt')
}finally{
    $env:TEMP=$prevTemp
    $env:TMP=$prevTmp
    Pop-Location
}
