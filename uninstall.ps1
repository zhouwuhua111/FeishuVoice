# FeishuVoice 4.0 per-user uninstaller (no administrator rights required)
[CmdletBinding()]
param(
    [string]$InstallDir = '',
    [string]$TaskName = 'FeishuVoiceLink',
    [string]$ShortcutName = 'FeishuVoiceLink.lnk',
    [string]$StartupDir = ''
)

$ErrorActionPreference = 'Stop'
if (-not $InstallDir) { $InstallDir = Join-Path $env:LOCALAPPDATA 'FeishuVoice' }
if (-not $StartupDir) { $StartupDir = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Startup' }
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }

Write-Host 'FeishuVoice 4.0 卸载程序'
Write-Host ('安装目录:   ' + $InstallDir)
$hadError = $false

# Stop watcher and reader processes that belong to this install directory.
try {
    $installFull = [IO.Path]::GetFullPath($InstallDir).TrimEnd('\')
    $watchFull = [IO.Path]::GetFullPath((Join-Path $InstallDir 'watch.ps1'))
    for ($round = 0; $round -lt 6; $round++) {
        $procs = @(Get-CimInstance Win32_Process -Filter "Name = 'FeishuVoice.exe' OR Name = 'FeishuVoiceLink.exe' OR Name = 'powershell.exe' OR Name = 'pwsh.exe'" -ErrorAction SilentlyContinue)
        $targets = New-Object System.Collections.Generic.List[object]
        foreach ($p in $procs) {
            $isTarget = $false
            $ep = $p.ExecutablePath
            if ($ep) {
                try {
                    if (([IO.Path]::GetFullPath($ep)).StartsWith($installFull + '\', [StringComparison]::OrdinalIgnoreCase)) { $isTarget = $true }
                } catch { }
            }
            if (-not $isTarget -and $p.CommandLine -and $p.CommandLine.IndexOf($watchFull, [StringComparison]::OrdinalIgnoreCase) -ge 0) { $isTarget = $true }
            if ($isTarget) { $targets.Add($p) }
        }
        if ($targets.Count -eq 0) { break }
        foreach ($t in $targets) {
            Write-Host ('停止进程: ' + $t.Name + ' (PID ' + $t.ProcessId + ')')
            try { Stop-Process -Id $t.ProcessId -Force -ErrorAction SilentlyContinue } catch { }
        }
        Start-Sleep -Milliseconds 350
    }
} catch { }

# Remove startup shortcut.
try {
    $lnk = Join-Path $StartupDir $ShortcutName
    if (Test-Path -LiteralPath $lnk) {
        Remove-Item -LiteralPath $lnk -Force -ErrorAction Stop
        Write-Host ('已删除启动文件夹快捷方式: ' + $lnk)
    } else {
        Write-Host '启动文件夹快捷方式不存在，跳过。'
    }
} catch {
    Write-Host ('删除启动文件夹快捷方式失败: ' + $_.Exception.Message)
    $hadError = $true
}

# Remove logon scheduled task.
try {
    $t = Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue
    if ($t) {
        try { Stop-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue } catch { }
        Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false -ErrorAction Stop
        Write-Host ('已删除登录计划任务: ' + $TaskName)
    } else {
        Write-Host '计划任务不存在，跳过。'
    }
} catch {
    Write-Host ('删除计划任务失败: ' + $_.Exception.Message)
    $hadError = $true
}

# Remove legacy Run value if present.
try {
    Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'FeishuVoiceLink' -ErrorAction SilentlyContinue
    Write-Host '已清理旧的 Run 注册表项（如存在）。'
} catch { }

# Remove install directory.
try {
    if (Test-Path -LiteralPath $InstallDir) {
        Remove-Item -LiteralPath $InstallDir -Recurse -Force -ErrorAction Stop
        Write-Host ('已删除安装目录: ' + $InstallDir)
    } else {
        Write-Host '安装目录不存在，跳过。'
    }
} catch {
    Write-Host ('删除安装目录失败: ' + $_.Exception.Message)
    $hadError = $true
}

if ($hadError) {
    Write-Host '卸载完成，但有部分项目未能清理，请查看上面的提示。'
    exit 2
} else {
    Write-Host '卸载完成。'
    exit 0
}
