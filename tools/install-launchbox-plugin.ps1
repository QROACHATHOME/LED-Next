<#
.SYNOPSIS
  Builds the LED-Next LaunchBox/BigBox plugin (for .NET 8, so it loads in LaunchBox 13 and 14) and installs it.

.DESCRIPTION
  Writes ONLY to <LaunchBox>\Plugins\LED-Next\ (the plugin DLLs and LedNext.LaunchBox.json). Nothing
  else in the LaunchBox install is touched. -Uninstall removes that one folder.
  LaunchBox and BigBox must be closed (they lock plugin DLLs while running).

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File tools\install-launchbox-plugin.ps1
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File tools\install-launchbox-plugin.ps1 -LaunchBox E:\LaunchBox -LedNextExe C:\LED-Next\LED-Next.exe
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File tools\install-launchbox-plugin.ps1 -Uninstall
#>
param(
    # Default: found by tools\Find-LaunchBox.ps1 (its shortcuts, or X:\LaunchBox / X:\<folder>\LaunchBox on any drive).
    [string]$LaunchBox = "",
    # The LED-Next the plugin starts (minimized) when LaunchBox/BigBox start. Default: this repo's build.
    [string]$LedNextExe = "",
    [switch]$NoAutoStart,
    # A folder with an already built plugin (a release's "LaunchBox plugin" folder): copied, not built.
    [string]$Prebuilt = "",
    [switch]$Uninstall
)
$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot
. (Join-Path $PSScriptRoot "Find-LaunchBox.ps1")
if (-not $LaunchBox) { $LaunchBox = Find-LaunchBox; if (-not $LaunchBox) { throw "LaunchBox wasn't found. Pass -LaunchBox <folder>." } }
$target = Join-Path $LaunchBox "Plugins\LED-Next"

if (-not (Test-LaunchBoxFolder $LaunchBox)) {
    throw "No LaunchBox at $LaunchBox (Core\Unbroken.LaunchBox.Plugins.dll not found). Pass -LaunchBox <folder>."
}
$running = Get-Process -Name LaunchBox, BigBox -ErrorAction SilentlyContinue
if ($running) { throw "Close LaunchBox and BigBox first (running: $(($running.Name | Sort-Object -Unique) -join ', '))." }

if ($Uninstall) {
    if (Test-Path $target) { Remove-Item -Recurse -Force $target; "Removed $target" } else { "Not installed ($target does not exist)." }
    return
}

if (-not $LedNextExe) { $LedNextExe = Join-Path $repo "src\LedNext.App\bin\Debug\net8.0-windows\LED-Next.exe" }
if (-not (Test-Path $LedNextExe)) { Write-Warning "LED-Next.exe not found at $LedNextExe (build the app first, or pass -LedNextExe). Installing anyway." }

if ($Prebuilt) {
    $out = $Prebuilt
} else {
    "Building the plugin ..."
    $project = Join-Path $repo "src\LedNext.LaunchBox\LedNext.LaunchBox.csproj"
    & dotnet build $project -c Release -nologo -v q
    if ($LASTEXITCODE -ne 0) { throw "Build failed." }
    $out = Join-Path $repo "src\LedNext.LaunchBox\bin\Release\net8.0-windows"
}
# Plugins up to 0.2.0 were built for .NET 10 (buildinfo "api=true"): they load only in LaunchBox 14 and later.
$info = Get-Content (Join-Path $out "LedNext.LaunchBox.buildinfo") -ErrorAction SilentlyContinue
if ($info -eq "api=true") { Write-Warning "This plugin was built for .NET 10: LaunchBox 13 can't load it (LED-Next 0.2.1 and later build it for .NET 8)." }
if (Test-Path (Join-Path $out "Unbroken.LaunchBox.Plugins.dll")) { throw "Unbroken.LaunchBox.Plugins.dll is in $out; it must come from LaunchBox. Not installing." }

New-Item -ItemType Directory -Force $target | Out-Null
foreach ($f in "LedNext.LaunchBox.dll", "LedNext.LaunchBox.pdb", "LedNext.FrontEnd.dll", "LedNext.FrontEnd.pdb") {
    $src = Join-Path $out $f
    if (Test-Path $src) { Copy-Item $src $target -Force }
    elseif ($f -like "*.dll") { throw "$f is missing in $out." }
}
$settings = [ordered]@{
    ledNextExe     = (Resolve-Path -LiteralPath $LedNextExe -ErrorAction SilentlyContinue).Path
    startLedNext   = -not $NoAutoStart
    watchSelection = $true
    watchIntervalMs = 150
}
if (-not $settings.ledNextExe) { $settings.ledNextExe = $LedNextExe }
$json = $settings | ConvertTo-Json
[IO.File]::WriteAllText((Join-Path $target "LedNext.LaunchBox.json"), $json, (New-Object Text.UTF8Encoding $false))

"Installed to $target"
Get-ChildItem $target | ForEach-Object { "  $($_.Name)" }
"Settings: $json"
"Start LaunchBox or BigBox; the plugin logs to $target\LedNext.LaunchBox.log"
