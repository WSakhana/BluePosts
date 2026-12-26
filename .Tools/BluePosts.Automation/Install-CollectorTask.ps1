# Installs or updates the local collector and its scheduled task. Safe to run again after a code change.
[CmdletBinding()]
param(
    [string]$InstallPath = 'D:\Automation\BluePosts',
    [ValidateRange(5, 1440)][int]$IntervalMinutes = 15,
    [ValidateRange(0, 3650)][int]$RetentionDays = 30,
    [string]$TaskName = 'BluePosts - Collector',
    # Registers the task without letting it run yet.
    [switch]$Disabled
)

$ErrorActionPreference = 'Stop'

$existing = Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue
if ($existing -and $existing.State -eq 'Running') {
    throw "'$TaskName' is running. Try again in a minute."
}

# WinExe: no console window flashes on screen, and Task Scheduler still gets the real exit code.
$binPath = Join-Path $InstallPath 'bin'
dotnet publish (Join-Path $PSScriptRoot 'BluePosts.Automation.csproj') -c Release -r win-x64 --self-contained false -p:OutputType=WinExe -o $binPath -v q
if ($LASTEXITCODE -ne 0) { throw 'Publishing the collector failed.' }

$arguments = 'collect --publish --store-path "{0}" --log-folder "{1}" --retention-days {2}' -f `
    (Join-Path $InstallPath 'source'), (Join-Path $InstallPath 'logs'), $RetentionDays
$action = New-ScheduledTaskAction -Execute (Join-Path $binPath 'BluePosts.Automation.exe') -Argument $arguments -WorkingDirectory $InstallPath
$trigger = New-ScheduledTaskTrigger -Once -At (Get-Date).Date -RepetitionInterval (New-TimeSpan -Minutes $IntervalMinutes)
$settings = New-ScheduledTaskSettingsSet -MultipleInstances IgnoreNew -StartWhenAvailable -Disable:$Disabled `
    -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Minutes 14)
# Interactive logon: the GitHub token lives in the user's credential store, which needs an open session.
$principal = New-ScheduledTaskPrincipal -UserId "$env:USERDOMAIN\$env:USERNAME" -LogonType Interactive -RunLevel Limited

Register-ScheduledTask -TaskName $TaskName -Action $action -Trigger $trigger -Settings $settings -Principal $principal -Force `
    -Description 'Collects Blizzard blue posts and starts the BluePosts release workflow on GitHub.' | Out-Null

$retention = if ($RetentionDays) { "$RetentionDays days" } else { 'unlimited' }
Write-Host "Installed '$TaskName' in $InstallPath, every $IntervalMinutes minutes, retention: $retention$(if ($Disabled) { ', disabled' })."
