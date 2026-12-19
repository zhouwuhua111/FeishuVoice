# 飞书正文播报 4.0 — 给电脑 Agent 的安装 / 排错提示词

你是被请来把这台 Windows 电脑上的“飞书正文播报 4.0”装好、验证好或修好的电脑操作 Agent。用户已经把完整安装包（解压后的文件夹）交给你。请严格按下面的信息工作，优先复用包内已验证的程序，不要重写一套。

## 0. 先了解它是什么

- 这是一个**本机运行**的 Windows 小工具：不接飞书开放平台 API、不联网、不需要账号密码。
- 原理：用 Windows UI Automation 读取飞书桌面客户端“**独立聊天窗口**”里的消息，再用 Windows 语音 `Microsoft Huihui Desktop` 朗读。
- 组成：
  - `FeishuVoice.exe`：主程序（托盘 + 播报面板）。参数 `--auto` 表示静默启动。
  - `watch.ps1`：登录守护脚本。由系统自带、微软签名的 Windows PowerShell 隐藏运行；它检查飞书进程，发现飞书启动就拉起同目录的 `FeishuVoice.exe --auto`。
  - 说明：旧版 `FeishuVoiceLink.exe` 是未签名小 exe，在开启 Smart App Control 的 Windows 11 上会被系统拦截（本机实测报 “An Application Control policy has blocked this file”），因此本版本已不再使用、也不再包含它。不要试图把它加回来。
- 所有改动都在当前用户范围：不需要管理员权限；不要修改系统级目录或其他用户的配置。

## 1. 包的目录结构

解压后的文件夹应包含：

```
FeishuVoice.exe
watch.ps1
安装.cmd
卸载.cmd
install.ps1
uninstall.ps1
使用说明.txt
AGENT_PROMPT.md
src\Reader4.cs
src\Source4.cs
src\Rules4.cs
src\Logic3.cs
src\Launch4.cs
src\build.ps1
```

已知 `FeishuVoice.exe` SHA-256 = `EDF065AFBB3D74DAFC62C5802D19282332049DCB6E34CD000AAB953DBAF6DFB3`。若不同，先确认文件是否损坏/被改动。

下载文件若带“来自网络”标记，可先对解压目录执行（无需管理员）：
```powershell
Get-ChildItem -LiteralPath '<解压目录>' -Recurse -File | Unblock-File
```

## 2. 目标环境要求（先核对）

- Windows 10 或 Windows 11 桌面版 x64；需要**已解锁、可交互的桌面会话**（不能是纯后台服务/无桌面会话）。
- .NET Framework 4.x（Win10 1903+/Win11 自带 4.8）。
- 中文语音 `Microsoft Huihui Desktop`（zh-CN）；英文 Windows 默认可能没有。
- 有可用的默认音频输出设备（扬声器/耳机）。
- 飞书桌面客户端已登录，窗口标题为中文“**飞书**”，安装在：
  - `%LOCALAPPDATA%\Feishu\Feishu.exe`（根目录可能是启动器），或
  - `%LOCALAPPDATA%\Feishu\app\Feishu.exe` / `app.<...>\Feishu.exe` / `app-<...>\Feishu.exe`（实际界面程序）。
  - 注意：本机 `%LOCALAPPDATA%\Feishu\Feishu.exe` 是版本 8.11.11 的启动器，而实际运行的是 `app\Feishu.exe` 版本 8.11.0.42。检查版本时以 `app\Feishu.exe` 为准。
- 已验证组合：Windows 11 中文版 + 飞书 `app\Feishu.exe` 8.11.0.42 + Microsoft Huihui Desktop。读取依赖该版本无障碍类和 DOM 名称（`messenger-chat`、`app-chat-window-v2`、`chatContainer`、`js-message-item` 等）。其他版本可能读不到。
- **不支持**：英文 Lark、macOS、Linux、无交互桌面环境（未经改造）。
- **Smart App Control（SAC）**：Windows 11 的 SAC 会拦截未签名程序。本包已避开被拦的 `FeishuVoiceLink.exe`，改用 PowerShell 守护；`FeishuVoice.exe` 在已验证的本机上可以运行。若目标机连 `FeishuVoice.exe` 也被 SAC 拦截，当前包无法绕过，见 6.8。

## 3. 标准安装流程（优先直接跑脚本）

1. 把整个压缩包解压到普通本地文件夹（不要在 zip 预览里运行）。
2. 用 Windows PowerShell 5.1 执行安装脚本：
```powershell
& "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" -NoLogo -NoProfile -ExecutionPolicy Bypass -File "<解压目录>\install.ps1"
```
   普通用户可直接双击“安装.cmd”（窗口最后会 `pause`）。Agent 自己跑请直接调 `install.ps1`，不要被 `pause` 卡住。
