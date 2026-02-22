param(
    # Optional explicit output directory. Defaults to Build\Latest\Installer
    [Parameter(Mandatory = $false)][string]$OutputDir
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Assert-DirectoryExists {
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)][string]$Label
    )

    if (-not (Test-Path -LiteralPath $Path -PathType Container)) {
        throw "$Label directory not found: $Path"
    }
}

function Assert-FileExists {
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)][string]$Label
    )

    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        throw "$Label file not found: $Path"
    }
}

function Get-VersionFromDepsJson {
    param([Parameter(Mandatory = $true)][string]$DepsJsonPath)

    if (-not (Test-Path -LiteralPath $DepsJsonPath -PathType Leaf)) {
        return $null
    }

    # Avoid loading a potentially large JSON object; just regex the first "name/version" entry.
    $raw = Get-Content -LiteralPath $DepsJsonPath -Raw

    # Example: "TeddyBearSecretAgentInSuit.Launcher/0.0.1.7": {
    $m = [regex]::Match($raw, '"[^\"]+/([0-9]+\.[0-9]+\.[0-9]+\.[0-9]+)"\s*:')
    if ($m.Success) {
        return $m.Groups[1].Value
    }

    return $null
}

function New-TempDirectory {
    param([Parameter(Mandatory = $true)][string]$Prefix)

    $dir = Join-Path $env:TEMP ($Prefix + '_' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    return $dir
}

function Write-FileUtf8NoBom {
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)][string]$Content
    )

    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($Path, $Content, $utf8NoBom)
}

function Remove-FileIfExistsWithRetries {
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $false)][int]$Retries = 8,
        [Parameter(Mandatory = $false)][int]$DelayMs = 300
    )

    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        return
    }

    for ($i = 1; $i -le $Retries; $i++) {
        try {
            Remove-Item -LiteralPath $Path -Force
            return
        } catch {
            if ($i -eq $Retries) {
                throw "Failed to delete existing installer: $Path`nClose anything using it (e.g. File Explorer preview pane, an unzip tool, or antivirus scan) and try again. Original error: $($_.Exception.Message)"
            }
            Start-Sleep -Milliseconds $DelayMs
        }
    }
}

function Remove-OldInstallers {
    param(
        [Parameter(Mandatory = $true)][string]$Directory,
        [Parameter(Mandatory = $true)][string]$FileFilter
    )

    if (-not (Test-Path -LiteralPath $Directory -PathType Container)) {
        return
    }

    $files = @(Get-ChildItem -LiteralPath $Directory -Filter $FileFilter -File -ErrorAction SilentlyContinue)
    foreach ($f in $files) {
        Remove-FileIfExistsWithRetries -Path $f.FullName
    }
}

function Escape-IssString {
    param([Parameter(Mandatory = $true)][string]$Text)

    # Inno Setup strings escape double quotes by doubling them.
    return $Text -replace '"', '""'
}

$repoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path

$innoRoot = Join-Path $repoRoot 'Tools\InnoSetup'
$iscc = Join-Path $innoRoot 'ISCC.exe'

Assert-DirectoryExists -Path $innoRoot -Label 'Tools\\InnoSetup'
Assert-FileExists -Path $iscc -Label 'Inno Setup compiler (ISCC.exe)'

$latestRoot = Join-Path $repoRoot 'Build\Latest'
$latestGame = Join-Path $latestRoot 'Game'
$latestEditor = Join-Path $latestRoot 'Editor'

Assert-DirectoryExists -Path $latestRoot -Label 'Build\\Latest'

$hasGame = Test-Path -LiteralPath $latestGame -PathType Container
$hasEditor = Test-Path -LiteralPath $latestEditor -PathType Container

if (-not $hasGame -and -not $hasEditor) {
    throw "No build outputs found. Expected Build\\Latest\\Game and/or Build\\Latest\\Editor. Run build.ps1 first."
}

$gameDeps = Join-Path $latestGame 'TeddyBearSecretAgentInSuit.Launcher.deps.json'
$editorDeps = Join-Path $latestEditor 'TeddyBearSecretAgentInSuit.LevelEditor.deps.json'

