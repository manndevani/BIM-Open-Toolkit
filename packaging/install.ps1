# Installs BIM-Open-Toolkit for the current user. No administrator rights needed.
$ErrorActionPreference = 'Stop'
if (Get-Process Revit, Roamer -ErrorAction SilentlyContinue) {
    Write-Host 'Close Revit and Navisworks, then run this again.' -ForegroundColor Yellow; exit 1
}
Get-ChildItem $PSScriptRoot -Recurse -File | Unblock-File
$installed = @()

foreach ($source in Get-ChildItem (Join-Path $PSScriptRoot 'Revit') -Directory) {
    $year = $source.Name
    if (-not (Test-Path "$env:ProgramFiles\Autodesk\Revit $year\Revit.exe")) { continue }
    $target = "$env:APPDATA\Autodesk\Revit\Addins\$year"
    New-Item -ItemType Directory -Force $target | Out-Null
    if (Test-Path "$target\BimOpenToolkit") { Remove-Item "$target\BimOpenToolkit" -Recurse -Force }
    Copy-Item "$($source.FullName)\*" $target -Recurse -Force
    $installed += "Revit $year"
}

$navis = 2024..2027 | Where-Object { Test-Path "$env:ProgramFiles\Autodesk\Navisworks Manage $_\Roamer.exe" }
if ($navis) {
    $target = "$env:APPDATA\Autodesk\ApplicationPlugins"
    New-Item -ItemType Directory -Force $target | Out-Null
    if (Test-Path "$target\BimOpenToolkit.bundle") { Remove-Item "$target\BimOpenToolkit.bundle" -Recurse -Force }
    Copy-Item (Join-Path $PSScriptRoot 'Navisworks\BimOpenToolkit.bundle') $target -Recurse -Force
    $installed += $navis | ForEach-Object { "Navisworks Manage $_" }
}

if ($installed) { Write-Host "Installed for: $($installed -join ', ')" -ForegroundColor Green }
else { Write-Host 'No supported version was found (Revit or Navisworks Manage 2024-2027).' -ForegroundColor Yellow; exit 1 }
