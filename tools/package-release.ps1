<#
  Package the full portable folder for a GitHub Release.

  - Excludes __pycache__, *.pyc, dist, .git and existing archives
  - Refuses to package when config.json still points at a personal wallpaper
  - Zips to <OutDir>\<TopName>-v<Version>-win64.zip
  - Splits into .zip.001/.002/... volumes under PartSizeBytes (default 1.9 GiB,
    below GitHub's 2 GiB per-asset limit)
  - Writes SHA256SUMS.txt covering the merged zip and every part

  Usage:
    pwsh -File .\package-release.ps1 -SourceDir "D:\栗子去字幕" -OutDir "D:\栗子去字幕-release" -Version 2.1.3
#>
param(
  [Parameter(Mandatory = $true)][string]$SourceDir,
  [string]$OutDir = (Join-Path $PSScriptRoot '..\release'),
  [string]$Version = '2.1.3',
  [string]$TopName = '栗子去字幕',
  [long]$PartSizeBytes = 1992294400
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$SourceDir = (Resolve-Path -LiteralPath $SourceDir).Path.TrimEnd('\')
$OutDir = [System.IO.Path]::GetFullPath($OutDir)
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

# Safety: never ship a personal wallpaper path
$cfgPath = Join-Path $SourceDir 'config.json'
if (Test-Path -LiteralPath $cfgPath) {
  $cfg = Get-Content -LiteralPath $cfgPath -Raw -Encoding UTF8 | ConvertFrom-Json
  if ($cfg.PSObject.Properties.Name -contains 'bgPath' -and $cfg.bgPath) {
    throw "config.json still contains a personal wallpaper path: $($cfg.bgPath). Reset it before packaging."
  }
}

$excludeDirNames = @('__pycache__', 'dist', '.git')
$excludeFilePatterns = @('*.pyc', '*.partial', '*.zip', '*.zip.*', 'SHA256SUMS.txt')

$files = Get-ChildItem -LiteralPath $SourceDir -Recurse -Force -File | Where-Object {
  $rel = $_.FullName.Substring($SourceDir.Length).TrimStart('\')
  $segments = $rel -split '\\'
  $inExcludedDir = $false
  foreach ($seg in $segments[0..([Math]::Max(0, $segments.Count - 2))]) {
    if ($excludeDirNames -contains $seg) { $inExcludedDir = $true; break }
  }
  if ($inExcludedDir) { return $false }
  foreach ($pat in $excludeFilePatterns) { if ($_.Name -like $pat) { return $false } }
  return $true
}

$zipName = "{0}-v{1}-win64.zip" -f $TopName, $Version
$zipPath = Join-Path $OutDir $zipName
if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }

Write-Host ("Packaging {0} files ({1:N2} MB) ..." -f $files.Count, (($files | Measure-Object Length -Sum).Sum / 1MB))
$archive = [System.IO.Compression.ZipFile]::Open($zipPath, 'Create')
try {
  $i = 0
  foreach ($f in $files) {
    $rel = $f.FullName.Substring($SourceDir.Length).TrimStart('\') -replace '\\', '/'
    $entryName = "$TopName/$rel"
    [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
      $archive, $f.FullName, $entryName, [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
    $i++
    if ($i % 250 -eq 0) { Write-Host ("  {0}/{1} entries ..." -f $i, $files.Count) }
  }
} finally {
  $archive.Dispose()
}
$zipSize = (Get-Item -LiteralPath $zipPath).Length
Write-Host ("Zip created: {0} ({1:N0} bytes / {2:N2} MB)" -f $zipPath, $zipSize, ($zipSize / 1MB))

$sums = New-Object System.Collections.Generic.List[string]

function Add-Sum([string]$Path) {
  $h = (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
  $sums.Add(("{0}  {1}" -f $h, (Split-Path -Leaf $Path)))
}

if ($zipSize -gt $PartSizeBytes) {
  Write-Host ("Splitting into volumes of {0:N0} bytes ..." -f $PartSizeBytes)
  $in = [System.IO.File]::OpenRead($zipPath)
  try {
    $buf = New-Object byte[] (4194304)
    $index = 1
    while ($in.Position -lt $in.Length) {
      $partPath = "{0}.{1:D3}" -f $zipPath, $index
      $outStream = [System.IO.File]::Create($partPath)
      try {
        $written = 0L
        while ($written -lt $PartSizeBytes -and $in.Position -lt $in.Length) {
          $want = [int][Math]::Min([long]$buf.Length, $PartSizeBytes - $written)
          $n = $in.Read($buf, 0, $want)
          if ($n -le 0) { break }
          $outStream.Write($buf, 0, $n)
          $written += $n
        }
      } finally { $outStream.Dispose() }
      Write-Host ("  part {0}: {1:N0} bytes" -f $index, $written)
      Add-Sum $partPath
      $index++
    }
  } finally { $in.Dispose() }
} else {
  Write-Host 'Zip fits in a single release asset; no split needed.'
}

Add-Sum $zipPath
$sumsPath = Join-Path $OutDir 'SHA256SUMS.txt'
# UTF-8 with BOM so Windows PowerShell 5.1 reads the Chinese file names correctly
[System.IO.File]::WriteAllLines($sumsPath, $sums, (New-Object System.Text.UTF8Encoding($true)))
Write-Host ("Checksums written: {0}" -f $sumsPath)
Write-Host 'Done.'
