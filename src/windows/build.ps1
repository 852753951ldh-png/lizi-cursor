$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /win32icon:Chestnut.ico /out:RedPanda.exe /reference:System.Windows.Forms.dll /reference:System.Drawing.dll Panda.cs
if($LASTEXITCODE){throw 'Compile failed'}
Start-Process .\RedPanda.exe -ArgumentList '--preview' -WindowStyle Hidden -Wait



