# Builds soft-maximize, copies it to your profile and starts it at every logon.
# Current user only, no admin rights. Undo with uninstall.ps1.
#   -NoDim    do not fade unfocused windows
#   -NoStart  install without starting it now
param(
    [string]$InstallDir = "$env:LOCALAPPDATA\SoftMaximize",
    [string]$TaskName = 'SoftMaximize',
    [switch]$NoDim,
    [switch]$NoStart
)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
$exe = Join-Path (Resolve-Path -LiteralPath $InstallDir).ProviderPath 'soft-maximize.exe'

# Only a copy started from this folder is stopped, so the file can be replaced.
# Oldest first: that is the guard, which would otherwise start the program again.
Get-Process -Name soft-maximize -ErrorAction SilentlyContinue | Where-Object Path -eq $exe | Sort-Object StartTime | ForEach-Object {
    Stop-Process -Id $_.Id -Force
    $_.WaitForExit(5000) | Out-Null
}
& "$PSScriptRoot\build.ps1" -OutDir (Split-Path $exe)
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

$user = [Security.Principal.WindowsIdentity]::GetCurrent().Name
$action = New-ScheduledTaskAction -Execute $exe -Argument $(if ($NoDim) { 'guard nodim' } else { 'guard' })
$trigger = New-ScheduledTaskTrigger -AtLogOn -User $user
$settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero)
Register-ScheduledTask -TaskName $TaskName -Action $action -Trigger $trigger -Settings $settings -Force | Out-Null
if (-not $NoStart) { Start-ScheduledTask -TaskName $TaskName }
"Installed: $exe"
