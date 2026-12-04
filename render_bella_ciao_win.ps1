#Requires -Version 5.1
[CmdletBinding()]
param(
    [ValidateSet("auto", "front", "pov", "close", "threeq", "side", "handL", "handR")]
    [string]$Angle = "auto",

    [ValidateSet("stand", "sit")]
    [string]$Posture = "stand",

    [int]$Width = 1920,
    [int]$Height = 1080,
    [int]$Fps = 30,
    [double]$Duration = 0,

    [ValidateSet("auto", "nvenc", "libx264")]
    [string]$Encoder = "auto",

    [string]$OutDir = "",
    [string]$QaDir = "",
    [string]$UnityPath = "",
    [string]$FfmpegPath = "",
    [switch]$DryRun
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$PreferredUnityVersion = "6000.6.6f1"
$RepoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$ProjectDir = Join-Path $RepoRoot "VRRavanhatta"
$AudioWav = Join-Path $RepoRoot "bella_ciao_audio.wav"
$TimelineTsv = Join-Path $RepoRoot "bella_ciao_timeline.tsv"
$LogFile = Join-Path $RepoRoot "unity_bella_ciao_render.log"

if ([string]::IsNullOrWhiteSpace($OutDir)) {
    $OutDir = $RepoRoot
}

function Write-Header([string]$Text) {
    Write-Host ""
    Write-Host "============================================================" -ForegroundColor Cyan
    Write-Host "  $Text" -ForegroundColor Cyan
    Write-Host "============================================================" -ForegroundColor Cyan
}

function Show-GpuInfo {
    try {
        $gpus = Get-CimInstance -ClassName Win32_VideoController -ErrorAction Stop
    } catch {
        try {
            $gpus = Get-WmiObject -Class Win32_VideoController -ErrorAction Stop
        } catch {
            $gpus = @()
        }
    }
    foreach ($gpu in $gpus) {
        $ramGb = ""
        if ($gpu.AdapterRAM -and $gpu.AdapterRAM -gt 0) {
            $gb = [Math]::Round($gpu.AdapterRAM / 1GB, 1)
            if ($gb -gt 0) {
                $ramGb = " ($gb GB reported by WMI)"
            }
        }
        Write-Host ("GPU      : {0}{1}" -f $gpu.Name, $ramGb) -ForegroundColor Green
    }
}

function Get-VersionSortValue([string]$PathStr) {
    $m = [regex]::Matches($PathStr, '\d+')
    if ($m.Count -eq 0) { return 0 }
    [long]$score = 0
    $limit = [Math]::Min(4, $m.Count)
    for ($i = 0; $i -lt $limit; $i++) {
        $score = $score * 1000 + [int]$m[$i].Value
    }
    return $score
}

function Find-UnityEditor([string]$Explicit) {
    $candidates = New-Object System.Collections.Generic.List[string]
    if (-not [string]::IsNullOrWhiteSpace($Explicit)) { $candidates.Add($Explicit) }
    if (-not [string]::IsNullOrWhiteSpace($env:UNITY_BIN)) { $candidates.Add($env:UNITY_BIN) }

    foreach ($c in $candidates) {
        if (-not [string]::IsNullOrWhiteSpace($c) -and (Test-Path $c)) {
            return (Resolve-Path $c).Path
        }
    }

    $searchRoots = New-Object System.Collections.Generic.List[string]
    $hubJson = Join-Path $env:APPDATA "UnityHub\secondaryInstallPath.json"
    if (Test-Path $hubJson) {
        try {
            $raw = (Get-Content -Raw $hubJson).Trim().Trim('"')
            if (-not [string]::IsNullOrWhiteSpace($raw)) { $searchRoots.Add($raw) }
        } catch { }
    }

    foreach ($drive in @("C:", "D:", "E:", "F:")) {
        if (Test-Path "$drive\") {
            $searchRoots.Add("$drive\Program Files\Unity\Hub\Editor")
            $searchRoots.Add("$drive\Unity\Hub\Editor")
            $searchRoots.Add("$drive\Unity")
        }
    }

    # Check preferred version first
    foreach ($root in $searchRoots) {
        if (Test-Path $root) {
            $pref = Join-Path (Join-Path $root $PreferredUnityVersion) "Editor\Unity.exe"
            if (Test-Path $pref) { return (Resolve-Path $pref).Path }
        }
    }

    # Otherwise find all Unity.exe installations and pick highest 6000.* / newest
    $discovered = New-Object System.Collections.Generic.List[string]
    foreach ($root in $searchRoots) {
        if (Test-Path $root) {
            try {
                $dirs = Get-ChildItem -Path $root -Directory -ErrorAction SilentlyContinue
                foreach ($d in $dirs) {
                    $exe = Join-Path $d.FullName "Editor\Unity.exe"
                    if (Test-Path $exe) { $discovered.Add($exe) }
                }
            } catch { }
        }
    }

    if ($discovered.Count -gt 0) {
        $sorted = $discovered | Sort-Object -Property @{ Expression = { Get-VersionSortValue $_ } } -Descending
        return (Resolve-Path $sorted[0]).Path
    }

    $hubHint = ""
    $hubExe = "C:\Program Files\Unity Hub\Unity Hub.exe"
    if (Test-Path $hubExe) {
        $hubHint = " Unity Hub was found at '$hubExe' — open it and install Unity $PreferredUnityVersion (no Android module needed)."
    }
    throw "Could not find Unity Editor ($PreferredUnityVersion or 6000.*).$hubHint Or set UNITY_BIN / pass -UnityPath."
}

function Find-Or-Install-Ffmpeg([string]$Explicit, [switch]$IsDryRun) {
    $candidates = New-Object System.Collections.Generic.List[string]
    if (-not [string]::IsNullOrWhiteSpace($Explicit)) { $candidates.Add($Explicit) }
    if (-not [string]::IsNullOrWhiteSpace($env:FFMPEG_BIN)) { $candidates.Add($env:FFMPEG_BIN) }

    $cmd = Get-Command ffmpeg.exe -ErrorAction SilentlyContinue
    if ($null -eq $cmd) { $cmd = Get-Command ffmpeg -ErrorAction SilentlyContinue }
    if ($null -ne $cmd -and -not [string]::IsNullOrWhiteSpace($cmd.Source)) {
        $candidates.Add($cmd.Source)
    }

    $localTool = Join-Path $RepoRoot ".tools\ffmpeg\ffmpeg.exe"
    $candidates.Add($localTool)
    $candidates.Add("C:\ffmpeg\bin\ffmpeg.exe")
    $candidates.Add("C:\ProgramData\chocolatey\bin\ffmpeg.exe")

    $wingetRoot = Join-Path $env:LOCALAPPDATA "Microsoft\WinGet\Packages"
    if (Test-Path $wingetRoot) {
        try {
            $wg = Get-ChildItem -Path $wingetRoot -Filter "ffmpeg.exe" -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
            if ($null -ne $wg) { $candidates.Add($wg.FullName) }
        } catch { }
    }

    foreach ($c in $candidates) {
        if (-not [string]::IsNullOrWhiteSpace($c) -and (Test-Path $c)) {
            return (Resolve-Path $c).Path
        }
    }

    if ($IsDryRun) {
        return "$localTool (will auto-download on first run)"
    }

    Write-Host "[SETUP] ffmpeg.exe not found on PC — downloading portable Windows static build..." -ForegroundColor Yellow
    $toolsDir = Join-Path $RepoRoot ".tools"
    $ffDir = Join-Path $toolsDir "ffmpeg"
    $zipPath = Join-Path $toolsDir "ffmpeg-release-essentials.zip"
    $extractTmp = Join-Path $toolsDir "ffmpeg_extract_tmp"
    New-Item -ItemType Directory -Force -Path $ffDir | Out-Null

    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $url = "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip"
    $curlCmd = Get-Command curl.exe -ErrorAction SilentlyContinue
    if ($null -ne $curlCmd) {
        & $curlCmd.Source -L --fail --progress-bar -o $zipPath $url
        if ($LASTEXITCODE -ne 0) { throw "curl.exe failed to download ffmpeg (exit $LASTEXITCODE)." }
    } else {
        $prevProg = $ProgressPreference
        $ProgressPreference = 'SilentlyContinue'
        try {
            Invoke-WebRequest -Uri $url -OutFile $zipPath -UseBasicParsing
        } finally {
            $ProgressPreference = $prevProg
        }
    }

    if (Test-Path $extractTmp) { Remove-Item -Recurse -Force $extractTmp }
    Expand-Archive -Path $zipPath -DestinationPath $extractTmp -Force

    $foundExe = Get-ChildItem -Path $extractTmp -Filter "ffmpeg.exe" -Recurse | Select-Object -First 1
    if ($null -eq $foundExe) {
        throw "Downloaded ffmpeg archive did not contain ffmpeg.exe."
    }
    Copy-Item -Path $foundExe.FullName -Destination $localTool -Force

    Remove-Item -Force $zipPath -ErrorAction SilentlyContinue
    Remove-Item -Recurse -Force $extractTmp -ErrorAction SilentlyContinue
    Write-Host "[SETUP] Portable ffmpeg ready -> $localTool" -ForegroundColor Green
    return $localTool
}

function Select-Encoder([string]$Requested, [string]$FfmpegExe, [switch]$IsDryRun) {
    if ($Requested -ne "auto") {
        return $Requested
    }
    if ($IsDryRun -and -not (Test-Path $FfmpegExe)) {
        return "nvenc (auto-probe on run)"
    }
    try {
        $pinfo = New-Object System.Diagnostics.ProcessStartInfo
        $pinfo.FileName = $FfmpegExe
        $pinfo.Arguments = "-hide_banner -loglevel error -f lavfi -i color=c=black:s=256x256:d=0.1 -c:v h264_nvenc -f null -"
        $pinfo.UseShellExecute = $false
        $pinfo.RedirectStandardOutput = $true
        $pinfo.RedirectStandardError = $true
        $pinfo.CreateNoWindow = $true
        $p = [System.Diagnostics.Process]::Start($pinfo)
        $p.WaitForExit(8000) | Out-Null
        if ($p.ExitCode -eq 0) {
            return "nvenc"
        }
    } catch { }
    return "libx264"
}

function Read-WavDurationSec([string]$WavPath) {
    $fs = [System.IO.File]::OpenRead($WavPath)
    $br = New-Object System.IO.BinaryReader($fs)
    try {
        if ($fs.Length -lt 44) { throw "WAV file too small: $WavPath" }
        [void]$fs.Seek(12, [System.IO.SeekOrigin]::Begin)
        [int]$byteRate = 0
        [int]$dataSize = 0
        while (($fs.Position + 8) -le $fs.Length) {
            $chunkId = [System.Text.Encoding]::ASCII.GetString($br.ReadBytes(4))
            $chunkSize = $br.ReadInt32()
            if ($chunkId -eq "fmt " -and $chunkSize -ge 16) {
                [void]$br.ReadInt16()
                [void]$br.ReadInt16()
                [void]$br.ReadInt32()
                $byteRate = $br.ReadInt32()
                [void]$fs.Seek($chunkSize - 12, [System.IO.SeekOrigin]::Current)
            } elseif ($chunkId -eq "data") {
                $dataSize = $chunkSize
                break
            } else {
                $pad = $chunkSize % 2
                [void]$fs.Seek($chunkSize + $pad, [System.IO.SeekOrigin]::Current)
            }
        }
        if ($byteRate -le 0 -or $dataSize -le 0) {
            throw "Could not parse WAV fmt/data chunks in $WavPath"
        }
        return ([double]$dataSize / [double]$byteRate)
    } finally {
        $br.Dispose()
        $fs.Dispose()
    }
}

function Test-UnityLockfile([string]$ProjDir, [switch]$IsDryRun) {
    $lockfile = Join-Path $ProjDir "Temp\UnityLockfile"
    if (-not (Test-Path $lockfile)) { return }

    $running = Get-Process -Name "Unity" -ErrorAction SilentlyContinue
    if ($null -ne $running) {
        $msg = "Unity Editor is currently open on this PC. Close Unity first so batch render does not collide."
        if ($IsDryRun) {
            Write-Host "[WARN] $msg" -ForegroundColor Yellow
            return
        }
        throw $msg
    }
    if (-not $IsDryRun) {
        Remove-Item -Force $lockfile -ErrorAction SilentlyContinue
        Write-Host "[INFO] Cleared stale UnityLockfile." -ForegroundColor DarkGray
    }
}

Write-Header "Bella Ciao Ravanhatta Performance - Windows GPU Renderer"

if (-not (Test-Path $ProjectDir)) {
    throw "Unity project folder not found: $ProjectDir"
}
if (-not (Test-Path $AudioWav)) {
    throw "Missing audio WAV: $AudioWav"
}

Show-GpuInfo
$UnityBin = Find-UnityEditor $UnityPath
$FfmpegBin = Find-Or-Install-Ffmpeg $FfmpegPath -IsDryRun:$DryRun
$SelectedEncoder = Select-Encoder $Encoder $FfmpegBin -IsDryRun:$DryRun
$DurSec = if ($Duration -gt 0) { $Duration } else { Read-WavDurationSec $AudioWav }
$DurStr = [string]::Format([System.Globalization.CultureInfo]::InvariantCulture, "{0:0.000}", $DurSec)

$TimelineInfo = "none (built-in library notes)"
$TimelineEnv = ""
if (Test-Path $TimelineTsv) {
    $noteCount = @(Get-Content $TimelineTsv | Where-Object { -not [string]::IsNullOrWhiteSpace($_) }).Count
    $TimelineInfo = "$TimelineTsv ($noteCount notes)"
    $TimelineEnv = $TimelineTsv
}

Test-UnityLockfile $ProjectDir -IsDryRun:$DryRun

$OutList = New-Object System.Collections.Generic.List[string]
$OutName = if ($Angle -eq "auto") { "bella_ciao_performance.mp4" } else { "bella_ciao_$($Angle.ToLowerInvariant()).mp4" }
$OutList.Add((Join-Path $OutDir $OutName))

Write-Host "Unity    : $UnityBin"
Write-Host "Project  : $ProjectDir"
Write-Host "ffmpeg   : $FfmpegBin (encoder=$SelectedEncoder)"
Write-Host ("Audio    : {0} ({1:0.00}s)" -f $AudioWav, $DurSec)
Write-Host "Timeline : $TimelineInfo"
Write-Host ("Video    : {0}x{1} @ {2} fps | camera={3} | posture={4}" -f $Width, $Height, $Fps, $Angle, $Posture)
Write-Host "Log      : $LogFile"
foreach ($o in $OutList) { Write-Host "Output   : $o" }

$UnityArgs = @(
    "-batchmode",
    "-quit",
    "-buildTarget", "Win64",
    "-projectPath", "`"$ProjectDir`"",
    "-executeMethod", "RenderBellaCiaoVideo.RunBatch",
    "-logFile", "`"$LogFile`""
)

if ($DryRun) {
    Write-Host ""
    Write-Host "[DRY RUN] Command:" -ForegroundColor Yellow
    Write-Host "`"$UnityBin`" $($UnityArgs -join ' ')"
    exit 0
}

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
if (Test-Path $LogFile) { Remove-Item -Force $LogFile -ErrorAction SilentlyContinue }

$env:BELLA_CIAO_ANGLE = $Angle
$env:BELLA_CIAO_POSTURE = $Posture
$env:BELLA_CIAO_WIDTH = "$Width"
$env:BELLA_CIAO_HEIGHT = "$Height"
$env:BELLA_CIAO_FPS = "$Fps"
$env:BELLA_CIAO_DURATION = $DurStr
$env:BELLA_CIAO_ENCODER = $SelectedEncoder
$env:BELLA_CIAO_AUDIO_WAV = $AudioWav
$env:BELLA_CIAO_TIMELINE_TSV = $TimelineEnv
$env:BELLA_CIAO_OUT_DIR = $OutDir
$env:BELLA_CIAO_FFMPEG = $FfmpegBin
$env:BELLA_CIAO_QA_DIR = $QaDir
$env:BELLA_CIAO_QA_TIMES = ""

Write-Host ""
Write-Host "[START] Launching Unity GPU batchmode (first run on a fresh clone imports assets for ~1-2 min)..." -ForegroundColor Yellow
$sw = [System.Diagnostics.Stopwatch]::StartNew()

$proc = Start-Process -FilePath $UnityBin -ArgumentList $UnityArgs -WorkingDirectory $RepoRoot -PassThru -NoNewWindow
$null = $proc.Handle

[long]$logPos = 0
$announcedImport = $false
while (-not $proc.HasExited) {
    Start-Sleep -Milliseconds 800
    if (Test-Path $LogFile) {
        try {
            $fs = [System.IO.File]::Open($LogFile, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::ReadWrite)
            $sr = New-Object System.IO.StreamReader($fs)
            try {
                if ($logPos -gt $fs.Length) { $logPos = 0 }
                [void]$fs.Seek($logPos, [System.IO.SeekOrigin]::Begin)
                while (-not $sr.EndOfStream) {
                    $line = $sr.ReadLine()
                    if ($line -match '\[BellaCiaoRender\]|error CS|Exception|Shader compiler') {
                        Write-Host $line
                    } elseif (-not $announcedImport -and $line -match 'Refresh|AssetDatabase|Importing') {
                        Write-Host "[INFO] Unity is importing/compiling project assets for this Windows PC..." -ForegroundColor DarkGray
                        $announcedImport = $true
                    }
                }
                $logPos = $fs.Position
            } finally {
                $sr.Dispose()
                $fs.Dispose()
            }
        } catch { }
    }
}

$proc.WaitForExit()
$sw.Stop()

# Flush remaining log lines
if (Test-Path $LogFile) {
    try {
        $fs = [System.IO.File]::Open($LogFile, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::ReadWrite)
        $sr = New-Object System.IO.StreamReader($fs)
        try {
            if ($logPos -lt $fs.Length) {
                [void]$fs.Seek($logPos, [System.IO.SeekOrigin]::Begin)
                while (-not $sr.EndOfStream) {
                    $line = $sr.ReadLine()
                    if ($line -match '\[BellaCiaoRender\]|error CS|Exception') { Write-Host $line }
                }
            }
        } finally {
            $sr.Dispose()
            $fs.Dispose()
        }
    } catch { }
}

$exitCode = if ($null -ne $proc.ExitCode) { [int]$proc.ExitCode } else { 1 }
if ($exitCode -ne 0) {
    Write-Host ""
    Write-Host "[ERROR] Unity exited with code $exitCode after $([Math]::Round($sw.Elapsed.TotalSeconds, 1))s." -ForegroundColor Red
    if (Test-Path $LogFile) {
        Write-Host "--- Last 30 lines of $LogFile ---" -ForegroundColor Yellow
        Get-Content -Path $LogFile -Tail 30 | ForEach-Object { Write-Host $_ }
        Write-Host "--- End of log tail ---" -ForegroundColor Yellow
    }
    Write-Host "Check full log: $LogFile" -ForegroundColor Red
    exit $exitCode
}

$missing = @($OutList | Where-Object { -not (Test-Path $_) -or ((Get-Item $_).Length -eq 0) })
if ($missing.Count -gt 0) {
    Write-Host ""
    Write-Host "[ERROR] Unity exited 0, but expected MP4 output(s) missing: $($missing -join ', ')" -ForegroundColor Red
    Write-Host "Check full log: $LogFile" -ForegroundColor Red
    exit 1
}

Write-Host ""
Write-Host ("[SUCCESS] Rendered in {0:0.0}s:" -f $sw.Elapsed.TotalSeconds) -ForegroundColor Green
foreach ($o in $OutList) {
    $mb = [Math]::Round((Get-Item $o).Length / 1MB, 2)
    Write-Host "  -> $o ($mb MB)" -ForegroundColor Green
}

# Highlight first finished MP4 in Windows Explorer
try {
    Start-Process "explorer.exe" -ArgumentList "/select,`"$($OutList[0])`""
} catch { }

exit 0
