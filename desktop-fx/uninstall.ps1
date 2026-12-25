# Stops desktop-fx and removes the logon task, the program and the saved choice.
param(
    [string]$InstallDir = "$env:LOCALAPPDATA\desktop-fx",
    [string]$TaskName = 'DesktopFx'
)
$ErrorActionPreference = 'Stop'
if (Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue) {
    Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false
}
$exe = Join-Path $InstallDir 'desktop-fx.exe'
if (Test-Path -LiteralPath $exe) {
    $exe = (Resolve-Path -LiteralPath $exe).ProviderPath
    Get-Process -Name desktop-fx -ErrorAction SilentlyContinue | Where-Object Path -eq $exe | ForEach-Object {
        Stop-Process -Id $_.Id -Force
        $_.WaitForExit(5000) | Out-Null
    }
    Remove-Item -LiteralPath $exe
}
$saved = Join-Path $InstallDir 'last.txt'
if (Test-Path -LiteralPath $saved) { Remove-Item -LiteralPath $saved }
# The folder is removed only when nothing else is in it.
if ((Test-Path -LiteralPath $InstallDir) -and -not (Get-ChildItem -LiteralPath $InstallDir -Force)) {
    Remove-Item -LiteralPath $InstallDir
}
'Uninstalled.'
