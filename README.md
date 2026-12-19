# 飞书正文播报 4.0（FeishuVoice）

一个在 Windows 本机运行的飞书新消息语音播报小工具：读取飞书桌面客户端「独立聊天窗口」里的新文字消息，并用 Windows 自带中文语音朗读出来。

- **不需要**飞书开放平台 API、账号密码、机器人或管理员权限
- **不发起网络请求，不上传聊天内容**
- 读取仅通过 Windows UI Automation 完成；语音使用 .NET `System.Speech` 与系统语音 `Microsoft Huihui Desktop`

> 已验证环境：Windows 11 中文版 + 飞书桌面版 `app\Feishu.exe` 8.11.0.42 + Microsoft Huihui Desktop。安装脚本自检与守护启动已通过。

## 功能特性

- 托盘常驻，自动接入**程序就绪之后新打开的**飞书独立聊天窗口，支持同时监听多个会话
- 只朗读**接入之后新收到的、别人或机器人发来的文字消息**：普通文字、富文本、文本卡片
- 不读历史消息、自己发的消息、系统提示，也不读图片/语音/文件本身
- 独立窗口被最小化时，可自动还原并放到其他窗口后面，保证消息继续刷新（默认开启）
- 托盘面板可调整会话播报顺序、暂停、调整语速
- 锁屏、休眠、远程桌面断开时停止朗读并清空队列；恢复后不补读旧消息
- 登录自启：启动文件夹快捷方式 + 当前用户计划任务，两者都运行隐藏的 PowerShell 守护 `watch.ps1`，等待飞书启动后拉起主程序
- 4.0 使用 `watch.ps1` 替代旧版未签名的 `FeishuVoiceLink.exe` 守护，避免在开启 Smart App Control 的电脑上被拦截

## 快速开始

### 1. 下载

