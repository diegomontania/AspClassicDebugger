# Fotografa uma depuração em um VS 2026 com perfil limpo (sufixo AspDemo) para montar o GIF do Marketplace.
# Exige administrador e o plugin instalado. Não mexa no mouse nem no teclado durante a gravação. Depois: python scripts/montar-gif.py
# -ZoomNormal: volta o editor do perfil de gravação a 100% (o perfil guarda o zoom).
param([switch]$ZoomNormal)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'comum-vs.ps1')
$raiz = Split-Path $PSScriptRoot
$quadros = Join-Path $raiz 'src\AspDepurador.Plugin\bin\demo'
$site = 'C:\ProgramData\AspClassicDebugger\site\demo'
$endereco = 'http://127.0.0.1:8099/demo/order.asp'
$env:ASPCLASSICDEBUGGER_LANG = 'en'
if (Test-Path $quadros) { Remove-Item "$quadros\*.png" } else { New-Item -ItemType Directory $quadros | Out-Null }
Start-Transcript (Join-Path $quadros 'resultado.txt') | Out-Null
# Outra janela por cima poderia mostrar dados que não são para o público.
function Save-Quadro([string]$nome, [switch]$ManterLista) {
    if (-not $ManterLista) { [Vs]::EsconderAvisos($principal) }
    $fim = (Get-Date).AddSeconds(10)
    [Vs]::TrazerParaFrente($principal); Start-Sleep -Milliseconds 900
    while (-not [Vs]::EstaDescoberta($principal)) {
        if ((Get-Date) -gt $fim) { throw "outra janela está cobrindo o VS no quadro $nome" }
        Start-Sleep -Milliseconds 300; [Vs]::TrazerParaFrente($principal)
    }
    [Vs]::Fotografar($principal, (Join-Path $quadros "$nome.png")); "quadro $nome"
}
function Wait-Modo([int]$modo) {
    $fim = (Get-Date).AddSeconds(15)
    while ((Invoke-Vs { $dte.Debugger.CurrentMode }) -ne $modo) { if ((Get-Date) -gt $fim) { throw "o VS não chegou ao modo $modo" }; Start-Sleep -Milliseconds 200 }
}

