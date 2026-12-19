# Rebuild FeishuVoice 4.0 main program. Stop FeishuVoice.exe and the watch.ps1 PowerShell watcher first.
# The logon watcher is now watch.ps1 (PowerShell), so only FeishuVoice.exe is built here.
$ErrorActionPreference = 'Stop'
$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$speech = (Get-ChildItem -Path "$env:WINDIR\Microsoft.NET\assembly\GAC_MSIL\System.Speech" -Filter System.Speech.dll -Recurse | Select-Object -First 1).FullName
$refs = @(
    "/r:$fx\WPF\UIAutomationClient.dll",
    "/r:$fx\WPF\UIAutomationTypes.dll",
    "/r:$fx\WPF\WindowsBase.dll",
    "/r:$speech",
    '/r:System.Windows.Forms.dll',
    '/r:System.Drawing.dll',
    '/codepage:65001',
    '/nologo',
    '/optimize+'
)
$out = Split-Path -Parent $PSScriptRoot
& "$fx\csc.exe" @refs /target:winexe "/out:$out\FeishuVoice.exe" "$PSScriptRoot\Reader4.cs" "$PSScriptRoot\Launch4.cs" "$PSScriptRoot\Source4.cs" "$PSScriptRoot\Rules4.cs" "$PSScriptRoot\Logic3.cs"
if ($LASTEXITCODE -ne 0) { exit 1 }
Write-Host "OK -> $out\FeishuVoice.exe"