$version = Get-VersionFromDepsJson -DepsJsonPath $gameDeps
if ([string]::IsNullOrWhiteSpace($version)) {
    $version = Get-VersionFromDepsJson -DepsJsonPath $editorDeps
}
if ([string]::IsNullOrWhiteSpace($version)) {
    $version = 'Latest'
}

$defaultOutputDir = Join-Path $latestRoot 'Installer'
if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = $defaultOutputDir
}

# Requirement: installer must be created in Build\Latest\Installer.
$fullDefaultOut = [System.IO.Path]::GetFullPath($defaultOutputDir)
$fullOut = if ([System.IO.Path]::IsPathRooted($OutputDir)) {
    [System.IO.Path]::GetFullPath($OutputDir)
} else {
    [System.IO.Path]::GetFullPath((Join-Path $repoRoot $OutputDir))
}
if ($fullOut -ne $fullDefaultOut) {
    throw "OutputDir must be '$defaultOutputDir' (Build\\Latest\\Installer). Got: $OutputDir"
}

New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null

# This script must create an installer only for the latest build; delete older ones.
Remove-OldInstallers -Directory $OutputDir -FileFilter 'TeddyBearSecretAgentInSuit_Setup_*.exe'
Remove-OldInstallers -Directory $OutputDir -FileFilter 'TeddyBearSecretAgentInSuit_Setup_*.zip'

$wizardImage = Join-Path $repoRoot 'Game\Content\Icon\GameIcon.png'
Assert-FileExists -Path $wizardImage -Label 'Wizard image (GameIcon.png)'

$setupIcon = Join-Path $innoRoot 'SetupClassicIcon.ico'
if (-not (Test-Path -LiteralPath $setupIcon -PathType Leaf)) {
    $setupIcon = $null
}

# Inno Setup script (generated)
$appName = 'Teddy Bear Secret Agent In Suit'
# AppId must use doubled braces in Inno Setup (otherwise it is parsed as a constant).
$appId = '{{F66D8E0D-6CC3-4E0B-9B7C-4B7A3B9C6A8B}}'
$baseFilename = "TeddyBearSecretAgentInSuit_Setup_$version"

$issDir = New-TempDirectory -Prefix 'TBSAS_Inno'
$issPath = Join-Path $issDir 'installer.iss'

$wizardImageEsc = Escape-IssString -Text $wizardImage
$setupIconEsc = if ($null -ne $setupIcon) { Escape-IssString -Text $setupIcon } else { $null }

$gameSourceEsc = if ($hasGame) { Escape-IssString -Text (Join-Path $latestGame '*') } else { $null }
$editorSourceEsc = if ($hasEditor) { Escape-IssString -Text (Join-Path $latestEditor '*') } else { $null }

$lines = New-Object System.Collections.Generic.List[string]

$lines.Add('; Auto-generated by createInstaller.ps1')
$lines.Add('')
$lines.Add('[Setup]')
$lines.Add("AppId=$appId")
$lines.Add('AppName=' + $appName)
$lines.Add('AppVersion=' + $version)
$lines.Add('AppVerName=' + $appName + ' ' + $version)
$lines.Add('DefaultDirName=C:\\Program Files\\TBSAIS')
$lines.Add('DefaultGroupName=' + $appName)
$lines.Add('PrivilegesRequired=admin')
$lines.Add('WizardStyle=modern')
$lines.Add('WizardImageFile="' + $wizardImageEsc + '"')
$lines.Add('WizardSmallImageFile="' + $wizardImageEsc + '"')
if ($null -ne $setupIconEsc) {
    $lines.Add('SetupIconFile="' + $setupIconEsc + '"')
}
$lines.Add('Compression=lzma2')
$lines.Add('SolidCompression=yes')
$lines.Add('DisableDirPage=no')
$lines.Add('DisableProgramGroupPage=no')
$lines.Add('')

$lines.Add('[Languages]')
$lines.Add('Name: "english"; MessagesFile: "compiler:Default.isl"')
$lines.Add('')

