Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Parse-Version {
    param(
        [Parameter(Mandatory = $true)][string]$Text,
        [Parameter(Mandatory = $true)][string]$Label
    )

    try {
        return [Version]::Parse($Text.Trim())
    } catch {
        throw "Invalid $Label version '$Text'. Expected something like 1.2.3 (or 1.2.3.4)."
    }
}

function Read-VersionWithDefault {
    param(
        [Parameter(Mandatory = $true)][string]$Label,
        [Parameter(Mandatory = $true)][Version]$DefaultVersion
    )

    while ($true) {
        $text = Read-Host ("New {0} version [{1}]" -f $Label, $DefaultVersion.ToString())
        if ([string]::IsNullOrWhiteSpace($text)) {
            return $DefaultVersion
        }

        try {
            return Parse-Version -Text $text -Label $Label
        } catch {
            Write-Host $_ -ForegroundColor Yellow
        }
    }
}

function Get-ProjectVersion {
    param([Parameter(Mandatory = $true)][string]$CsprojPath)

    if (-not (Test-Path -LiteralPath $CsprojPath)) {
        throw "Project file not found: $CsprojPath"
    }

    [xml]$xml = Get-Content -LiteralPath $CsprojPath -Raw

    $versionNode = $xml.SelectSingleNode('/Project/PropertyGroup/Version')
    if ($null -ne $versionNode -and -not [string]::IsNullOrWhiteSpace($versionNode.InnerText)) {
        return Parse-Version -Text $versionNode.InnerText -Label ("current version in " + $CsprojPath)
    }

    foreach ($fallback in @('AssemblyVersion', 'FileVersion', 'InformationalVersion')) {
        $fallbackNode = $xml.SelectSingleNode("/Project/PropertyGroup/$fallback")
        if ($null -ne $fallbackNode -and -not [string]::IsNullOrWhiteSpace($fallbackNode.InnerText)) {
            $text = $fallbackNode.InnerText.Trim()
            $numeric = ($text -split '[^0-9\.]')[0]
            if (-not [string]::IsNullOrWhiteSpace($numeric)) {
                return Parse-Version -Text $numeric -Label ("current version in " + $CsprojPath)
            }
        }
    }

    return [Version]::new(0, 0, 0, 0)
}

function Set-ProjectVersion {
    param(
        [Parameter(Mandatory = $true)][string]$CsprojPath,
        [Parameter(Mandatory = $true)][Version]$Version
    )

    [xml]$xml = Get-Content -LiteralPath $CsprojPath -Raw

    $pg = $xml.SelectSingleNode('/Project/PropertyGroup[not(@Condition)]')
    if ($null -eq $pg) {
        $pg = $xml.CreateElement('PropertyGroup')
        [void]$xml.Project.AppendChild($pg)
    }

    $versionNode = $pg.SelectSingleNode('Version')
    if ($null -eq $versionNode) {
        $versionNode = $xml.CreateElement('Version')
        [void]$pg.AppendChild($versionNode)
    }
    $versionNode.InnerText = $Version.ToString()

    foreach ($name in @('AssemblyVersion', 'FileVersion')) {
        $node = $pg.SelectSingleNode($name)
        if ($null -ne $node) {
            $node.InnerText = $Version.ToString()
        }
    }

    $xml.Save($CsprojPath)
}

function Publish-Project {
    param(
        [Parameter(Mandatory = $true)][string]$CsprojPath,
        [Parameter(Mandatory = $true)][string]$OutputDir,
        [Parameter(Mandatory = $true)][Version]$Version
    )

    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
        throw "dotnet SDK not found in PATH. Install .NET SDK 8+ and try again."
    }

    New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null

    Write-Host "Publishing $CsprojPath -> $OutputDir (Version $Version)" -ForegroundColor Cyan

    & dotnet publish $CsprojPath -c Release -o $OutputDir /p:Version=$($Version.ToString())
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed for $CsprojPath"
    }
}

function Prune-Builds {
    param(
        [Parameter(Mandatory = $true)][string]$BaseDir,
        [Parameter(Mandatory = $true)][int]$MaxBuilds
    )

    if (-not (Test-Path -LiteralPath $BaseDir)) {
        return
    }

    $dirs = Get-ChildItem -LiteralPath $BaseDir -Directory -ErrorAction SilentlyContinue

    $versioned = foreach ($d in $dirs) {
        try {
            [pscustomobject]@{
                Dir = $d
                Version = [Version]::Parse($d.Name)
            }
        } catch {
            # Ignore non-version folders
        }
    }

    $ordered = $versioned | Sort-Object -Property Version -Descending

    $toDelete = @($ordered | Select-Object -Skip $MaxBuilds)
    foreach ($item in $toDelete) {
        Write-Host "Removing old build: $($item.Dir.FullName)" -ForegroundColor DarkYellow
        Remove-Item -LiteralPath $item.Dir.FullName -Recurse -Force
    }
}

