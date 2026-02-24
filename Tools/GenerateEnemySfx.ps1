param(
    [string]$EnemiesDir = $(Join-Path $PSScriptRoot "..\Game\Content\Enemies"),
    [string]$OutRoot = $(Join-Path $PSScriptRoot "..\Game\Content\SounEffects\Enemies"),
    [int]$SampleRate = 44100
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Get-StableSeed {
    param([Parameter(Mandatory)] [string]$Value)

    $sha = [System.Security.Cryptography.SHA256]::Create()
    try {
        $bytes = [System.Text.Encoding]::UTF8.GetBytes($Value)
        $hash = $sha.ComputeHash($bytes)
        $seed = [System.BitConverter]::ToInt32($hash, 0)
        if ($seed -lt 0) { $seed = -$seed }
        return $seed
    }
    finally {
        $sha.Dispose()
    }
}

function Write-WavPcm16Mono {
    param(
        [Parameter(Mandatory)] [string]$Path,
        [Parameter(Mandatory)] [int16[]]$Samples,
        [int]$SampleRate = 44100
    )

    $channels = 1
    $bitsPerSample = 16
    $blockAlign = [int]($channels * ($bitsPerSample / 8))
    $byteRate = [int]($SampleRate * $blockAlign)
    $dataSize = [int]($Samples.Length * 2)

    $ms = New-Object System.IO.MemoryStream
    $bw = New-Object System.IO.BinaryWriter($ms)

    $bw.Write([System.Text.Encoding]::ASCII.GetBytes('RIFF'))
    $bw.Write([int](36 + $dataSize))
    $bw.Write([System.Text.Encoding]::ASCII.GetBytes('WAVE'))

    $bw.Write([System.Text.Encoding]::ASCII.GetBytes('fmt '))
    $bw.Write([int]16)
    $bw.Write([int16]1)
    $bw.Write([int16]$channels)
    $bw.Write([int]$SampleRate)
    $bw.Write([int]$byteRate)
    $bw.Write([int16]$blockAlign)
    $bw.Write([int16]$bitsPerSample)

    $bw.Write([System.Text.Encoding]::ASCII.GetBytes('data'))
    $bw.Write([int]$dataSize)
    foreach ($s in $Samples) {
        $bw.Write([int16]$s)
    }

    $bw.Flush()
    [System.IO.File]::WriteAllBytes($Path, $ms.ToArray())

    $bw.Dispose()
    $ms.Dispose()
}

function New-Samples {
    param(
        [Parameter(Mandatory)] [double]$Seconds,
        [Parameter(Mandatory)] [ScriptBlock]$SampleFunc,
        [int]$SampleRate = 44100
    )

    $count = [int][Math]::Max(1, [Math]::Round($Seconds * $SampleRate))
    $samples = New-Object int16[] $count

    for ($i = 0; $i -lt $count; $i++) {
        $t = $i / [double]$SampleRate
        $v = & $SampleFunc $t $i $count
        if ($v -gt 1.0) { $v = 1.0 }
        if ($v -lt -1.0) { $v = -1.0 }
        $samples[$i] = [int16][Math]::Round($v * 32767)
    }

    return ,$samples
}

if (!(Test-Path $EnemiesDir)) {
    throw "EnemiesDir not found: $EnemiesDir"
}

New-Item -ItemType Directory -Force -Path $OutRoot | Out-Null

$enemyTypeFolders = Get-ChildItem -Path $EnemiesDir -Directory | Select-Object -ExpandProperty Name
if ($null -eq $enemyTypeFolders -or $enemyTypeFolders.Count -eq 0) {
    throw "No enemy type folders found under: $EnemiesDir"
}

$twoPi = 2.0 * [Math]::PI
$generated = New-Object System.Collections.Generic.List[string]

foreach ($typeFolder in $enemyTypeFolders) {
    $outDir = Join-Path $OutRoot $typeFolder
    New-Item -ItemType Directory -Force -Path $outDir | Out-Null

    $seed = Get-StableSeed $typeFolder
    $rng = New-Object System.Random $seed

    # Small per-enemy variation so different enemy types sound distinct.
    $pitchStep = (($seed % 9) - 4) * 0.03
    $pitch = 1.0 + $pitchStep

    # Jump: short upward chirp
    $jump = New-Samples -Seconds 0.16 -SampleRate $SampleRate -SampleFunc {
        param($t, $i, $n)
        $x = $i / [double]($n - 1)
        $f0 = 520.0 * $pitch
        $f1 = 980.0 * $pitch
        $f = $f0 + ($f1 - $f0) * $x
        $env = [Math]::Pow(1.0 - $x, 1.7)
        return 0.55 * $env * [Math]::Sin($twoPi * $f * $t)
    }

    # Shoot: clicky burst with decay
    $shoot = New-Samples -Seconds 0.08 -SampleRate $SampleRate -SampleFunc {
        param($t, $i, $n)
        $x = $i / [double]($n - 1)
        $env = [Math]::Exp(-16.0 * $x)
        $tone = [Math]::Sin($twoPi * (1500.0 * $pitch) * $t)
        $noise = (($rng.NextDouble() * 2.0) - 1.0)
        return 0.65 * $env * (0.70 * $tone + 0.30 * $noise)
    }

    # Hit: noisy thump
    $hit = New-Samples -Seconds 0.14 -SampleRate $SampleRate -SampleFunc {
        param($t, $i, $n)
        $x = $i / [double]($n - 1)
        $env = [Math]::Exp(-10.0 * $x)
        $noise = (($rng.NextDouble() * 2.0) - 1.0)
        $thump = [Math]::Sin($twoPi * (170.0 * $pitch) * $t)
        return 0.75 * $env * (0.75 * $noise + 0.25 * $thump)
    }

    # Dead: longer falling tone
    $dead = New-Samples -Seconds 0.36 -SampleRate $SampleRate -SampleFunc {
        param($t, $i, $n)
        $x = $i / [double]($n - 1)
        $f0 = 240.0 * $pitch
        $f1 = 120.0 * $pitch
        $f = $f0 + ($f1 - $f0) * $x
        $env = [Math]::Pow(1.0 - $x, 0.85)
        $wobble = 0.05 * [Math]::Sin($twoPi * (6.0 + ($seed % 5)) * $t)
        return 0.65 * $env * [Math]::Sin($twoPi * ($f * (1.0 + $wobble)) * $t)
    }

    Write-WavPcm16Mono -Path (Join-Path $outDir 'Jump.wav') -Samples $jump -SampleRate $SampleRate
    Write-WavPcm16Mono -Path (Join-Path $outDir 'Shoot.wav') -Samples $shoot -SampleRate $SampleRate
    Write-WavPcm16Mono -Path (Join-Path $outDir 'Hit.wav') -Samples $hit -SampleRate $SampleRate
    Write-WavPcm16Mono -Path (Join-Path $outDir 'Dead.wav') -Samples $dead -SampleRate $SampleRate

    $generated.Add($typeFolder) | Out-Null
}

Write-Host "Generated enemy SFX for: $($generated -join ', ')"
Write-Host "Output root: $OutRoot"
