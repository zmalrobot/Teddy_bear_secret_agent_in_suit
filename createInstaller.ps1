Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

param(
    # Optional explicit output path. Defaults to Build\Latest\Installer\TeddyBearSecretAgentInSuit_Setup_<version>.zip
    [Parameter(Mandatory = $false)][string]$OutputPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

param(
    # Optional explicit output path. Defaults to Build\\Latest\\Installer\\TeddyBearSecretAgentInSuit_Setup_<version>.zip
    [Parameter(Mandatory = $false)][string]$OutputPath
)
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)][string]$Label
    )

    if (-not (Test-Path -LiteralPath $Path -PathType Container)) {
        throw "$Label directory not found: $Path"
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
    $m = [regex]::Match($raw, '"[^"]+/([0-9]+\.[0-9]+\.[0-9]+\.[0-9]+)"\s*:')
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

$repoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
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

if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    $installerDir = Join-Path $latestRoot 'Installer'
    New-Item -ItemType Directory -Force -Path $installerDir | Out-Null
    $OutputPath = Join-Path $installerDir ("TeddyBearSecretAgentInSuit_Setup_{0}.zip" -f $version)
}

$stagingRoot = New-TempDirectory -Prefix 'TBSAS_Installer'
$payloadRoot = Join-Path $stagingRoot 'payload'
New-Item -ItemType Directory -Force -Path $payloadRoot | Out-Null

