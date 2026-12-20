$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
$root = Split-Path -Parent $PSScriptRoot
$exePath = Join-Path $root 'AgentBreak.exe'
$exe = [IO.File]::ReadAllBytes($exePath)
$asm = [Reflection.Assembly]::Load($exe)
$name = $asm.GetName()
if ($name.Name -ne 'AgentBreak') { throw 'Unexpected assembly name' }
$version = $name.Version.ToString(3)
$prefix = "AgentBreak-v$version-win-x64"
$dist = [IO.Directory]::CreateDirectory((Join-Path $root 'dist')).FullName
$zipPath = Join-Path $dist "$prefix.zip"
$utf8 = [Text.UTF8Encoding]::new($false)
$docsEncoding = [Text.UTF8Encoding]::new($true)
$entries = [ordered]@{ 'AgentBreak.exe' = $exe }
foreach ($doc in '使用说明.txt','免责声明.txt') {
    $body = [IO.File]::ReadAllText((Join-Path $PSScriptRoot $doc),$utf8)
    $body = ($body.TrimEnd() + [Environment]::NewLine) -replace '\r?\n',([Environment]::NewLine)
    $entries[$doc] = [byte[]]($docsEncoding.GetPreamble() + $docsEncoding.GetBytes($body))
}
# Extract the exact attribution text embedded in this build.
$notices = $asm.GetManifestResourceStream('Licenses')
if (!$notices) { throw 'No third-party notices in binary' }
$buffer = [IO.MemoryStream]::new()
try {
    $notices.CopyTo($buffer)
    $entries['第三方许可.txt'] = $buffer.ToArray()
} finally { $notices.Dispose(); $buffer.Dispose() }
$memory = [IO.MemoryStream]::new()
try {
    $zip = [IO.Compression.ZipArchive]::new($memory,[IO.Compression.ZipArchiveMode]::Create,$true,$utf8)
    try {
        foreach ($item in $entries.GetEnumerator()) {
            $entry = $zip.CreateEntry("AgentBreak/$($item.Key)",[IO.Compression.CompressionLevel]::Optimal)
            $entry.LastWriteTime = [DateTimeOffset]([IO.File]::GetLastWriteTime($exePath))
            $stream = $entry.Open()
            try { $stream.Write($item.Value,0,$item.Value.Length) } finally { $stream.Dispose() }
        }
    } finally { $zip.Dispose() }
    [IO.File]::WriteAllBytes($zipPath,$memory.ToArray())
} finally { $memory.Dispose() }
$hash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllLines("$zipPath.sha256",[string[]]@("$hash  $prefix.zip"),[Text.Encoding]::ASCII)
Get-Item -LiteralPath $zipPath,"$zipPath.sha256" | Select-Object FullName,Length
Write-Output $hash
