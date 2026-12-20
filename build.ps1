param([switch]$Test,[switch]$Stage)
$ErrorActionPreference = "Stop"
Set-Location -LiteralPath $PSScriptRoot
New-Item -ItemType Directory -Path build -Force | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.Drawing
function Get-PinnedLibrary($name,$id,$version,$hash,$files) {
    $file = Join-Path $PSScriptRoot "build\$name.zip"
    if (!(Test-Path -LiteralPath $file)) {
        & curl.exe -fLsS --retry 2 "https://api.nuget.org/v3-flatcontainer/$id/$version/$id.$version.nupkg" -o $file
        if ($LASTEXITCODE) { throw "Download failed: $name" }
    }
    if ((Get-FileHash -LiteralPath $file).Hash -ne $hash) { throw "Bad package hash: $file" }
    $zip=[IO.Compression.ZipFile]::OpenRead($file)
    try {
        foreach ($key in $files.Keys) {
            $dest=Join-Path $PSScriptRoot "build\$($files[$key])"
            [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry($key),$dest,$true)
        }
    } finally { $zip.Dispose() }
}
Get-PinnedLibrary webview2 microsoft.web.webview2 1.0.4370.26 1C0DACAC84B70109B3FD42F90C53A0BA942ABC3A87590D7A4E0CCD86E4A06CF4 @{
 "lib/net462/Microsoft.Web.WebView2.Core.dll"="Microsoft.Web.WebView2.Core.dll"
 "lib/net462/Microsoft.Web.WebView2.WinForms.dll"="Microsoft.Web.WebView2.WinForms.dll"
 "build/native/x64/WebView2Loader.dll"="WebView2Loader.dll"
 "LICENSE.txt"="WebView2.txt"
 "NOTICE.txt"="Notice.txt"
}
Get-PinnedLibrary zstd zstd.native 1.5.7.1 143C98B24D69E945475EE863838FD97DE816675D14008F5D4C50B81B6BAF905C @{
 "runtimes/win-x64/native/libzstd.dll"="libzstd.dll"
 "licenses/license.txt"="ZstdNative.txt"
 "licenses/zstdlicense.txt"="Zstd.txt"
}
$licenses=foreach($p in 'WebView2','Notice','ZstdNative','Zstd') { $p; Get-Content "build\$p.txt" -Encoding UTF8; "" }
$licenses | Set-Content build\Licenses.txt -Encoding UTF8
$compiler="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$common=@('/nologo','/codepage:65001','/optimize+','/platform:x64','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:build\Microsoft.Web.WebView2.Core.dll','/r:build\Microsoft.Web.WebView2.WinForms.dll')
foreach($dll in 'Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','WebView2Loader.dll','libzstd.dll'){
    $out=[IO.File]::Create("$PSScriptRoot\build\$dll.gz")
    $gzip=New-Object IO.Compression.GZipStream($out,[IO.Compression.CompressionMode]::Compress)
    try {
        $bytes=[IO.File]::ReadAllBytes("$PSScriptRoot\build\$dll")
        $gzip.Write($bytes,0,$bytes.Length)
    } finally { $gzip.Dispose(); $out.Dispose() }
    $common+="/resource:build\$dll.gz,$dll.gz"
}
$common+='/resource:build\Licenses.txt,Licenses'
& $compiler /nologo /r:System.Drawing.dll /out:build\IconTool.exe src\IconTool.cs src\Artwork.cs
if($LASTEXITCODE){throw 'Icon build failed'}
& .\build\IconTool.exe
if($LASTEXITCODE){throw 'Icon creation failed'}
$common+='/win32icon:build\AgentBreak.ico'
$common+='/win32manifest:src\app.manifest'
$sources=(Get-ChildItem src\*.cs -Exclude IconTool.cs).FullName
$exe=if($Stage){'build\AgentBreak.exe'}else{'AgentBreak.exe'}
& $compiler @common /target:winexe /main:AgentBreak.Program "/out:$exe" @sources
if ($LASTEXITCODE) { throw "Build failed" }
Get-Item -LiteralPath $exe | Select-Object FullName,Length
if ($Test) {
    New-Item -ItemType Directory -Path build\isolated -Force | Out-Null
    & $compiler @common /define:TEST /target:exe /main:AgentBreak.Tests /out:build\isolated\Tests.exe @sources tests\Tests.cs
    if ($LASTEXITCODE) { throw "Test build failed" }
    & .\build\isolated\Tests.exe
    if ($LASTEXITCODE) { throw "Tests failed" }
}
