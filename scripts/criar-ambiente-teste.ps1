# Cria o site ASPDEBUG_TESTE (só 127.0.0.1:8099) e o componente que informa o PID do w3wp.exe.
# Exige administrador. Para desfazer: remover-ambiente-teste.ps1
$ErrorActionPreference = 'Stop'
$dados = 'C:\ProgramData\AspClassicDebugger'
$site = 'ASPDEBUG_TESTE'
$porta = 8099
$appcmd = "$env:windir\System32\inetsrv\appcmd.exe"
New-Item -ItemType Directory -Force "$dados\site" | Out-Null
Start-Transcript "$dados\criar.log" -Force | Out-Null

function Invoke-Appcmd { $saida = & $appcmd @args | Out-String; if ($LASTEXITCODE -ne 0) { throw "appcmd: $saida" }; $saida.Trim() }

try {
    Copy-Item "$PSScriptRoot\..\testes\site\*" "$dados\site" -Recurse -Force
    # Quem rodar o protótipo precisa alterar as páginas durante o teste.
    & icacls.exe "$dados\site" /grant '*S-1-5-32-545:(OI)(CI)M' | Out-Null

    if (-not (& $appcmd list apppool "/name:$site")) {
        Invoke-Appcmd add apppool "/name:$site" /managedRuntimeVersion: /enable32BitAppOnWin64:false
        # Uma página parada no breakpoint não pode ser encerrada pelo ping do IIS.
        Invoke-Appcmd set apppool "/apppool.name:$site" /processModel.pingingEnabled:false /processModel.idleTimeout:00:01:00
    }
    if (-not (& $appcmd list site "/name:$site")) {
        Invoke-Appcmd add site "/name:$site" "/bindings:http/127.0.0.1:${porta}:" "/physicalPath:$dados\site"
        Invoke-Appcmd set app "/app.name:$site/" "/applicationPool:$site"
        Invoke-Appcmd set config $site /section:system.webServer/asp /appAllowDebugging:true /enableParentPaths:true /scriptErrorSentToBrowser:true /commit:apphost
    }

    # Só para o teste: anexar.asp cria este componente e mostra o PID do w3wp.exe do site.
    $anexador = '{B7A0F6D3-52B4-4E0E-9A55-0C6B7B1E3F42}'
    New-Item "HKLM:\SOFTWARE\Classes\AspClassicDebugger.Anexar\CLSID" -Force -Value $anexador | Out-Null
    New-Item "HKLM:\SOFTWARE\Classes\CLSID\$anexador" -Force -Value 'AspClassicDebugger - Anexar' | Out-Null
    New-Item -ItemType Directory -Force "$dados\agente" | Out-Null
    # O w3wp.exe mantém a DLL aberta: o pool de teste para durante a cópia.
    & $appcmd stop apppool "/apppool.name:$site" | Out-Null
    Start-Sleep -Seconds 2
    Copy-Item (Join-Path (Split-Path $PSScriptRoot) 'prototipos\01-conexao\bin\Agente.dll') "$dados\agente" -Force
    # Só neste ambiente descartável: permite trocar a Sonda.dll sem administrador.
    & icacls.exe "$dados\agente" /grant '*S-1-5-32-545:(OI)(CI)M' | Out-Null
    & $appcmd start apppool "/apppool.name:$site" | Out-Null
    $servidor = New-Item "HKLM:\SOFTWARE\Classes\CLSID\$anexador\InprocServer32" -Force -Value 'mscoree.dll'
    $valores = @{
        ThreadingModel = 'Both'; Class = 'Anexador'; RuntimeVersion = 'v4.0.30319'
        Assembly = 'Agente, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null'
        CodeBase = 'file:///C:/ProgramData/AspClassicDebugger/agente/Agente.dll'
    }
    foreach ($nome in $valores.Keys) { $servidor | Set-ItemProperty -Name $nome -Value $valores[$nome] }

    Invoke-Appcmd list site "/name:$site" /text:id | Out-File "$dados\site-id.txt" -Encoding ascii
    'OK'
}
catch { "ERRO: $($_.Exception.Message)" }
finally { Stop-Transcript | Out-Null }