if ($hasGame -and $hasEditor) {
    $lines.Add('[Types]')
    $lines.Add('Name: "full"; Description: "Game + Editor"')
    $lines.Add('Name: "game"; Description: "Game only"')
    $lines.Add('Name: "editor"; Description: "Editor only"')
    $lines.Add('')

    $lines.Add('[Components]')
    $lines.Add('Name: "game"; Description: "Game"; Types: full game; Flags: checkablealone')
    $lines.Add('Name: "editor"; Description: "Level Editor"; Types: full editor; Flags: checkablealone')
    $lines.Add('')
} elseif ($hasGame) {
    $lines.Add('[Components]')
    $lines.Add('Name: "game"; Description: "Game"; Flags: fixed')
    $lines.Add('')
} else {
    $lines.Add('[Components]')
    $lines.Add('Name: "editor"; Description: "Level Editor"; Flags: fixed')
    $lines.Add('')
}

$lines.Add('[Tasks]')
$lines.Add('Name: "desktopicon"; Description: "Create a desktop icon"; GroupDescription: "Additional icons:"; Flags: unchecked')
$lines.Add('')

$lines.Add('[Files]')
if ($hasGame) {
    $lines.Add('Source: "' + $gameSourceEsc + '"; DestDir: "{app}\\Game"; Flags: ignoreversion recursesubdirs createallsubdirs; Components: game')
}
if ($hasEditor) {
    $lines.Add('Source: "' + $editorSourceEsc + '"; DestDir: "{app}\\Editor"; Flags: ignoreversion recursesubdirs createallsubdirs; Components: editor')
}
$lines.Add('')

$lines.Add('[Icons]')
if ($hasGame) {
    $lines.Add('Name: "{group}\\' + $appName + '"; Filename: "{app}\\Game\\TeddyBearSecretAgentInSuit.Launcher.exe"; WorkingDir: "{app}\\Game"; Components: game')
    $lines.Add('Name: "{userdesktop}\\' + $appName + '"; Filename: "{app}\\Game\\TeddyBearSecretAgentInSuit.Launcher.exe"; WorkingDir: "{app}\\Game"; Tasks: desktopicon; Components: game')
}
if ($hasEditor) {
    $lines.Add('Name: "{group}\\' + $appName + ' Level Editor"; Filename: "{app}\\Editor\\TeddyBearSecretAgentInSuit.LevelEditor.exe"; WorkingDir: "{app}\\Editor"; Components: editor')
    $lines.Add('Name: "{userdesktop}\\' + $appName + ' Level Editor"; Filename: "{app}\\Editor\\TeddyBearSecretAgentInSuit.LevelEditor.exe"; WorkingDir: "{app}\\Editor"; Tasks: desktopicon; Components: editor')
}
$lines.Add('')

$lines.Add('[Run]')
if ($hasGame) {
    $lines.Add('Filename: "{app}\\Game\\TeddyBearSecretAgentInSuit.Launcher.exe"; Description: "Launch game"; Flags: nowait postinstall skipifsilent; Components: game')
}
$lines.Add('')

Write-FileUtf8NoBom -Path $issPath -Content ($lines -join "`r`n")

try {
    Write-Host "Compiling installer with Inno Setup..." -ForegroundColor Cyan

    # Inno Setup output is controlled by command-line /O and /F so we always land in Build\Latest\Installer.
    $outputDirFull = (Resolve-Path -LiteralPath $OutputDir).Path

    # Ensure the exact output file doesn't already exist (covers reruns with same version).
    $outExe = Join-Path $outputDirFull ($baseFilename + '.exe')
    Remove-FileIfExistsWithRetries -Path $outExe

    & $iscc "/O$outputDirFull" "/F$baseFilename" $issPath
    if ($LASTEXITCODE -ne 0) {
        throw "ISCC.exe failed with exit code $LASTEXITCODE"
    }

    if (-not (Test-Path -LiteralPath $outExe -PathType Leaf)) {
        throw "Installer compile finished but output not found: $outExe"
    }

    Write-Host "Done. Created: $outExe" -ForegroundColor Green
} finally {
    if (Test-Path -LiteralPath $issDir) {
        Remove-Item -LiteralPath $issDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}
