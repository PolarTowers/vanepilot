# Builds "VanePilot.exe" with the C# compiler that ships inside Windows (.NET Framework 4.x).
#   powershell -ExecutionPolicy Bypass -File build.ps1          build the app
#   powershell -ExecutionPolicy Bypass -File build.ps1 -Test    build and run the logic tests only
#   powershell -ExecutionPolicy Bypass -File build.ps1 -Zip     build the app and pack it for download, in build\
param([switch]$Test, [switch]$Zip)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fx 'csc.exe'
if (-not (Test-Path $csc)) { throw "C# compiler not found at $csc" }

$lines = @('/nologo', '/langversion:5', '/codepage:65001', '/platform:x64', '/optimize', '/warn:3')
foreach ($n in 'System', 'System.Core', 'System.Drawing', 'System.Windows.Forms', 'System.Web.Extensions', 'System.Management') { $lines += "/r:`"$fx\$n.dll`"" }
foreach ($n in 'LibreHardwareMonitorLib', 'HidSharp', 'RAMSPDToolkit-NDD') { $lines += "/r:`"$root\lib\$n.dll`"" }

$work = Join-Path $root 'build'
New-Item -ItemType Directory -Force $work | Out-Null
$rsp = Join-Path $work 'args.rsp'

if ($Test) {
    Copy-Item "$root\lib\*.dll" $work -Force
    $exe = Join-Path $work 'tests.exe'
    $lines += '/target:exe', '/main:T', "/out:`"$exe`""
} else {
    if (Get-Process -Name 'VanePilot' -ErrorAction SilentlyContinue) { throw 'VanePilot is running. Exit it from the tray icon, then build again.' }
    $exe = Join-Path $root 'VanePilot.exe'
    $lines += '/target:winexe', "/out:`"$exe`"", "/win32icon:`"$root\source\app.ico`"", "/win32manifest:`"$root\source\app.manifest`""
}
$lines += "/resource:`"$root\source\tray.ico`",VanePilot.tray.ico"
# csc rejects /target, /out and /main after the first source file, so sources go last.
$lines += "`"$root\source\*.cs`""
if ($Test) { $lines += "`"$root\tests\Tests.cs`"" }
Set-Content -Path $rsp -Value $lines -Encoding UTF8
& $csc /noconfig "@$rsp"
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
if ($Test) { & $exe; exit $LASTEXITCODE }
Copy-Item "$root\source\app.config" "$root\VanePilot.exe.config" -Force
Write-Host "Built $exe"

if ($Zip) {
    # Only named files go in, so settings and reports from this PC can't end up in a download.
    $version = [Reflection.AssemblyName]::GetAssemblyName($exe).Version.ToString(3)
    $stage = Join-Path $work 'VanePilot'
    if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
    New-Item -ItemType Directory -Force "$stage\docs\images", "$stage\lib\licenses", "$stage\assets\branding" | Out-Null
    Copy-Item $exe, "$exe.config", "$root\README.txt", "$root\README.md", "$root\PRESETS.md", "$root\LICENSE" $stage
    Copy-Item "$root\docs\*.md" "$stage\docs"
    Copy-Item "$root\docs\images\*.png" "$stage\docs\images"
    Copy-Item "$root\lib\*.dll", "$root\lib\README.md" "$stage\lib"
    Copy-Item "$root\lib\licenses\*.txt" "$stage\lib\licenses"
    Copy-Item "$root\assets\branding\banner.png" "$stage\assets\branding"
    $pack = Join-Path $work "VanePilot-$version.zip"
    Compress-Archive -Path $stage -DestinationPath $pack -Force
    Write-Host "Packed $pack"
    Write-Host "SHA-256 $((Get-FileHash $pack -Algorithm SHA256).Hash.ToLower())"
}