function Sync-Directory {
    param(
        [Parameter(Mandatory = $true)][string]$SourceDir,
        [Parameter(Mandatory = $true)][string]$DestDir
    )

    if (-not (Test-Path -LiteralPath $SourceDir)) {
        throw "Source directory not found: $SourceDir"
    }

    # Ensure destination exists
    New-Item -ItemType Directory -Force -Path $DestDir | Out-Null

    $robocopy = Get-Command robocopy -ErrorAction SilentlyContinue
    if ($null -ne $robocopy) {
        # /MIR mirrors and deletes extraneous files in destination.
        # Robocopy exit codes: 0-7 are success (including 'some files copied').
        & robocopy $SourceDir $DestDir /MIR /NFL /NDL /NJH /NJS /NP /R:2 /W:1 | Out-Null
        if ($LASTEXITCODE -gt 7) {
            throw "robocopy failed (exit code $LASTEXITCODE) syncing '$SourceDir' -> '$DestDir'"
        }
        return
    }

    # Fallback: wipe destination and copy.
    if (Test-Path -LiteralPath $DestDir) {
        Remove-Item -LiteralPath $DestDir -Recurse -Force
    }
    New-Item -ItemType Directory -Force -Path $DestDir | Out-Null
    Copy-Item -LiteralPath (Join-Path $SourceDir '*') -Destination $DestDir -Recurse -Force
}

$repoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$gameCsproj = Join-Path $repoRoot 'Game\Game.csproj'
$gameDxCsproj = Join-Path $repoRoot 'GameDx\GameDx.csproj'
$launcherCsproj = Join-Path $repoRoot 'Launcher\Launcher.csproj'
$editorCsproj = Join-Path $repoRoot 'LevelEditor\LevelEditor.csproj'

$oldEditorVersion = Get-ProjectVersion -CsprojPath $editorCsproj
$oldGameVersion = Get-ProjectVersion -CsprojPath $gameCsproj

Write-Host "Current versions" -ForegroundColor Green
Write-Host "  Editor: $oldEditorVersion"
Write-Host "  Game  : $oldGameVersion"
Write-Host ""

$newEditorVersion = Read-VersionWithDefault -Label 'Editor' -DefaultVersion $oldEditorVersion
$newGameVersion = Read-VersionWithDefault -Label 'Game' -DefaultVersion $oldGameVersion

if ($newEditorVersion -lt $oldEditorVersion) {
    throw "Editor version cannot go backwards. Current=$oldEditorVersion New=$newEditorVersion"
}
if ($newGameVersion -lt $oldGameVersion) {
    throw "Game version cannot go backwards. Current=$oldGameVersion New=$newGameVersion"
}

$buildEditor = $newEditorVersion -gt $oldEditorVersion
$buildGame = $newGameVersion -gt $oldGameVersion

# Set versions (persist to csproj)
Set-ProjectVersion -CsprojPath $editorCsproj -Version $newEditorVersion
Set-ProjectVersion -CsprojPath $gameCsproj -Version $newGameVersion
if (Test-Path -LiteralPath $gameDxCsproj) {
    Set-ProjectVersion -CsprojPath $gameDxCsproj -Version $newGameVersion
}
if (Test-Path -LiteralPath $launcherCsproj) {
    Set-ProjectVersion -CsprojPath $launcherCsproj -Version $newGameVersion
}

$buildRoot = Join-Path $repoRoot 'Build'
$editorOut = Join-Path $buildRoot (Join-Path 'Editor' $newEditorVersion.ToString())
$gameOut = Join-Path $buildRoot (Join-Path 'Game' $newGameVersion.ToString())

$latestRoot = Join-Path $buildRoot 'Latest'
$latestEditor = Join-Path $latestRoot 'Editor'
$latestGame = Join-Path $latestRoot 'Game'

if ($buildEditor) {
    Publish-Project -CsprojPath $editorCsproj -OutputDir $editorOut -Version $newEditorVersion
} else {
    Write-Host "Editor version unchanged; skipping editor build." -ForegroundColor Yellow
}

if ($buildGame) {
    # Publish a launcher plus separate renderer builds to avoid DLL conflicts between DesktopGL and WindowsDX.
    Publish-Project -CsprojPath $launcherCsproj -OutputDir $gameOut -Version $newGameVersion

    $openGlOut = Join-Path $gameOut 'OpenGL'
    Publish-Project -CsprojPath $gameCsproj -OutputDir $openGlOut -Version $newGameVersion

    if (Test-Path -LiteralPath $gameDxCsproj) {
        $dxOut = Join-Path $gameOut 'DirectX'
        Publish-Project -CsprojPath $gameDxCsproj -OutputDir $dxOut -Version $newGameVersion
    }
} else {
    Write-Host "Game version unchanged; skipping game build." -ForegroundColor Yellow
}

# Always refresh the Latest mirrors for the selected versions.
Write-Host "Syncing Latest outputs" -ForegroundColor Cyan
Sync-Directory -SourceDir $editorOut -DestDir $latestEditor
Sync-Directory -SourceDir $gameOut -DestDir $latestGame

Prune-Builds -BaseDir (Join-Path $buildRoot 'Editor') -MaxBuilds 5
Prune-Builds -BaseDir (Join-Path $buildRoot 'Game') -MaxBuilds 5

Write-Host "" 
$createInstaller = Read-Host "Create installer ZIP too? (y/N)"
if (-not [string]::IsNullOrWhiteSpace($createInstaller) -and $createInstaller.Trim().ToLowerInvariant() -in @('y', 'yes')) {
    $installerScript = Join-Path $repoRoot 'createInstaller.ps1'
    if (-not (Test-Path -LiteralPath $installerScript)) {
        throw "Installer script not found: $installerScript"
    }

    Write-Host "Creating installer..." -ForegroundColor Cyan
    & $installerScript
}

Write-Host "Done." -ForegroundColor Green
