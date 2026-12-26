# Roda o protótipo 1 contra o site de teste. Exige administrador, porque o w3wp.exe roda com outro usuário.
$ErrorActionPreference = 'Stop'
$bin = Join-Path (Split-Path $PSScriptRoot) 'prototipos\01-conexao\bin'
$log = Join-Path $bin 'conexao.txt'
function Get-Pagina($nome) {
    $pedido = [Net.HttpWebRequest]::Create("http://127.0.0.1:8099/$nome"); $pedido.Proxy = $null; $pedido.Timeout = 5000
    try { $leitor = New-Object IO.StreamReader($pedido.GetResponse().GetResponseStream()); $leitor.ReadToEnd().Trim() } catch { "FALHOU: $($_.Exception.Message)" }
}
function Invoke-Prototipo($modo) {
    $saida = Join-Path $bin 'rodada.txt'
    $processo = Start-Process "$bin\Prototipo.exe" -ArgumentList "$script:pidSite Active $modo" -PassThru -WindowStyle Hidden -RedirectStandardOutput $saida
    if (-not $processo.WaitForExit(30000)) { Stop-Process -Id $processo.Id; '(tempo esgotado)' }
    Start-Sleep -Milliseconds 300
    [IO.File]::ReadAllLines($saida)
}
# O PID vem da página de teste; com o site travado, usa-se o da rodada anterior.
& {
    $arquivoPid = Join-Path $bin 'pid.txt'
    if ((Get-Pagina 'anexar.asp') -match 'pid (\d+)') { $Matches[1] | Out-File $arquivoPid -Encoding ascii }
    $script:pidSite = (Get-Content $arquivoPid -TotalCount 1).Trim(); "pid do site de teste: $pidSite"
    if ((Get-Process -Id $pidSite -ErrorAction SilentlyContinue).ProcessName -ne 'w3wp') { 'ERRO: o PID não é de um w3wp.'; return }
    '=== 1. recuperar o que estiver parado'; Invoke-Prototipo 'recuperar'; "site: $(Get-Pagina 'simples.asp')"
    '=== 2. depurador encerrado com a página parada'; Invoke-Prototipo 'derrubar'
    '=== 3. recuperar'; Invoke-Prototipo 'recuperar'; "site: $(Get-Pagina 'simples.asp')"
    '=== 4. fluxo completo de novo'; Invoke-Prototipo ''; "site: $(Get-Pagina 'simples.asp')"
    'FIM'
} 2>&1 | Out-File $log -Encoding utf8
