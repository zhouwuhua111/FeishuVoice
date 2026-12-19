# FeishuVoice 4.0 per-user installer (no administrator rights required)
[CmdletBinding()]
param(
    [string]$InstallDir = '',
    [string]$TaskName = 'FeishuVoiceLink',
    [string]$ShortcutName = 'FeishuVoiceLink.lnk',
    [string]$StartupDir = '',
    [switch]$NoLaunch
)

$ErrorActionPreference = 'Stop'
if (-not $InstallDir) { $InstallDir = Join-Path $env:LOCALAPPDATA 'FeishuVoice' }
if (-not $StartupDir) { $StartupDir = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Startup' }
$srcDir = $PSScriptRoot
$script:warningCount = 0
$script:logPath = $null

try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }

function Say([string]$message, [string]$level = 'INFO') {
    $line = '[{0}] {1}' -f $level, $message
    Write-Host $line
    if ($script:logPath) {
        try { Add-Content -LiteralPath $script:logPath -Value $line -Encoding UTF8 -ErrorAction SilentlyContinue } catch { }
    }
}

function Warn([string]$message) {
    $script:warningCount++
    Say $message 'WARN'
}

function Fail([string]$message) {
    Say $message 'ERROR'
    exit 1
}

try {
    New-Item -ItemType Directory -Force -Path $InstallDir -ErrorAction Stop | Out-Null
} catch {
    Write-Host ('[ERROR] 无法创建安装目录: ' + $InstallDir + ' - ' + $_.Exception.Message)
    exit 1
}
$script:logPath = Join-Path $InstallDir 'install-last.log'
try { Remove-Item -LiteralPath $script:logPath -Force -ErrorAction SilentlyContinue } catch { }

Say 'FeishuVoice 4.0 安装程序'
Say ('安装包目录: ' + $srcDir)
Say ('安装目录:   ' + $InstallDir)