$escolhas = Join-Path $env:LOCALAPPDATA 'AspClassicDebugger\sites.json'
$original = $null
if (Test-Path $escolhas) { $original = [IO.File]::ReadAllText($escolhas) }
$parado = [bool](& $appcmd list site ASPDEBUG_TESTE /state:Stopped)
$vs = $null
try {
    New-Item -ItemType Directory -Force (Split-Path $escolhas) | Out-Null
    [IO.File]::WriteAllText($escolhas, (@{ $site = 'ASPDEBUG_TESTE' } | ConvertTo-Json))
    & $appcmd start apppool /apppool.name:ASPDEBUG_TESTE | Out-Null
    & $appcmd start site ASPDEBUG_TESTE | Out-Null
    $aberto = Start-Vs "/rootsuffix AspDemo /nosplash `"$site\order.asp`""
    $vs = $aberto.Processo; $dte = $aberto.Dte
    Invoke-Vs { $dte.MainWindow.WindowState = 0 } 40
    Invoke-Vs { [void]$dte.ItemOperations.OpenFile("$site\order.asp") } 40
    Invoke-Vs { if (-not $dte.Commands.Item($grupoDeComandos, 0x100).IsAvailable) { throw 'ainda carregando' } } 40
    $principal = [Vs]::MaiorJanela($vs.Id)
    if ($principal -eq [IntPtr]::Zero) { throw 'janela do VS não encontrada' }
    [Vs]::Posicionar($principal, 1280, 800)
    # O perfil é só da gravação, então fechar painéis não muda o VS do usuário.
    Invoke-Vs { foreach ($janela in @($dte.Windows)) { if ($janela.Kind -eq 'Tool' -and $janela.Visible) { try { $janela.Close() } catch { } } } }
    # A página de novidades abre sozinha em perfil novo.
    foreach ($janela in @($dte.Windows)) { try { if ($janela.Caption -match "What's New") { $janela.Close() } } catch { } }
    Invoke-Vs { [void]$dte.ItemOperations.OpenFile("$site\order.asp"); $dte.ActiveDocument.Activate() }; Start-Sleep 1
    if ($ZoomNormal) {
        # Não há comando para voltar a 100%: vai ao mínimo (20%) e sobe 17 passos de 10%.
        foreach ($volta in 1..40) { try { $dte.ExecuteCommand('View.ZoomOut') } catch { } }
        foreach ($volta in 1..17) { try { $dte.ExecuteCommand('View.ZoomIn') } catch { } }
    }
    Invoke-Vs { @($dte.Debugger.Breakpoints) | ForEach-Object { $_.Delete() } }
    Invoke-Vs { $dte.ActiveDocument.Selection.GotoLine(8) }
    Invoke-Vs { $dte.ExecuteCommand('Debug.ToggleBreakpoint') }
    if (-not (& curl.exe -s -m 95 http://127.0.0.1:8099/simples.asp)) { throw 'o site de teste não respondeu' }
    Save-Quadro '1-breakpoint'
    Invoke-Vs { $dte.ExecuteCommand('Debug.Start') }
    Wait-Modo 3
    Invoke-Vs { $dte.ExecuteCommand('Debug.Output') }
    Start-Sleep 2; Save-Quadro '2-conectado'
    $visita = Start-Process curl.exe -ArgumentList "-s -m 60 -o `"$quadros\resposta.txt`" $endereco" -PassThru -WindowStyle Hidden
    Wait-Modo 2
    Invoke-Vs { $dte.ExecuteCommand('Debug.Locals') }; Save-Quadro '3-parou'
    Invoke-Vs { $dte.ExecuteCommand('Debug.StepInto') }; Start-Sleep -Milliseconds 700; Wait-Modo 2; Save-Quadro '4-include'
    Invoke-Vs { $dte.ExecuteCommand('Debug.StepOver') }; Start-Sleep -Milliseconds 700; Wait-Modo 2; Save-Quadro '5-passo'
    Invoke-Vs { $dte.ExecuteCommand('Debug.StepOut') }; Start-Sleep -Milliseconds 700; Wait-Modo 2; Save-Quadro '6-voltou'
    Invoke-Vs { $dte.ExecuteCommand('Debug.Start') }; [void]$visita.WaitForExit(8000)
    "página: $([IO.File]::ReadAllText("$quadros\resposta.txt").Trim())"
    Invoke-Vs { $dte.ExecuteCommand('Debug.StopDebugging') }; Wait-Modo 1

    # A lista da seta, aberta com um clique na posição que a acessibilidade informa.
    Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
    $janela = [Windows.Automation.AutomationElement]::FromHandle($principal)
    $condicao = New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::NameProperty, 'ASP Classic')
    foreach ($elemento in $janela.FindAll('Descendants', $condicao)) {
        $area = $elemento.Current.BoundingRectangle
        if ($area.IsEmpty -or $area.Width -gt 200) { continue }
        [Vs]::TrazerParaFrente($principal); Start-Sleep -Milliseconds 500
        [Vs]::Clicar([int]($area.Right - 7), [int]($area.Top + $area.Height / 2))
        Save-Quadro '7-opcoes' -ManterLista
        [Vs]::Clicar([int]($area.Right - 7), [int]($area.Top + $area.Height / 2))
        break
    }
}
catch { "ERRO: $($_.Exception.Message) (linha $($_.InvocationInfo.ScriptLineNumber))"; if ($vs) { try { Save-Quadro 'erro' } catch { 'sem imagem' } } }
finally {
    if ($parado) { & $appcmd stop site ASPDEBUG_TESTE | Out-Null }
    if ($null -ne $original) { [IO.File]::WriteAllText($escolhas, $original) } elseif (Test-Path $escolhas) { Remove-Item $escolhas }
    if ($vs) { Stop-Vs $vs $dte }
    Stop-Transcript | Out-Null
}
