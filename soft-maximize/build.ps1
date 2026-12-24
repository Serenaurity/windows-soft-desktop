# Builds soft-maximize.exe with the C# compiler that ships with Windows. No SDK needed.
param([string]$OutDir = $PSScriptRoot)
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path -LiteralPath $csc)) { throw "C# compiler not found: $csc" }
& $csc /nologo /target:winexe /optimize+ /platform:x64 /r:System.Windows.Forms.dll "/out:$OutDir\soft-maximize.exe" "$PSScriptRoot\soft-maximize.cs"
exit $LASTEXITCODE
