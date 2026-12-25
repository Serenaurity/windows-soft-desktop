# Builds desktop-fx.exe with the C# compiler that ships with Windows. No SDK needed.
param([string]$OutDir = $PSScriptRoot)
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path -LiteralPath $csc)) { throw "C# compiler not found: $csc" }
& $csc /nologo /target:winexe /optimize+ /unsafe /platform:x64 /r:System.Windows.Forms.dll /r:System.Drawing.dll "/out:$OutDir\desktop-fx.exe" "$PSScriptRoot\desktop-fx.cs"
exit $LASTEXITCODE
