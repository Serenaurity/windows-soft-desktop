# Builds desktop-fx, copies it to your profile and starts the last used effect at every logon.
# Current user only, no admin rights. Undo with uninstall.ps1.
#   -Effect   effect to start now: snow, sakura, rain, firefly, lantern, star
#   -NoLogon  do not start at logon
#   -NoStart  install without starting it now
param(
    [string]$InstallDir = "$env:LOCALAPPDATA\desktop-fx",
    [string]$TaskName = 'DesktopFx',
    [ValidateSet('snow', 'sakura', 'rain', 'firefly', 'lantern', 'star')]
    [string]$Effect = 'snow',
    [switch]$NoLogon,
    [switch]$NoStart
)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
$exe = Join-Path (Resolve-Path -LiteralPath $InstallDir).ProviderPath 'desktop-fx.exe'

# Only a copy started from this folder is stopped, so the file can be replaced.
Get-Process -Name desktop-fx -ErrorAction SilentlyContinue | Where-Object Path -eq $exe | ForEach-Object {
    Stop-Process -Id $_.Id -Force
    $_.WaitForExit(5000) | Out-Null
}
& "$PSScriptRoot\build.ps1" -OutDir (Split-Path $exe)
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

if ($NoLogon) {
    if (Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue) { Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false }
} else {
    $user = [Security.Principal.WindowsIdentity]::GetCurrent().Name
    $action = New-ScheduledTaskAction -Execute $exe -Argument 'last'
    $trigger = New-ScheduledTaskTrigger -AtLogOn -User $user
    $trigger.Delay = 'PT10S'
    $settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero)
    Register-ScheduledTask -TaskName $TaskName -Action $action -Trigger $trigger -Settings $settings -Force | Out-Null
}
if (-not $NoStart) { Start-Process -FilePath $exe -ArgumentList $Effect }
"Installed: $exe"
