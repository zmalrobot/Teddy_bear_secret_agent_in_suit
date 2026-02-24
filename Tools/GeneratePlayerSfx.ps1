param(
    [string]$OutDir = $(Join-Path $PSScriptRoot "..\Game\Content\SounEffects\Player"),
    [int]$SampleRate = 44100
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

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

    # RIFF header
    $bw.Write([System.Text.Encoding]::ASCII.GetBytes('RIFF'))
    $bw.Write([int](36 + $dataSize))
    $bw.Write([System.Text.Encoding]::ASCII.GetBytes('WAVE'))

    # fmt chunk
    $bw.Write([System.Text.Encoding]::ASCII.GetBytes('fmt '))
    $bw.Write([int]16)                  # PCM
    $bw.Write([int16]1)                 # audio format = PCM
    $bw.Write([int16]$channels)
    $bw.Write([int]$SampleRate)
    $bw.Write([int]$byteRate)
    $bw.Write([int16]$blockAlign)
    $bw.Write([int16]$bitsPerSample)

    # data chunk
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

$twoPi = 2.0 * [Math]::PI
$rng = New-Object System.Random 12345

# Jump: short upward chirp
$jump = New-Samples -Seconds 0.18 -SampleRate $SampleRate -SampleFunc {
    param($t, $i, $n)
    $f0 = 500.0
    $f1 = 900.0
    $x = $i / [double]($n - 1)
    $f = $f0 + ($f1 - $f0) * $x
    $env = [Math]::Pow(1.0 - $x, 1.6)
    return 0.55 * $env * [Math]::Sin($twoPi * $f * $t)
}

# Shoot: very short clicky burst with decay
$shoot = New-Samples -Seconds 0.09 -SampleRate $SampleRate -SampleFunc {
    param($t, $i, $n)
    $x = $i / [double]($n - 1)
    $env = [Math]::Exp(-14.0 * $x)
    $tone = [Math]::Sin($twoPi * 1400.0 * $t)
    $noise = (($rng.NextDouble() * 2.0) - 1.0)
    return 0.65 * $env * (0.65 * $tone + 0.35 * $noise)
}

# Hit: noisy thump
$hit = New-Samples -Seconds 0.14 -SampleRate $SampleRate -SampleFunc {
    param($t, $i, $n)
    $x = $i / [double]($n - 1)
    $env = [Math]::Exp(-10.0 * $x)
    $noise = (($rng.NextDouble() * 2.0) - 1.0)
    $thump = [Math]::Sin($twoPi * 180.0 * $t)
    return 0.75 * $env * (0.75 * $noise + 0.25 * $thump)
}

# Dead: longer, falling tone
$dead = New-Samples -Seconds 0.38 -SampleRate $SampleRate -SampleFunc {
    param($t, $i, $n)
    $x = $i / [double]($n - 1)
    $f0 = 220.0
    $f1 = 110.0
    $f = $f0 + ($f1 - $f0) * $x
    $env = [Math]::Pow(1.0 - $x, 0.8)
    $wobble = 0.05 * [Math]::Sin($twoPi * 6.0 * $t)
    return 0.65 * $env * [Math]::Sin($twoPi * ($f * (1.0 + $wobble)) * $t)
}

Write-WavPcm16Mono -Path (Join-Path $OutDir 'Jump.wav') -Samples $jump -SampleRate $SampleRate
Write-WavPcm16Mono -Path (Join-Path $OutDir 'Shoot.wav') -Samples $shoot -SampleRate $SampleRate
Write-WavPcm16Mono -Path (Join-Path $OutDir 'Hit.wav') -Samples $hit -SampleRate $SampleRate
Write-WavPcm16Mono -Path (Join-Path $OutDir 'Dead.wav') -Samples $dead -SampleRate $SampleRate

Write-Host "Generated player SFX in: $OutDir"
