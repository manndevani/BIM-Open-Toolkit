# Tests, builds every supported version in parallel, and creates dist\ plus a release zip.
param([int]$Parallel = 4)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$dist = Join-Path $root 'dist'

$jobs = @(@{ Name = 'Core tests'; Args = @('test', "$root\tests\Core.Tests", '-c', 'Release', '--nologo', '-v', 'q') })
foreach ($y in 2024..2027) {
    $jobs += @{ Name = "Revit $y"; Args = @('build', "$root\src\Revit", '-c', 'Release', "-p:RevitVersion=$y", '--nologo', '-v', 'q') }
    $jobs += @{ Name = "Navisworks $y"; Args = @('build', "$root\src\Navisworks", '-c', 'Release', "-p:NavisVersion=$y", '--nologo', '-v', 'q') }
}
$run = { param($name, $arguments) $o = & dotnet @arguments 2>&1 | Out-String; [pscustomobject]@{ Name = $name; Code = $LASTEXITCODE; Output = $o } }
$pool = [runspacefactory]::CreateRunspacePool(1, $Parallel); $pool.Open()
$running = foreach ($j in $jobs) {
    $ps = [powershell]::Create(); $ps.RunspacePool = $pool
    [void]$ps.AddScript($run).AddArgument($j.Name).AddArgument($j.Args)
    @{ Shell = $ps; Handle = $ps.BeginInvoke() }
}
$failed = $false
foreach ($r in $running) {
    $result = $r.Shell.EndInvoke($r.Handle)[0]
    if ($result.Code -eq 0) { Write-Host "ok      $($result.Name)" }
    else { $failed = $true; Write-Host "FAILED  $($result.Name)`n$($result.Output)" -ForegroundColor Red }
}
$pool.Close()
if ($failed) { exit 1 }

if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }
$bundle = "$dist\BIM-Open-Toolkit\Navisworks\BimOpenToolkit.bundle"
New-Item -ItemType Directory -Force $bundle | Out-Null
foreach ($y in 2024..2027) {
    $r = "$dist\BIM-Open-Toolkit\Revit\$y"
    New-Item -ItemType Directory -Force "$r\BimOpenToolkit", "$bundle\Contents\$y" | Out-Null
    Copy-Item "$root\packaging\BimOpenToolkit.addin" $r
    Copy-Item "$root\artifacts\Revit\$y\BimOpenToolkit.Revit.dll" "$r\BimOpenToolkit"
    Copy-Item "$root\artifacts\Navisworks\$y\BimOpenToolkit.Navisworks.dll" "$bundle\Contents\$y"
}
Copy-Item "$root\packaging\PackageContents.xml" $bundle
Copy-Item "$root\packaging\*.ps1", "$root\packaging\*.cmd", "$root\LICENSE", "$root\README.md" "$dist\BIM-Open-Toolkit"
Compress-Archive "$dist\BIM-Open-Toolkit" "$dist\BIM-Open-Toolkit.zip"
Write-Host "Created $dist\BIM-Open-Toolkit.zip" -ForegroundColor Green

# Package for the Autodesk store. Only versions tested in Revit may be listed there.
$store = "$dist\Autodesk-Store\BimOpenToolkit.Revit.bundle"
New-Item -ItemType Directory -Force "$store\Contents" | Out-Null
Copy-Item "$dist\BIM-Open-Toolkit\Revit\2027" "$store\Contents" -Recurse
Copy-Item "$root\packaging\PackageContents.Revit.xml" "$store\PackageContents.xml"
Copy-Item "$root\LICENSE" "$store\Contents"
Compress-Archive $store "$dist\Autodesk-Store\BimOpenToolkit.Revit.bundle.zip"
Write-Host "Created $dist\Autodesk-Store\BimOpenToolkit.Revit.bundle.zip" -ForegroundColor Green
