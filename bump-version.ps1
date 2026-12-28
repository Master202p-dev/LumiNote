# Использование:
#   powershell -File .\bump-version.ps1 -Type minor   # 1.0 -> 1.1, ..., 1.9 -> 2.0
#   powershell -File .\bump-version.ps1 -Type major   # 1.0 -> 2.0, 1.7 -> 2.0, 2.4 -> 3.0
param([ValidateSet('minor','major')][string]$Type = 'minor')
$ErrorActionPreference = 'Stop'
$vFile = Join-Path $PSScriptRoot 'VERSION'
$raw = (Get-Content $vFile -Raw -Encoding UTF8).Trim()
if ($raw -notmatch '^(\d+)\.(\d)$') {
    throw "Неверный формат VERSION: '$raw'. Ожидается X.Y (одна цифра после точки, например 1.4 или 2.2)."
}
$major = [int]$Matches[1]
$minor = [int]$Matches[2]
if ($Type -eq 'major') {
    $major++
    $minor = 0
} else {
    if ($minor -ge 9) { $major++; $minor = 0 }
    else { $minor++ }
}
$next = "$major.$minor"
[System.IO.File]::WriteAllText($vFile, $next, (New-Object System.Text.UTF8Encoding($false)))
Write-Host "VERSION: $raw -> $next" -ForegroundColor Green
