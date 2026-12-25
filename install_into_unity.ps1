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

function Resolve-UnityProjectRoot([string]$RawPath) {
    if ([string]::IsNullOrWhiteSpace($RawPath)) { return "" }
    $clean = $RawPath.Trim().Trim('"').Trim("'").TrimEnd('\', '/')
    if (-not (Test-Path $clean)) { return "" }

    # Case 1: User selected the Unity project root directly (contains Assets/)
    if (Test-Path (Join-Path $clean "Assets")) {
        return $clean
    }

    # Case 2: User selected the Assets folder itself -> step up to parent
    if ((Split-Path -Leaf $clean) -ieq "Assets") {
        $parent = Split-Path -Parent $clean
        if (Test-Path (Join-Path $parent "Assets")) {
            return $parent
        }
    }

    # Case 3: User selected a parent folder containing a Unity project subfolder
    $childMatch = Get-ChildItem -Path $clean -Directory -ErrorAction SilentlyContinue |
        Where-Object { Test-Path (Join-Path $_.FullName "Assets") } |
        Select-Object -First 1
    if ($null -ne $childMatch) {
        return $childMatch.FullName
    }

    return ""
}

# Prompt with a native Windows Folder Picker dialog if no path was passed
if ([string]::IsNullOrWhiteSpace($UnityProjectPath)) {
    try {
        Add-Type -AssemblyName System.Windows.Forms
        $dialog = New-Object System.Windows.Forms.FolderBrowserDialog
        $dialog.Description = "Select your Unity 6 Project folder (the folder that contains Assets and Packages)"
        $dialog.ShowNewFolderButton = $false
        if ($dialog.ShowDialog() -eq [System.Windows.Forms.DialogResult]::OK) {
            $UnityProjectPath = $dialog.SelectedPath
        }
    } catch {
        # Headless/fallback console prompt
    }
}

if ([string]::IsNullOrWhiteSpace($UnityProjectPath)) {
    Write-Host ""
    Write-Host "Paste or drag-and-drop your Unity 6 project folder here and press Enter:" -ForegroundColor Yellow
    $UnityProjectPath = Read-Host "Unity Project Path"
}

$ResolvedRoot = Resolve-UnityProjectRoot $UnityProjectPath

if ([string]::IsNullOrWhiteSpace($ResolvedRoot)) {
    Write-Host ""
    Write-Host "Could not find an 'Assets' folder inside: $UnityProjectPath" -ForegroundColor Red
    Write-Host "Tip: In Unity Hub, click the 3 dots (...) next to your project -> 'Show in Explorer', then select that exact folder." -ForegroundColor Yellow
    exit 1
}

$TargetAssetsDir = Join-Path $ResolvedRoot "Assets"
$DestGameDir = Join-Path $TargetAssetsDir "_Game"

Write-Host ""
Write-Host "Target Unity Project: $ResolvedRoot" -ForegroundColor Cyan
Write-Host "[1/3] Copying Assets\_Game into $DestGameDir ..." -ForegroundColor Green
if (Test-Path $DestGameDir) {
    Remove-Item -Path $DestGameDir -Recurse -Force
}
Copy-Item -Path $SourceGameDir -Destination $DestGameDir -Recurse -Force

# Copy Concept Art & Blender Scripts alongside project root for convenience
$ArtSrc = Join-Path $ScriptDir "Art_Concepts"
if (Test-Path $ArtSrc) {
    Copy-Item -Path $ArtSrc -Destination (Join-Path $ResolvedRoot "Art_Concepts") -Recurse -Force
}
$BlenderSrc = Join-Path $ScriptDir "Scripts_Blender"
if (Test-Path $BlenderSrc) {
    Copy-Item -Path $BlenderSrc -Destination (Join-Path $ResolvedRoot "Scripts_Blender") -Recurse -Force
}

# Ensure New Input System package is listed in Packages/manifest.json
$ManifestPath = Join-Path $ResolvedRoot "Packages\manifest.json"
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
Write-Host "  3. Unity will auto-create and open Assets\_Game\Scenes\MainGame.unity"
Write-Host "     (or click: IsekaiSurvivors -> 0. OPEN MAIN ENTRY SCENE (Press Play))" -ForegroundColor Cyan
Write-Host "  4. Press PLAY!" -ForegroundColor Green
Write-Host ""