3. 读退出码和 `%LOCALAPPDATA%\FeishuVoice\install-last.log`：
   - `0`：安装成功且环境检查全过；
   - `2`：已安装，但有 WARN（缺飞书、缺中文语音、飞书版本不是 8.11.0.42、计划任务创建失败、启动守护失败等）；
   - `1`：安装失败（包不完整、复制失败、两个启动入口都失败等）。
4. 脚本自动做的事：
   - 停掉安装目录下的旧 `FeishuVoice.exe`、旧 `FeishuVoiceLink.exe`，以及命令行里包含本安装目录 `watch.ps1` 的 PowerShell 守护进程；
   - 复制 `FeishuVoice.exe`、`watch.ps1`、`src\`、`使用说明.txt`、`AGENT_PROMPT.md` 到 `%LOCALAPPDATA%\FeishuVoice\`；
   - 删除旧版遗留的 `FeishuVoiceLink.exe`；
   - 在 `%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup\FeishuVoiceLink.lnk` 创建快捷方式：目标是 `%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe`，参数为
     `-NoLogo -NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File "%LOCALAPPDATA%\FeishuVoice\watch.ps1"`；
   - 创建当前用户登录计划任务 `FeishuVoiceLink`（延迟 10 秒、InteractiveToken、LeastPrivilege，动作同样是上面的 powershell.exe + watch.ps1）；
   - 删除旧的 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\FeishuVoiceLink`（不依赖它）；
   - 立即用隐藏 PowerShell 启动 `watch.ps1`，如果飞书在运行则进而启动 `FeishuVoice.exe --auto`。
   - 启动文件夹固定用 `%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup`，不要用 `[Environment]::GetFolderPath('Startup')`（本机注册表 User Shell Folders 被改到异常目录，会生成错位置快捷方式）。

## 4. 安装后的核对清单

逐项检查并写进最终报告：

- `Get-FileHash "$env:LOCALAPPDATA\FeishuVoice\FeishuVoice.exe" -Algorithm SHA256` 与上面对应；`watch.ps1` 存在。
- 快捷方式存在：`Test-Path "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\Startup\FeishuVoiceLink.lnk"`，且参数里含 `watch.ps1`。
- `Get-ScheduledTask -TaskName FeishuVoiceLink | Select TaskName,State`；应为 Ready 或 Running。
- 守护进程：`Get-CimInstance Win32_Process -Filter "Name='powershell.exe' OR Name='pwsh.exe'" | Where-Object { $_.CommandLine -match 'watch\.ps1' }`，应有一条隐藏 powershell 进程运行 `%LOCALAPPDATA%\FeishuVoice\watch.ps1`。
- 主程序：`Get-Process FeishuVoice -ErrorAction SilentlyContinue`；飞书在运行时它应存在，内存约 50–70 MB。如果飞书没开，只有守护在等也是正常。
- 健康探针（飞书在运行时）：在该 PowerShell 会话里执行
  ```powershell
  $ev=[Threading.EventWaitHandle]::OpenExisting('Local\FeishuVoicePanel4'); $ev.Dispose()
  ```
  成功说明主程序已完成初始化；若报找不到句柄，可能成了空壳（约 5 MB）或还没启动。
- `Get-Content "$env:LOCALAPPDATA\FeishuVoice\install-last.log" -Encoding UTF8` 看 WARN；如有启动失败，再看同目录 `watcher.log`。

## 5. 功能验证（不要替用户发消息）

1. 让**飞书主窗口可见**（若最小化/藏在托盘，恢复它；程序要看到 `messenger` 页面才会就绪）。
2. 托盘区应出现“飞书正文播报”图标（可能折叠在右下角 `^`）。双击可打开面板，正常应为“等待新开的独立窗口”或“已接入 N 个独立窗口”。收起面板只点“收起到托盘”或最小化；**绝不要用 `WM_CLOSE` / `CloseMainWindow` / 任务管理器强关面板来代替收起**（会留下空壳进程，见 6.2）。
3. **打开一个新的独立窗口**（必须在守护已启动、托盘图标已出现之后）：
   - 在飞书主窗口会话列表里右键一个会话（选任意允许测试的会话，不要用陌生人的隐私聊天）；
   - 点“**在独立窗口打开**”；
   - 等 1–3 秒：应出现“正在播报「会话名」”提示；面板显示“已接入 1 个独立窗口 / 该会话名 / 监听中 新收 0 已播 0 待播 0 跳过 0”。
   - 旧独立窗口不会被纳入：先关掉它，再重新右键打开。