前往 [Releases](https://github.com/zhouwuhua111/FeishuVoice/releases/latest) 下载 `FeishuVoice-v4.0-Windows.zip`，或直接克隆仓库：

```powershell
git clone https://github.com/zhouwuhua111/FeishuVoice.git
cd FeishuVoice
```

> 请把整个包解压/克隆到普通文件夹，不要在压缩包预览窗口里直接运行。

### 2. 安装（当前用户，无需管理员）

双击 `安装.cmd`，或在 Windows PowerShell 5.1 中执行：

```powershell
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File .\install.ps1
```

安装脚本会：

1. 检查系统、.NET Framework 4.x、飞书客户端、中文语音和音频设备
2. 停止当前安装目录下的旧版守护与播报进程
3. 将 `FeishuVoice.exe`、`watch.ps1`、`src\` 和说明文档复制到 `%LOCALAPPDATA%\FeishuVoice\`
4. 在启动文件夹创建 `FeishuVoiceLink.lnk`，由系统自带的 Windows PowerShell 隐藏运行 `watch.ps1`
5. 创建当前用户登录计划任务 `FeishuVoiceLink`（延迟 10 秒）作为备份入口
6. 立即启动守护；若飞书正在运行，会自动拉起 `FeishuVoice.exe --auto`

退出码与日志：

- `0`：安装完成，环境检查全部通过
- `2`：已安装，但存在 WARN 警告（如飞书版本不同、缺少中文语音）
- `1`：安装失败
- 日志：`%LOCALAPPDATA%\FeishuVoice\install-last.log`；守护报错见同目录 `watcher.log`

### 3. 使用

1. 打开飞书主窗口（需可见，不能只藏在托盘里）
2. 等待托盘区出现「飞书正文播报」图标（可能折叠在右下角 `^` 中）
3. 在飞书会话列表里右键目标会话 → **在独立窗口打开**
4. 约一秒后右下角应提示「正在播报『会话名称』」；双击托盘图标可打开面板，查看是否显示「已接入 1 个独立窗口 / 监听中」
5. 让另一个账号或机器人在该会话发送一条新的文字消息，即可听到朗读

> 只自动接入**播报程序就绪之后新打开**的独立窗口。如果之前已经开着旧独立窗口，请先关闭它，再重新右键「在独立窗口打开」。

### 4. 退出与卸载

- 临时收起面板：点击面板「收起到托盘」或最小化；不要用关闭窗口/任务管理器强关面板代替收起
- 彻底退出本次播报：右键托盘图标 →「本次退出播报」（下次飞书启动或登录后仍会被守护拉起）
- 卸载：双击 `卸载.cmd`，或在 PowerShell 执行 `.\uninstall.ps1`。会删除当前用户安装目录、启动快捷方式、计划任务 `FeishuVoiceLink` 和旧 Run 值

## 环境要求

| 项目 | 要求 |
| --- | --- |
| 系统 | Windows 10 / Windows 11 桌面版（x64 为主），需要可交互的已解锁桌面会话 |
| 运行时 | .NET Framework 4.x（Windows 10/11 通常自带 4.8） |
| 语音 | `Microsoft Huihui Desktop`（zh-CN）；缺少时需在 Windows 设置 → 时间和语言 → 语言和区域 → 中文(简体) → 语言选项 → 语音 中安装 |
| 音频 | 可用的默认播放设备（建议先用扬声器，部分蓝牙耳机可能吞第一个字） |
| 飞书 | 中文版桌面客户端，窗口标题为「飞书」，默认用户目录安装：`%LOCALAPPDATA%\Feishu\Feishu.exe` 或 `%LOCALAPPDATA%\Feishu\app*\Feishu.exe` |
| 已验证版本 | Windows 11 中文版 + 飞书 `app\Feishu.exe` 8.11.0.42 + Microsoft Huihui Desktop |

不支持：英文版 Lark、macOS、Linux、无交互桌面的环境；飞书其他版本可能因 UI Automation 结构变化而读不到消息。

## 目录结构

```text
FeishuVoice/
├─ FeishuVoice.exe        播报主程序（托盘 + 面板，.NET Framework WinForms）
├─ watch.ps1              登录守护脚本（隐藏 PowerShell；等待飞书并拉起主程序）
├─ 安装.cmd / install.ps1       一键安装脚本（当前用户，无需管理员）
├─ 卸载.cmd / uninstall.ps1     卸载脚本
├─ 使用说明.txt            完整中文使用说明
├─ AGENT_PROMPT.md         给电脑 Agent 的安装 / 排错提示词
├─ SHA256SUMS.txt         发布文件 SHA-256 校验和
└─ src/
   ├─ Reader4.cs           主程序：托盘、面板、队列、语音
   ├─ Source4.cs           飞书窗口枚举与 UI Automation 读取
   ├─ Rules4.cs            窗口准入与监听门控
   ├─ Logic3.cs            消息过滤、去重与新消息判定
   ├─ Launch4.cs           飞书进程发现、单实例等
   └─ build.ps1            用 Windows 自带 csc.exe 重建主程序
```

## 工作原理与隐私

1. `watch.ps1` 等待同一用户会话中的飞书进程启动，并拉起 `FeishuVoice.exe --auto`
2. 主程序在飞书主窗口可见后进入就绪状态；当用户打开新的独立聊天窗口时纳入监听
3. 通过 Windows UI Automation 读取无障碍树中聊天消息，按消息 ID 与新消息基线过滤出接入后收到的新文字
4. 通过 Windows 系统中文语音朗读，全部在本机完成

- 程序不包含任何网络请求代码，也不需要账号、Cookie、Token 或密钥
- 不修改聊天记录、不自动发送消息
- 朗读会从默认扬声器外放，请注意周围环境与隐私

## 从源码重建

仅在需要适配新版飞书界面时使用。先退出托盘里的播报程序并结束运行 `watch.ps1` 的 PowerShell 进程，然后在本目录执行：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\src\build.ps1
```

脚本使用系统自带 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`，引用 WPF UI Automation、`System.Speech`、WinForms 等系统程序集，重新生成 `FeishuVoice.exe`。

> 重新编译会得到哈希不同的未签名 exe，在开启 Smart App Control 的电脑上可能被拦截；请先在目标机验证能启动后再替换。已发布的预编译 exe 校验值见 `SHA256SUMS.txt`。

## 排错速查

| 现象 | 处理 |
| --- | --- |
| 重启后没有托盘图标 | 查看 `%LOCALAPPDATA%\FeishuVoice\install-last.log` 与 `watcher.log`；确认启动快捷方式存在、计划任务 `FeishuVoiceLink` 为 Ready/Running；重新运行 `安装.cmd` |
| 安装或运行时被 Smart App Control 拦截 | 这是未签名程序的系统策略拦截；不要擅自关闭系统安全功能。详见 [AGENT_PROMPT.md](AGENT_PROMPT.md) 第 6.8 节 |
| 没有声音 | 检查默认播放设备与音量；确认已安装 `Microsoft Huihui Desktop`；安装中文语音包后重跑 `安装.cmd` |
| 打开独立窗口没反应 | 确认托盘图标已出现、飞书主窗口可见，然后关闭旧独立窗口重新右键「在独立窗口打开」 |
| 面板显示「未能核对会话」/「读取暂停」 | 通常是飞书版本 UI 结构变化，需要按 `AGENT_PROMPT.md` 适配源码 |
| 自己给自己发消息不朗读 | 正常现象，程序只读别人或机器人发来的消息 |

完整步骤、重启验证、故障决策树与 Agent 操作约束见：

- [使用说明.txt](使用说明.txt)
- [AGENT_PROMPT.md](AGENT_PROMPT.md)

## 校验

发布文件的 SHA-256 记录在 [SHA256SUMS.txt](SHA256SUMS.txt)。核对预编译主程序：

```powershell
Get-FileHash .\FeishuVoice.exe -Algorithm SHA256
```

当前 `FeishuVoice.exe` 的 SHA-256：`EDF065AFBB3D74DAFC62C5802D19282332049DCB6E34CD000AAB953DBAF6DFB3`。

## 版本

- **v4.0** — 当前版本：PowerShell 守护 `watch.ps1`（兼容 Smart App Control 场景）、多独立窗口接入与播报顺序面板、新消息过滤/去重、锁屏休眠暂停、登录自启。
