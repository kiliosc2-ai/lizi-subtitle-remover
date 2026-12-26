<#
  Merge split release volumes (name.zip.001, name.zip.002, ...) into name.zip,
  verify it against SHA256SUMS.txt, and extract it to this folder.

  Usage:
    pwsh -File .\merge-parts.ps1
    pwsh -File .\merge-parts.ps1 -Dir "D:\Downloads" -Name "栗子去字幕-v2.1.3-win64.zip"
#>
param(
  [string]$Dir = $PSScriptRoot,
  [string]$Name = ''
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem

if (-not $Name) {
  $first = Get-ChildItem -LiteralPath $Dir -Filter '*.zip.001' | Select-Object -First 1
  if (-not $first) { throw "No .zip.001 part found in '$Dir'." }
  $Name = $first.Name.Substring(0, $first.Name.Length - 4)
}

$parts = @(Get-ChildItem -LiteralPath $Dir -Filter ($Name + '.*') |
  Where-Object { $_.Name -match '\.\d{3}$' } | Sort-Object Name)
if ($parts.Count -eq 0) { throw "No split parts found for $Name." }

$out = Join-Path $Dir $Name
if (Test-Path -LiteralPath $out) {
  Write-Host "Merged file already exists: $out"
} else {
  $fs = [System.IO.File]::Create($out)
  try {
    foreach ($p in $parts) {
      Write-Host ("+ {0}" -f $p.Name)
      $in = [System.IO.File]::OpenRead($p.FullName)
      try { $in.CopyTo($fs, 4194304) } finally { $in.Dispose() }
    }
  } finally { $fs.Dispose() }
  Write-Host ("Merged {0} parts -> {1} ({2:N0} bytes)" -f $parts.Count, $out, (Get-Item -LiteralPath $out).Length)
}

$sums = Join-Path $Dir 'SHA256SUMS.txt'
if (Test-Path -LiteralPath $sums) {
  $pattern = '^[0-9a-fA-F]{64}\s+' + [regex]::Escape($Name) + '\s*$'
  $line = Get-Content -LiteralPath $sums | Where-Object { $_ -match $pattern } | Select-Object -First 1
  if ($line) {
    $expected = ($line -split '\s+')[0].ToLowerInvariant()
    Write-Host 'Computing SHA256 ...'
    $actual = (Get-FileHash -LiteralPath $out -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($expected -ne $actual) { throw "SHA256 mismatch: expected $expected, got $actual" }
    Write-Host 'SHA256 OK'
  } else {
    Write-Host "WARNING: $Name is not listed in SHA256SUMS.txt; skipping SHA256 check."
  }
} else {
  Write-Host 'WARNING: SHA256SUMS.txt not found; skipping SHA256 check.'
}

try {
  [System.IO.Compression.ZipFile]::ExtractToDirectory($out, $Dir)
  Write-Host "Extracted to: $Dir"
} catch {
  Write-Host ("Extraction skipped/failed: " + $_.Exception.Message)
  Write-Host "Please extract $out manually (right-click > Extract All, or 7-Zip)."
}

Write-Host 'Done. Run 栗子去字幕.exe inside the extracted folder.'
