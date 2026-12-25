param(
    [string]$UnityProjectPath = ""
)

$ErrorActionPreference = "Stop"
Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host "  ISEKAI SURVIVORS (UNITY 6 URP) - AUTOMATED PC INSTALLER" -ForegroundColor Cyan
Write-Host "==========================================================" -ForegroundColor Cyan

$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$SourceGameDir = Join-Path $ScriptDir "GameProject\Assets\_Game"

if (-not (Test-Path $SourceGameDir)) {
    throw "Could not find source folder: $SourceGameDir"
}

# Prompt user for Unity 6 project folder if not supplied
if ([string]::IsNullOrWhiteSpace($UnityProjectPath)) {
    Write-Host ""
    Write-Host "Enter the full path to your new Unity 6 URP project folder" -ForegroundColor Yellow
    Write-Host "(Example: C:\Users\YourName\UnityProjects\IsekaiSurvivors)" -ForegroundColor DarkGray
    $UnityProjectPath = Read-Host "Unity Project Path"
}

$UnityProjectPath = $UnityProjectPath.Trim('"').Trim("'")
$TargetAssetsDir = Join-Path $UnityProjectPath "Assets"

if (-not (Test-Path $TargetAssetsDir)) {
    throw "Invalid Unity project folder (no 'Assets' subfolder found at: $UnityProjectPath)"
}

$DestGameDir = Join-Path $TargetAssetsDir "_Game"
Write-Host ""
Write-Host "[1/3] Copying Assets\_Game into $DestGameDir ..." -ForegroundColor Green
if (Test-Path $DestGameDir) {
    Remove-Item -Path $DestGameDir -Recurse -Force
}
Copy-Item -Path $SourceGameDir -Destination $DestGameDir -Recurse -Force

# Copy Concept Art & Blender Scripts alongside project root for convenience
$ArtSrc = Join-Path $ScriptDir "Art_Concepts"
if (Test-Path $ArtSrc) {
    Copy-Item -Path $ArtSrc -Destination (Join-Path $UnityProjectPath "Art_Concepts") -Recurse -Force
}
$BlenderSrc = Join-Path $ScriptDir "Scripts_Blender"
if (Test-Path $BlenderSrc) {
    Copy-Item -Path $BlenderSrc -Destination (Join-Path $UnityProjectPath "Scripts_Blender") -Recurse -Force
}

# Ensure New Input System package is listed in Packages/manifest.json
$ManifestPath = Join-Path $UnityProjectPath "Packages\manifest.json"
if (Test-Path $ManifestPath) {
    Write-Host "[2/3] Checking Packages\manifest.json for Input System..." -ForegroundColor Green
    $manifestText = Get-Content -Path $ManifestPath -Raw
    if ($manifestText -notmatch '"com\.unity\.inputsystem"') {
        $manifestText = $manifestText -replace '"dependencies"\s*:\s*\{', "`"dependencies`": {`n    `"com.unity.inputsystem`": `"1.11.2`","
        Set-Content -Path $ManifestPath -Value $manifestText -Encoding UTF8
        Write-Host "      Added com.unity.inputsystem to manifest.json." -ForegroundColor Cyan
    } else {
        Write-Host "      com.unity.inputsystem already installed." -ForegroundColor DarkGreen
    }
}

Write-Host "[3/3] Installation Complete!" -ForegroundColor Green
Write-Host ""
Write-Host "NEXT STEPS IN UNITY 6:" -ForegroundColor Yellow
Write-Host "  1. Switch back to Unity 6 and wait a few seconds for scripts to compile."
Write-Host "  2. If prompted to enable the New Input System backend, click YES (Unity will restart)."
Write-Host "  3. In the top menu bar, click:"
Write-Host "     IsekaiSurvivors -> 2. Build Complete Playable Scene (Hub + Arena)" -ForegroundColor Cyan
Write-Host "  4. Press PLAY! (Supports Keyboard P1/P2 Co-Op, Xbox/PS/8BitDo, Steam Deck)" -ForegroundColor Green
Write-Host ""
