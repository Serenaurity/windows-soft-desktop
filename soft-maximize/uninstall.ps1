# Stops soft-maximize, makes faded windows solid again, and removes the logon task and the program.
param(
    [string]$InstallDir = "$env:LOCALAPPDATA\SoftMaximize",
    [string]$TaskName = 'SoftMaximize'
)
$ErrorActionPreference = 'Stop'
if (Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue) {
    Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false
}
$exe = Join-Path $InstallDir 'soft-maximize.exe'
if (Test-Path -LiteralPath $exe) {
    $exe = (Resolve-Path -LiteralPath $exe).ProviderPath
    # Oldest first: that is the guard, which would otherwise start the program again.
    $running = @(Get-Process -Name soft-maximize -ErrorAction SilentlyContinue | Where-Object Path -eq $exe | Sort-Object StartTime)
    foreach ($p in $running) { Stop-Process -Id $p.Id -Force; $p.WaitForExit(5000) | Out-Null }
    if ($running) { Start-Process -FilePath $exe -ArgumentList 'undim' -Wait }
    Remove-Item -LiteralPath $exe
}
# The folder is removed only when nothing else is in it.
if ((Test-Path -LiteralPath $InstallDir) -and -not (Get-ChildItem -LiteralPath $InstallDir -Force)) {
    Remove-Item -LiteralPath $InstallDir
}
'Uninstalled.'
