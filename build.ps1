param([string]$TargetName="ColorBetween.exe")
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
New-Item -ItemType Directory -Force app | Out-Null
Get-ChildItem packages/sharpdx*/lib/net45/*.dll,packages/microsoft.web.webview2/lib/net462/Microsoft.Web.WebView2.Core.dll,packages/microsoft.web.webview2/lib/net462/Microsoft.Web.WebView2.WinForms.dll,packages/microsoft.web.webview2/runtimes/win-x64/native/WebView2Loader.dll | ForEach-Object { $dest=Join-Path app $_.Name; if(!(Test-Path $dest) -or (Get-FileHash $dest).Hash -ne (Get-FileHash $_.FullName).Hash){ Copy-Item -LiteralPath $_.FullName -Destination $dest -Force } }
Copy-Item packages/microsoft.web.webview2/LICENSE.txt app/WebView2-license.txt -Force
$refs=Get-ChildItem app/*.dll -Exclude WebView2Loader.dll | ForEach-Object {"/r:"+$_.FullName}
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /r:System.Web.Extensions.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll @refs '/resource:색 사이.html,ui' /resource:desktop.js,bridge /resource:screen.hlsl,shader "/out:app/$TargetName" Desktop.cs Graphics.cs
exit $LASTEXITCODE
