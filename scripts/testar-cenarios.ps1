# Roda os cenários do protótipo 3 no site de teste. Exige administrador, porque o w3wp.exe roda com outro usuário.
param([string]$Parte = '')
$ErrorActionPreference = 'Stop'
$prototipos = Join-Path (Split-Path $PSScriptRoot) 'prototipos'
$bin = Join-Path $prototipos '03-asp-real\bin'
$cliente = New-Object Net.WebClient
# Includes com ../ precisam desta opção. Só altera o site de teste.
& "$env:windir\System32\inetsrv\appcmd.exe" set config ASPDEBUG_TESTE /section:system.webServer/asp /enableParentPaths:true /commit:apphost | Out-Null
Start-Sleep -Seconds 1
& {
    if ($cliente.DownloadString('http://127.0.0.1:8099/anexar.asp') -notmatch 'pid (\d+)') { 'ERRO: PID do site de teste não encontrado.'; return }
    $pidSite = $Matches[1]
    $saida = Join-Path $bin 'saida.txt'
    $processo = Start-Process "$bin\Cenarios.exe" -ArgumentList "$pidSite $Parte" -PassThru -WindowStyle Hidden -RedirectStandardOutput $saida -RedirectStandardError "$bin\erros.txt"
    if (-not $processo.WaitForExit(75000)) { Stop-Process -Id $processo.Id; '(tempo esgotado)' }
    Start-Sleep -Milliseconds 300
    [IO.File]::ReadAllLines($saida); [IO.File]::ReadAllLines("$bin\erros.txt")
    # Se algo deu errado no meio de uma parada, a página fica presa: libera sempre.
    $solta = Start-Process "$prototipos\01-conexao\bin\Prototipo.exe" -ArgumentList "$pidSite Active recuperar" -PassThru -WindowStyle Hidden
    [void]$solta.WaitForExit(10000)
    "site no fim: $($cliente.DownloadString('http://127.0.0.1:8099/simples.asp').Trim())"
} 2>&1 | Out-File (Join-Path $bin 'cenarios.txt') -Encoding utf8
