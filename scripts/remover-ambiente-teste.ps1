# Desfaz o criar-ambiente-teste.ps1. Exige administrador.
$ErrorActionPreference = 'Stop'
$site = 'ASPDEBUG_TESTE'
$clsid = '{0C0A3666-30C9-11D0-8F20-00805F2CD064}'
$appId = '{6E0B5A52-7C1D-4B8B-9C3E-2F5D8A41C7E9}'
$appcmd = "$env:windir\System32\inetsrv\appcmd.exe"

$chave = "HKLM:\SOFTWARE\Classes\CLSID\$clsid"
if ((Test-Path $chave) -and (Get-ItemProperty $chave).AppID -eq $appId) { Remove-Item $chave -Recurse -Force }
if (Test-Path "HKLM:\SOFTWARE\Classes\AppID\$appId") { Remove-Item "HKLM:\SOFTWARE\Classes\AppID\$appId" -Recurse -Force }
foreach ($sobra in 'AspClassicDebugger.Anexar', 'CLSID\{B7A0F6D3-52B4-4E0E-9A55-0C6B7B1E3F42}') { if (Test-Path "HKLM:\SOFTWARE\Classes\$sobra") { Remove-Item "HKLM:\SOFTWARE\Classes\$sobra" -Recurse -Force } }
if (& $appcmd list site "/name:$site") { & $appcmd delete site "/site.name:$site" }
if (& $appcmd list apppool "/name:$site") { & $appcmd delete apppool "/apppool.name:$site" }
& $appcmd clear config $site /section:system.webServer/asp /commit:apphost 2>$null | Out-Null
Start-Sleep -Seconds 2
if (Test-Path 'C:\ProgramData\AspClassicDebugger') { Remove-Item 'C:\ProgramData\AspClassicDebugger' -Recurse -Force }
'Ambiente de teste removido.'