try {
    if ($hasGame) {
        Write-Host "Including Game from $latestGame" -ForegroundColor Cyan
        $dst = Join-Path $payloadRoot 'Game'
        New-Item -ItemType Directory -Force -Path $dst | Out-Null
        Copy-Item -LiteralPath (Join-Path $latestGame '*') -Destination $dst -Recurse -Force
    }

    if ($hasEditor) {
        Write-Host "Including Editor from $latestEditor" -ForegroundColor Cyan
        $dst = Join-Path $payloadRoot 'Editor'
        New-Item -ItemType Directory -Force -Path $dst | Out-Null
        Copy-Item -LiteralPath (Join-Path $latestEditor '*') -Destination $dst -Recurse -Force
    }

    $installScriptPath = Join-Path $stagingRoot 'install.ps1'

    $installScript = @'
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Read-Choice {
    param(
        [Parameter(Mandatory = $true)][string]$Prompt,
        [Parameter(Mandatory = $true)][string[]]$Valid,
        [Parameter(Mandatory = $false)][string]$Default
    )

    while ($true) {
        $suffix = if ([string]::IsNullOrWhiteSpace($Default)) { '' } else { " (Enter for $Default)" }
        $answer = Read-Host ($Prompt + $suffix)
        if ([string]::IsNullOrWhiteSpace($answer)) {
            if (-not [string]::IsNullOrWhiteSpace($Default)) {
                return $Default
            }
        }

        $answer = $answer.Trim()
        if ($Valid -contains $answer) {
            return $answer
        }

        Write-Host ("Invalid choice. Valid: {0}" -f ($Valid -join ', ')) -ForegroundColor Yellow
    }
}

function New-Shortcut {
    param(
        [Parameter(Mandatory = $true)][string]$ShortcutPath,
        [Parameter(Mandatory = $true)][string]$TargetPath,
        [Parameter(Mandatory = $false)][string]$WorkingDirectory
    )

    $shell = New-Object -ComObject WScript.Shell
    $sc = $shell.CreateShortcut($ShortcutPath)
    $sc.TargetPath = $TargetPath
    if (-not [string]::IsNullOrWhiteSpace($WorkingDirectory)) {
        $sc.WorkingDirectory = $WorkingDirectory
    }
    $sc.Save()
}

$packageRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$payloadRoot = Join-Path $packageRoot 'payload'

$payloadGame = Join-Path $payloadRoot 'Game'
$payloadEditor = Join-Path $payloadRoot 'Editor'

$hasGame = Test-Path -LiteralPath $payloadGame -PathType Container
$hasEditor = Test-Path -LiteralPath $payloadEditor -PathType Container

if (-not $hasGame -and -not $hasEditor) {
    throw "Installer payload is missing. Expected: $payloadGame and/or $payloadEditor"
}

Write-Host 'TeddyBearSecretAgentInSuit installer' -ForegroundColor Green
Write-Host ''

$installChoice = if ($hasGame -and $hasEditor) {
    Write-Host 'What do you want to install?' -ForegroundColor Cyan
    Write-Host '  1) Game + Editor'
    Write-Host '  2) Game only'
    Write-Host '  3) Editor only'
    Read-Choice -Prompt 'Select 1/2/3' -Valid @('1','2','3') -Default '1'
} elseif ($hasGame) {
    Write-Host 'Only Game payload found; installing Game.' -ForegroundColor Cyan
    '2'
} else {
    Write-Host 'Only Editor payload found; installing Editor.' -ForegroundColor Cyan
    '3'
}

$defaultInstallRoot = Join-Path $env:LOCALAPPDATA 'TeddyBearSecretAgentInSuit'
$installRoot = Read-Host "Install folder (Enter for $defaultInstallRoot)"
if ([string]::IsNullOrWhiteSpace($installRoot)) { $installRoot = $defaultInstallRoot }

New-Item -ItemType Directory -Force -Path $installRoot | Out-Null

$installGame = ($installChoice -eq '1' -or $installChoice -eq '2')
$installEditor = ($installChoice -eq '1' -or $installChoice -eq '3')

if ($installGame) {
    $dst = Join-Path $installRoot 'Game'
    Write-Host "Installing Game -> $dst" -ForegroundColor Cyan
    New-Item -ItemType Directory -Force -Path $dst | Out-Null
    Copy-Item -LiteralPath (Join-Path $payloadGame '*') -Destination $dst -Recurse -Force
}

if ($installEditor) {
    $dst = Join-Path $installRoot 'Editor'
    Write-Host "Installing Editor -> $dst" -ForegroundColor Cyan
    New-Item -ItemType Directory -Force -Path $dst | Out-Null
    Copy-Item -LiteralPath (Join-Path $payloadEditor '*') -Destination $dst -Recurse -Force
}

# Shortcuts (per-user Start Menu)
$startMenuDir = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\TeddyBearSecretAgentInSuit'
New-Item -ItemType Directory -Force -Path $startMenuDir | Out-Null

if ($installGame) {
    $gameExe = Join-Path (Join-Path $installRoot 'Game') 'TeddyBearSecretAgentInSuit.Launcher.exe'
    if (Test-Path -LiteralPath $gameExe -PathType Leaf) {
        $lnk = Join-Path $startMenuDir 'TeddyBearSecretAgentInSuit (Game).lnk'
        New-Shortcut -ShortcutPath $lnk -TargetPath $gameExe -WorkingDirectory (Split-Path -Parent $gameExe)
    } else {
        Write-Host "Game launcher not found at expected path: $gameExe" -ForegroundColor Yellow
    }
}

if ($installEditor) {
    $editorExe = Join-Path (Join-Path $installRoot 'Editor') 'TeddyBearSecretAgentInSuit.LevelEditor.exe'
    if (Test-Path -LiteralPath $editorExe -PathType Leaf) {
        $lnk = Join-Path $startMenuDir 'TeddyBearSecretAgentInSuit (Level Editor).lnk'
        New-Shortcut -ShortcutPath $lnk -TargetPath $editorExe -WorkingDirectory (Split-Path -Parent $editorExe)
    } else {
        Write-Host "Level editor not found at expected path: $editorExe" -ForegroundColor Yellow
    }
}

Write-Host ''
Write-Host 'Install complete.' -ForegroundColor Green
Write-Host "Installed to: $installRoot"
Write-Host "Start Menu:  $startMenuDir"
'@

    Write-FileUtf8NoBom -Path $installScriptPath -Content $installScript

    if (Test-Path -LiteralPath $OutputPath) {
        Remove-Item -LiteralPath $OutputPath -Force
    }

    Write-Host "Creating installer ZIP -> $OutputPath" -ForegroundColor Cyan
    Compress-Archive -Path (Join-Path $stagingRoot '*') -DestinationPath $OutputPath -Force

    Write-Host "Done. Created: $OutputPath" -ForegroundColor Green
    Write-Host "To install: unzip and run instal