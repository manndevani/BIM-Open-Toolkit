# Removes BIM-Open-Toolkit for the current user.
$ErrorActionPreference = 'Stop'
if (Get-Process Revit, Roamer -ErrorAction SilentlyContinue) {
    Write-Host 'Close Revit and Navisworks, then run this again.' -ForegroundColor Yellow; exit 1
}
$paths = 2024..2027 | ForEach-Object {
    "$env:APPDATA\Autodesk\Revit\Addins\$_\BimOpenToolkit"
    "$env:APPDATA\Autodesk\Revit\Addins\$_\BimOpenToolkit.addin"
}
$paths += "$env:APPDATA\Autodesk\ApplicationPlugins\BimOpenToolkit.bundle"
$paths | Where-Object { Test-Path $_ } | ForEach-Object { Remove-Item $_ -Recurse -Force; Write-Host "Removed $_" }