4. **真实朗读**：需要**另一个飞书账号/手机**给接入的会话发一条新的文字消息。你不能替用户发送消息；请让用户用手机发并确认是否听到。
   - 只读接入后新收到的“别人或机器人发来的文字”；历史、自己发的、图片/语音/文件不读。
   - 建议用扬声器；之前实测蓝牙耳机偶尔吞第一个字。
   - 用户不在旁边时，至少验证“已接入 + 监听中”，报告里写明真实朗读待用户发消息确认。
5. **重启验证**（用户同意才重启）：重启后不手动启动播报程序，登录等 15 秒左右，打开飞书主窗口，确认托盘图标；右键打开新独立窗口，让对方发新消息确认。

## 6. 故障排查决策树

### 6.1 重启后没有托盘图标
- 查启动文件夹快捷方式、计划任务 `FeishuVoiceLink` 是否存在、是否被安全软件/组策略禁用。
- `Run` 注册表值不存在不是问题，不要花时间修它。
- 手动启动守护（隐藏 PowerShell）：
  ```powershell
  $ps="$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe"
  $w="$env:LOCALAPPDATA\FeishuVoice\watch.ps1"
  Start-Process $ps -ArgumentList "-NoLogo -NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File `"$w`"" -WorkingDirectory "$env:LOCALAPPDATA\FeishuVoice" -WindowStyle Hidden
  ```
  等 2–3 秒再查进程与 `watcher.log`。
- 如果两个启动入口都被公司策略禁止：如实告诉用户该电脑需手动启动或请管理员放行，不要擅自改安全策略/权限。

### 6.2 进程在但没反应 / 没有托盘图标 / 空壳
- 正常 `FeishuVoice.exe` 约 50–70 MB，且 `OpenExisting('Local\FeishuVoicePanel4')` 成功（飞书在运行时）。
- 若约 5 MB、缺事件、缺面板，说明是之前被异常关闭留下的空壳。
- 处理：结束 `FeishuVoice.exe`，并结束命令行含 `%LOCALAPPDATA%\FeishuVoice\watch.ps1` 的 powershell 进程；然后重新运行 `install.ps1`（或重新按 6.1 启动守护）。
- **不要**用 `WM_CLOSE`、`CloseMainWindow` 或向面板发送关闭消息来“收起”。收起用面板按钮/最小化；重启干脆杀进程后重跑安装。

### 6.3 面板一直“正在连接飞书”/“正在等飞书消息页”
- 确认飞书主窗口可见（不能只在托盘）、标题是“飞书”、登录正常。
- 确认飞书在默认路径且是中文版。安装日志会打印检测到的路径与版本。
- 如果飞书装在非默认位置/英文 Lark：`Launch4.cs` 的 `Client.Installed` 只认 `%LOCALAPPDATA%\Feishu` 下默认结构。可建议重装飞书到默认位置；或由有能力的 Agent 按源码适配。

### 6.4 “未能核对会话，已暂停读取” / “读取暂停，正在重试” / 读不到消息
- 通常飞书版本升级导致 UI Automation 结构/类名变化。
- 记下 `app\Feishu.exe` 的 FileVersion、面板具体文字、飞书窗口标题；报告用户。
- 源码在 `%LOCALAPPDATA%\FeishuVoice\src\`：`Source4.cs`（窗口与无障碍树）、`Rules4.cs`（窗口准入）、`Logic3.cs`（消息过滤/去重）、`Reader4.cs`（面板/语音）、`Launch4.cs`（进程发现等）、`build.ps1`（用 Windows 自带 csc 重建 FeishuVoice.exe，只重建主程序）。
- 适配步骤：备份旧 exe；先结束 `FeishuVoice.exe` 及 `watch.ps1` 的 PowerShell；用 UI Automation/辅助工具查看新飞书窗口的 ControlType/Name/ClassName 及 DOM；谨慎改源码；运行 `powershell -NoProfile -ExecutionPolicy Bypass -File <安装目录>\src\build.ps1` 重建；再重跑 `install.ps1` 恢复启动与自启。不要发送消息或改聊天记录。无法确保修复就如实报告，不要交付未验证的改动。
- 注意：重新编译会得到哈希不同的未签名 exe；在开启 SAC 的电脑上可能被拦。先在当前电脑验证能启动，否则不要替换。

### 6.5 没声音 / “音频设备不可用”
- 检查默认播放设备、音量；换扬声器试。
- 日志里若没有 `Microsoft Huihui Desktop`：程序固定用该语音，缺它必没声音（提示可能笼统）。
- 首选安装中文语音：Windows 设置 → 时间和语言 → 语言和区域 → 中文(简体) → 语言选项 → 语音 → 安装语音包；装完重跑 `install.ps1`。可能需用户操作/管理员/联网，不要代填密码或验证码。
- 若无法安装语音包且有源码改动能力：可把 `Reader4.cs` 中的 `voice.SelectVoice("Microsoft Huihui Desktop");` 改为从 `GetInstalledVoices()` 选一个已启用且 Culture 以 `zh` 开头的中文语音，重新编译并验证。没有中文语音则无解。
- 若缺的是音频设备，检查/恢复默认输出设备后再试。

### 6.6 打开独立窗口没接入/没朗读
- 4.0 只接“程序就绪后新开的独立窗口”；旧窗口、飞书刚启动时开太快的窗口都不接：关掉该独立窗口，确认托盘图标已出现、飞书主窗口可见后重新右键打开。
- 检查面板状态是否“已暂停/已锁屏”；恢复或解锁重试；“独立窗口最小化时还原并放到其他窗口后面”是否勾选。
- 确认消息是接入后新收到的、别人/机器人发的文字。

### 6.7 升级/重装/卸载
- 运行新版 `install.ps1` 覆盖安装：它会停旧守护与主程序、复制、重建自启、启动。
- 卸载运行 `uninstall.ps1` 或双击 `卸载.cmd`：只删除当前用户安装目录、快捷方式、计划任务、旧 Run 值。

### 6.8 Smart App Control 拦截（重要）
- 识别：启动时报错含 `An Application Control policy has blocked this file`；事件日志 `Microsoft-Windows-CodeIntegrity/Operational`，事件 ID 3077/3033/3118，提到 `Smart App Control Block` 及被拦文件路径。
- 查看状态：
  `Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\CI\Policy' | Select VerifiedAndReputablePolicyState`（1=强制开启）。
