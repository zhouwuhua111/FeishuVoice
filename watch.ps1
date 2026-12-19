# FeishuVoice logon watcher (replaces the legacy FeishuVoiceLink.exe on PCs with Smart App Control)
# Started by the Startup shortcut and the logon scheduled task. No admin rights required.
$ErrorActionPreference = 'Continue'
$script:dir = $PSScriptRoot
$script:reader = Join-Path $script:dir 'FeishuVoice.exe'
$overridePath = Join-Path $script:dir 'reader-path.txt'
if (Test-Path -LiteralPath $overridePath -PathType Leaf) {
    try {
        $custom = (Get-Content -LiteralPath $overridePath -Raw -ErrorAction Stop).Trim().Trim('"')
        if ($custom -and (Test-Path -LiteralPath $custom -PathType Leaf)) { $script:reader = $custom }
    } catch { }
}
$script:logPath = Join-Path $script:dir 'watcher.log'
$script:lastErr = ''
$script:lastErrAt = [DateTime]::MinValue

function Write-WatchError([string]$message) {
    $now = Get-Date
    if ($message -ne $script:lastErr -or (($now - $script:lastErrAt).TotalSeconds -gt 60)) {
        $script:lastErr = $message
        $script:lastErrAt = $now
        try {
            Add-Content -LiteralPath $script:logPath -Value ('[{0}] {1}' -f $now.ToString('yyyy-MM-dd HH:mm:ss'), $message) -Encoding UTF8 -ErrorAction SilentlyContinue
        } catch { }
    }
}

if (-not (Test-Path -LiteralPath $script:reader -PathType Leaf)) {
    Write-WatchError ('FeishuVoice.exe not found in ' + $script:dir)
    exit 1
}

$mutex = $null
$owned = $false
try {
    $mutex = New-Object System.Threading.Mutex($false, 'Local\FeishuVoiceLink4')
    try {
        $owned = $mutex.WaitOne(0)
    } catch [System.Threading.AbandonedMutexException] {
        $owned = $true
    }
    if (-not $owned) { exit 0 }

    function Get-FeishuIds {
        $result = New-Object System.Collections.Generic.List[int]
        $feishuHome = Join-Path $env:LOCALAPPDATA 'Feishu'
        try { $homeFull = [IO.Path]::GetFullPath($feishuHome).TrimEnd('\') } catch { return @() }
        $mySession = (Get-Process -Id $PID).SessionId
        foreach ($p in @(Get-Process -Name 'Feishu' -ErrorAction SilentlyContinue)) {
            try {
                if ($p.SessionId -ne $mySession) { continue }
                $path = $p.Path
                if (-not $path) { continue }
                $full = [IO.Path]::GetFullPath($path)
                if ($full -ieq (Join-Path $homeFull 'Feishu.exe')) {
                    $result.Add($p.Id)
                    continue
                }
                $parent = Split-Path -Parent $full
                $leaf = Split-Path -Leaf $parent
                $grand = Split-Path -Parent $parent
                if (($grand -ieq $homeFull) -and ($leaf -match '^app(?:[.-][0-9][a-zA-Z0-9.-]*)?$')) {
                    $result.Add($p.Id)
                }
            } catch { }
        }
        return @($result | Sort-Object -Unique)
    }

    $lastIds = @()
    $failures = 0
    $running = $null

    while ($true) {
        $ids = @()
        try {
            $ids = @(Get-FeishuIds)
            if ($ids.Count -eq 0) {
                $lastIds = @()
                $failures = 0
            } else {
                $overlap = $false
                foreach ($id in $ids) {
                    if ($lastIds -contains $id) { $overlap = $true; break }
                }
                if (-not $overlap) {
                    $failures = 0
                } elseif ($running -and $running.HasExited -and $running.ExitCode -ne 0 -and $failures -lt 3) {
                    $failures++
                    $lastIds = @()
                    $overlap = $false
                }
                $setLast = $true
                if (-not $overlap) {
                    try {
                        if ($running) { try { $running.Dispose() } catch { } }
                        $running = Start-Process -FilePath $script:reader -ArgumentList '--auto' -WorkingDirectory $script:dir -WindowStyle Hidden -PassThru -ErrorAction Stop
                        $script:lastErr = ''
                    } catch {
                        $lastIds = @()
                        $setLast = $false
                        Write-WatchError ('Cannot start FeishuVoice.exe: ' + $_.Exception.Message)
                    }
                }
                if ($setLast) { $lastIds = $ids }
            }
        } catch {
            Write-WatchError ('Watcher loop error: ' + $_.Exception.Message)
        }
        $waitMs = 1200
        if ($ids -and $ids.Count -gt 0) { $waitMs = 2400 }
        Start-Sleep -Milliseconds $waitMs
    }
} finally {
    if ($owned -and $mutex) { try { $mutex.ReleaseMutex() } catch { } }
    if ($mutex) { try { $mutex.Dispose() } catch { } }
}