try {
    # ---------- 1. OS / runtime ----------
    if ([Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT) {
        Fail '本程序仅支持 Windows 桌面系统。'
    }
    $os = [Environment]::OSVersion.Version
    Say ('系统版本: Windows ' + $os.Major + '.' + $os.Minor + '.' + $os.Build)
    if ($os.Major -lt 10) {
        Warn '当前 Windows 低于 Windows 10，本程序未经验证，可能无法运行。'
    }

    $ndp = 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full'
    $release = $null
    try { $release = (Get-ItemProperty -Path $ndp -ErrorAction Stop).Release } catch { }
    if ($release -and [int]$release -ge 378389) {
        Say ('.NET Framework 4.x 已安装 (Release=' + $release + ')')
    } else {
        Warn '未检测到 .NET Framework 4.x，程序可能无法启动。请安装 .NET Framework 4.8 后重新运行安装.cmd。'
    }

    try {
        $sac = (Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\CI\Policy' -ErrorAction SilentlyContinue).VerifiedAndReputablePolicyState
        if ($sac -eq 1) { Say '提示: 本机 Smart App Control 处于强制模式；本安装包使用 PowerShell 守护脚本启动播报主程序，不依赖未签名的 FeishuVoiceLink.exe。' }
    } catch { }

    # ---------- 2. package integrity ----------
    $exeName = 'FeishuVoice.exe'
    $watchName = 'watch.ps1'
    $exeSrc = Join-Path $srcDir $exeName
    $watchSrc = Join-Path $srcDir $watchName
    foreach ($f in @($exeSrc, $watchSrc)) {
        if (-not (Test-Path -LiteralPath $f -PathType Leaf)) {
            Fail ('安装包不完整，缺少文件: ' + $f + '。请重新解压整个压缩包后再运行安装。')
        }
    }

    # ---------- 3. environment checks ----------
    function Find-FeishuExe {
        $base = Join-Path $env:LOCALAPPDATA 'Feishu'
        $candidates = New-Object System.Collections.Generic.List[string]
        if (Test-Path -LiteralPath $base) {
            Get-ChildItem -LiteralPath $base -Directory -ErrorAction SilentlyContinue | Where-Object {
                $_.Name -match '^app(?:[.-][0-9][a-zA-Z0-9.-]*)?$'
            } | Sort-Object LastWriteTime -Descending | ForEach-Object {
                $candidates.Add((Join-Path $_.FullName 'Feishu.exe'))
            }
        }
        $candidates.Add((Join-Path $base 'app\Feishu.exe'))
        $candidates.Add((Join-Path $base 'Feishu.exe'))
        foreach ($c in $candidates) {
            if (Test-Path -LiteralPath $c -PathType Leaf) { return $c }
        }
        return $null
    }

    $feishuExe = Find-FeishuExe
    if ($feishuExe) {
        $feishuVer = ''
        try { $feishuVer = (Get-Item -LiteralPath $feishuExe).VersionInfo.FileVersion } catch { }
        Say ('已检测到飞书客户端: ' + $feishuExe + '  版本: ' + $feishuVer)
        if ($feishuVer -and ($feishuVer -ne '8.11.0.42')) {
            Warn ('飞书版本为 ' + $feishuVer + '，本包只验证过 8.11.0.42 的界面结构；其他版本可能无法读取独立窗口。若面板提示“未能核对会话”，请把本日志和 AGENT_PROMPT.md 交给 Agent 处理。')
        }
    } else {
        Warn '未在 %LOCALAPPDATA%\Feishu 默认安装位置检测到飞书客户端。本程序只识别按用户安装到默认位置的飞书（Feishu.exe 或 app*\Feishu.exe）。请安装/重装飞书到默认位置，或把本日志和 AGENT_PROMPT.md 交给 Agent 处理。'
    }

    $huihui = $false
    try {
        Add-Type -AssemblyName System.Speech -ErrorAction Stop
        $synth = New-Object System.Speech.Synthesis.SpeechSynthesizer
        $voiceNames = New-Object System.Collections.Generic.List[string]
        foreach ($v in $synth.GetInstalledVoices()) {
            $n = $v.VoiceInfo.Name
            $c = $v.VoiceInfo.Culture.Name
            $voiceNames.Add($n + ' (' + $c + ')')
            if ($v.Enabled -and $n -eq 'Microsoft Huihui Desktop') { $huihui = $true }
        }
        $synth.Dispose()
        Say ('已安装的语音: ' + ($voiceNames -join '; '))
    } catch {
        Warn ('检查系统语音时出错: ' + $_.Exception.Message)
    }
    if ($huihui) {
        Say '已检测到中文语音 Microsoft Huihui Desktop。'
    } else {
        Warn '未检测到 Microsoft Huihui Desktop 中文语音（本程序固定使用该语音，缺少它无法朗读）。请到 Windows 设置 → 时间和语言 → 语言和区域 → 中文(简体) → 语言选项 → 语音 中安装中文语音包，然后重新运行安装.cmd；也可把本提示和 AGENT_PROMPT.md 交给 Agent 协助安装中文语音。'
    }

    try {
        $audio = @(Get-CimInstance Win32_SoundDevice -ErrorAction Stop | Where-Object { $_.Status -eq 'OK' })
        if ($audio.Count -gt 0) {
            Say ('检测到音频设备: ' + (($audio | Select-Object -ExpandProperty Name -Unique) -join '; '))
        } else {
            Warn '未检测到状态正常的音频输出设备，播报可能没有声音。请检查扬声器/耳机和默认播放设备。'
        }
    } catch { }

    # ---------- 4. stop old instances / old watcher that belong to this install dir ----------
    $installFull = [IO.Path]::GetFullPath($InstallDir).TrimEnd('\')
    $watchInstalled = Join-Path $InstallDir $watchName
    $watchFull = [IO.Path]::GetFullPath($watchInstalled)
    try {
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
                Say ('停止旧进程: ' + $t.Name + ' (PID ' + $t.ProcessId + ')')
                try { Stop-Process -Id $t.ProcessId -Force -ErrorAction SilentlyContinue } catch { }
            }
            Start-Sleep -Milliseconds 350
        }
    } catch { }

    # ---------- 5. copy files ----------
    $srcFull = [IO.Path]::GetFullPath($srcDir).TrimEnd('\')
    $legacyLink = Join-Path $InstallDir 'FeishuVoiceLink.exe'
    if ($srcFull -ieq $installFull) {
        Say '安装包目录就是目标目录，跳过文件复制。'
    } else {
        Copy-Item -LiteralPath $exeSrc -Destination (Join-Path $InstallDir $exeName) -Force
        Copy-Item -LiteralPath $watchSrc -Destination $watchInstalled -Force

        $srcSub = Join-Path $srcDir 'src'
        if (Test-Path -LiteralPath $srcSub) {
            $destSub = Join-Path $InstallDir 'src'
            New-Item -ItemType Directory -Force -Path $destSub | Out-Null
            Get-ChildItem -LiteralPath $srcSub -File -Recurse | ForEach-Object {
                $rel = $_.FullName.Substring($srcSub.Length).TrimStart('\')
                $dst = Join-Path $destSub $rel
                $parent = Split-Path -Parent $dst
                if (-not (Test-Path -LiteralPath $parent)) { New-Item -ItemType Directory -Force -Path $parent | Out-Null }
                Copy-Item -LiteralPath $_.FullName -Destination $dst -Force
            }
        }
        foreach ($doc in @('使用说明.txt', 'AGENT_PROMPT.md')) {
            $d = Join-Path $srcDir $doc
            if (Test-Path -LiteralPath $d -PathType Leaf) {
                Copy-Item -LiteralPath $d -Destination (Join-Path $InstallDir $doc) -Force
            }
        }
        Say '已复制程序文件到安装目录。'
    }

    # Remove legacy FeishuVoiceLink.exe if an older version of this package installed it.
    if (Test-Path -LiteralPath $legacyLink) {
        try { Remove-Item -LiteralPath $legacyLink -Force -ErrorAction SilentlyContinue } catch { }
    }

    foreach ($f in @($exeName, $watchName)) {
        $h1 = (Get-FileHash -LiteralPath (Join-Path $srcDir $f) -Algorithm SHA256).Hash
        $h2 = (Get-FileHash -LiteralPath (Join-Path $InstallDir $f) -Algorithm SHA256).Hash
        if ($h1 -ne $h2) { Fail ('复制后文件校验不一致: ' + $f) }
    }
    Say '程序文件 SHA-256 校验通过。'

    # ---------- 6. startup shortcut (primary) : powershell.exe -> watch.ps1 ----------
    $psExe = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
    if (-not (Test-Path -LiteralPath $psExe -PathType Leaf)) {
        Fail ('未找到 Windows PowerShell: ' + $psExe)
    }
    $psArgs = '-NoLogo -NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File "' + $watchInstalled + '"'
    $startupOk = $false
    try {
        if (-not (Test-Path -LiteralPath $StartupDir)) { New-Item -ItemType Directory -Force -Path $StartupDir | Out-Null }
        $lnkPath = Join-Path $StartupDir $ShortcutName
        $ws = New-Object -ComObject WScript.Shell
        $sc = $ws.CreateShortcut($lnkPath)
        $sc.TargetPath = $psExe
        $sc.Arguments = $psArgs
        $sc.WorkingDirectory = $InstallDir
        $sc.WindowStyle = 7
        $sc.Description = 'FeishuVoice logon watcher'
        $sc.Save()
        if (Test-Path -LiteralPath $lnkPath) {
            $startupOk = $true
            Say ('已创建启动文件夹快捷方式: ' + $lnkPath)
        } else {
            throw '快捷方式文件未生成'
        }
    } catch {
        Warn ('创建启动文件夹快捷方式失败: ' + $_.Exception.Message)
    }

    # ---------- 7. logon scheduled task (backup) : powershell.exe -> watch.ps1 ----------
    $taskOk = $false
    try {
        $user = [Security.Principal.WindowsIdentity]::GetCurrent().Name
        $xmlUser = [Security.SecurityElement]::Escape($user)
        $xmlPs = [Security.SecurityElement]::Escape($psExe)
        $xmlArgs = [Security.SecurityElement]::Escape($psArgs)
        $xmlDir = [Security.SecurityElement]::Escape($InstallDir)
        $xml = @"
<?xml version="1.0" encoding="UTF-16"?>
<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <RegistrationInfo>
    <Author>$xmlUser</Author>
    <Description>FeishuVoice 登录联动：登录后等待飞书并启动播报程序</Description>
  </RegistrationInfo>
  <Triggers>
    <LogonTrigger>
      <Enabled>true</Enabled>
      <UserId>$xmlUser</UserId>
      <Delay>PT10S</Delay>
    </LogonTrigger>
  </Triggers>
  <Principals>
    <Principal id="Author">
      <UserId>$xmlUser</UserId>
      <LogonType>InteractiveToken</LogonType>
      <RunLevel>LeastPrivilege</RunLevel>
    </Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <AllowHardTerminate>true</AllowHardTerminate>
    <StartWhenAvailable>true</StartWhenAvailable>
    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
    <IdleSettings>
      <StopOnIdleEnd>false</StopOnIdleEnd>
      <RestartOnIdle>false</RestartOnIdle>
    </IdleSettings>
    <AllowStartOnDemand>true</AllowStartOnDemand>
    <Enabled>true</Enabled>
    <Hidden>false</Hidden>
    <RunOnlyIfIdle>false</RunOnlyIfIdle>
    <WakeToRun>false</WakeToRun>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <Priority>7</Priority>
  </Settings>
  <Actions Context="Author">
    <Exec>
      <Command>$xmlPs</Command>
      <Arguments>$xmlArgs</Arguments>
      <WorkingDirectory>$xmlDir</WorkingDirectory>
    </Exec>
  </Actions>
</Task>
"@
        $existingTask = Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue
        if ($existingTask) {
            try { Stop-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue } catch { }
            try { Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false -ErrorAction SilentlyContinue } catch { }
        }
        Register-ScheduledTask -TaskName $TaskName -Xml $xml -Force -ErrorAction Stop | Out-Null
        $taskOk = $true
        Say ('已创建登录计划任务: ' + $TaskName + '（当前用户登录后延迟 10 秒启动守护）')
    } catch {
        Warn ('创建登录计划任务失败（启动文件夹快捷方式仍可独立工作）: ' + $_.Exception.Message)
    }

    # Remove old Run value; it may be cleaned by security software on some PCs and is not used by this installer.
    try { Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'FeishuVoiceLink' -ErrorAction SilentlyContinue } catch { }

    if (-not $startupOk -and -not $taskOk) {
        Fail '启动入口创建失败：启动文件夹快捷方式和计划任务都未能创建。请把本日志交给 Agent 处理。'
    }

    # ---------- 8. launch watcher now ----------
    if (-not $NoLaunch) {
        try {
            Start-Process -FilePath $psExe -ArgumentList $psArgs -WorkingDirectory $InstallDir -WindowStyle Hidden -ErrorAction Stop
            Start-Sleep -Seconds 2
            $watchProcs = @(Get-CimInstance Win32_Process -Filter "Name = 'powershell.exe' OR Name = 'pwsh.exe'" -ErrorAction SilentlyContinue | Where-Object {
                $_.CommandLine -and $_.CommandLine.IndexOf($watchInstalled, [StringComparison]::OrdinalIgnoreCase) -ge 0
            })
            $readerProc = @(Get-Process -Name 'FeishuVoice' -ErrorAction SilentlyContinue)
            $feishuRunning = @(Get-Process -Name 'Feishu' -ErrorAction SilentlyContinue).Count -gt 0
            $wlog = Join-Path $InstallDir 'watcher.log'
            if ($watchProcs.Count -gt 0) {
                Say ('登录联动守护运行中 (PID ' + (($watchProcs | ForEach-Object { $_.ProcessId }) -join ', ') + ')')
            } else {
                Warn '登录联动守护启动后未检测到，请重试或查看 watcher.log / install-last.log。'
            }
            if ($readerProc.Count -gt 0) {
                Say ('播报主程序 FeishuVoice.exe --auto 已启动 (PID ' + $readerProc[0].Id + ')')
            } elseif ($feishuRunning -and $watchProcs.Count -gt 0) {
                Start-Sleep -Seconds 2
                $readerProc = @(Get-Process -Name 'FeishuVoice' -ErrorAction SilentlyContinue)
                if ($readerProc.Count -gt 0) {
                    Say ('播报主程序 FeishuVoice.exe --auto 已启动 (PID ' + $readerProc[0].Id + ')')
                } elseif (Test-Path -LiteralPath $wlog) {
                    $lastLog = Get-Content -LiteralPath $wlog -Encoding UTF8 -Tail 1 -ErrorAction SilentlyContinue
                    Warn ('播报主程序未能启动（飞书正在运行）。watcher.log 最后一条: ' + $lastLog)
                } else {
                    Warn '播报主程序未能启动（飞书正在运行，但没有发现 FeishuVoice.exe）。请把本日志交给 Agent 排查。'
                }
            } else {
                Say '播报主程序尚未启动：如果飞书当前没有运行，这是正常的；守护会在飞书启动后自动拉起它。'
            }
        } catch {
            Warn ('启动守护失败: ' + $_.Exception.Message)
        }
    }

    # ---------- 9. summary ----------
    Say '----------------------------------------'
    if ($script:warningCount -eq 0) {
        Say '安装完成，环境检查全部通过。'
        Say '接下来：打开飞书主窗口 → 右键目标会话 → “在独立窗口打开”。'
        Say '首次接入后，用另一个账号发送一条新的文字消息即可听到朗读。'
        exit 0
    } else {
        Say ('安装完成，但有 ' + $script:warningCount + ' 项警告（见上方 WARN 行）。')
        Say ('安装日志: ' + $script:logPath)
        Say '如有问题，请把 install-last.log、watcher.log 和安装包里的 AGENT_PROMPT.md 交给能操作这台电脑的 Agent。'
        exit 2
    }
} catch {
    Say ('安装失败: ' + $_.Exception.Message) 'ERROR'
    try { Say ($_.ScriptStackTrace) 'ERROR' } catch { }
    exit 1
}