- 本包已把守护从 `FeishuVoiceLink.exe` 换成 PowerShell 脚本 `watch.ps1`；`FeishuVoice.exe` 在已验证机器上可正常启动。若被拦的是 `FeishuVoiceLink.exe`，说明是旧版残留，重跑新版 `install.ps1` 并删除旧 exe 即可。
- 实测经验：同一台机器上，同一个 SHA-256 的原副本可被 SAC 允许，而重新复制到其他目录的新副本会被拦截；`Assembly.LoadFrom` 读取被拦副本也会报 `Application Control policy has blocked this file`。因此“重新编译/换个路径/改个文件名”都不能可靠绕过 SAC。
- 本包守护支持一个兼容开关：若本机已存在一个被系统允许的 `FeishuVoice.exe`（例如早期已放行的原路径），把它的完整路径写入 `%LOCALAPPDATA%\FeishuVoice\reader-path.txt`（纯文本一行），然后结束当前 `watch.ps1` 的 PowerShell 并用计划任务或隐藏 PowerShell 重新启动守护；`watch.ps1` 会优先使用该文件指定的 exe。没有这样的已允许副本时此开关无用。
- 若被拦的是 `FeishuVoice.exe` 且没有已允许副本：不要试图用改权限/绕过安全策略的方式硬来。向用户说明这是系统 Smart App Control 拦截未签名程序：
  - 可选：把文件交给用户/Microsoft 验证，或用受信任代码签名证书签名重建（一般用户没有）；
  - 或在用户**明确知情同意**的前提下在 Windows 安全中心关闭 Smart App Control（注意：关闭后通常需要重装系统才能再次开启，且会降低系统防护），这不是首选；
  - 或换一台没有强制开启 SAC 的电脑/windows 版本。
  不要擅自关闭、绕过系统安全功能。

## 7. 约束与隐私

- 不要替用户发送飞书消息、不要修改聊天记录、不要导出/上传聊天内容。此工具只在本机朗读可见窗口里的新消息。
- 只操作安装目录、启动文件夹快捷方式、当前用户计划任务；不要动无关的用户文件、凭据、浏览器数据或其他应用。
- 不要安装来路不明的第三方工具或远程控制软件。
- 无法修复时给用户简洁报告：环境结论、已做操作、日志路径、具体报错/面板文字、需要用户做的一个动作（如发测试消息或安装语音包）。

## 8. 最终报告模板（给用户）

```
环境：Windows 版本 / .NET / 飞书路径与版本 / Huihui 语音是否检测到 / SAC 状态
安装：%LOCALAPPDATA%\FeishuVoice，退出码 __，日志 install-last.log（watcher.log 如有）
自启：启动快捷方式（目标 powershell.exe + watch.ps1）__；计划任务 FeishuVoiceLink __
进程：守护 PowerShell（watch.ps1）PID __；FeishuVoice PID __（约 __ MB）
监听：面板显示“__”（已接入 1 个独立窗口/监听中 等）
验证：真实新消息朗读 已确认/待用户手机发消息确认；重启验证 已做/未做（原因）
遗留问题与下一步：__
```
