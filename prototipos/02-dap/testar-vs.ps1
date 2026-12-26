# Abre um VS 2026 próprio, dispara os comandos do teclado pelo DTE e mostra o que ele exibe. Fecha só esse VS.
$ErrorActionPreference = 'Stop'
$bin = Join-Path $PSScriptRoot 'bin'
$pagina = Join-Path $PSScriptRoot 'paginas\pagina.asp'
$launch = Join-Path $bin 'launch.json'
@{ type = 'asp-classico'; request = 'launch'; name = 'ASP'; program = $pagina; '$adapter' = (Join-Path $bin 'AdaptadorFalso.exe') } | ConvertTo-Json | Out-File $launch -Encoding ascii

Add-Type -ReferencedAssemblies System.Drawing @'
using System; using System.Drawing; using System.Runtime.InteropServices;
public static class Janela {
    [StructLayout(LayoutKind.Sequential)] struct R { public int a, b, c, d; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out R r);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    public static void Salvar(IntPtr h, string arquivo) { R r; GetWindowRect(h, out r); using (var b = new Bitmap(r.c - r.a, r.d - r.b)) { using (var g = Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); PrintWindow(h, dc, 2); g.ReleaseHdc(dc); } b.Save(arquivo); } }
}
'@
# O VS recusa chamadas enquanto está ocupado: repetir é o esperado.
function Invoke-Vs([scriptblock]$acao, [int]$limite = 20) {
    $fim = (Get-Date).AddSeconds($limite)
    while ($true) { try { return & $acao } catch { if ((Get-Date) -gt $fim) { throw }; Start-Sleep -Milliseconds 250 } }
}
function Wait-Parada($rotulo) {
    $fim = (Get-Date).AddSeconds(12)
    do { Start-Sleep -Milliseconds 400; $modo = Invoke-Vs { $dte.Debugger.CurrentMode } } while ($modo -ne 2 -and (Get-Date) -lt $fim)
    if ($modo -ne 2) { "${rotulo}: NÃO parou (modo $modo)"; return }
    Start-Sleep -Milliseconds 600
    $quadro = Invoke-Vs { $dte.Debugger.CurrentStackFrame.FunctionName }
    $linha = Invoke-Vs { "$($dte.ActiveDocument.Name):$($dte.ActiveDocument.Selection.ActivePoint.Line)" }
    $pilha = Invoke-Vs { @($dte.Debugger.CurrentThread.StackFrames | ForEach-Object { $_.FunctionName }) -join ' < ' }
    $locais = Invoke-Vs { @($dte.Debugger.CurrentStackFrame.Locals | ForEach-Object { "$($_.Name){$(@($_.DataMembers | ForEach-Object { "$($_.Name)=$($_.Value)" }) -join ',')}" }) -join ', ' }
    "${rotulo}: cursor em $linha | quadro $quadro | pilha $pilha | locais $locais"
}
$antes = @(Get-Process devenv -ErrorAction SilentlyContinue | ForEach-Object Id)
$dte = New-Object -ComObject VisualStudio.DTE.18.0
$processo = Get-Process devenv | Where-Object { $antes -notcontains $_.Id } | Select-Object -First 1
try {
    "VS $(Invoke-Vs { $dte.Version } 60), pid $($processo.Id)"
    Invoke-Vs { $dte.MainWindow.Visible = $true }
    Invoke-Vs { [void]$dte.ItemOperations.OpenFile($pagina) } 40
    Invoke-Vs { $dte.ActiveDocument.Selection.GotoLine(5) }
    Invoke-Vs { $dte.ExecuteCommand('Debug.ToggleBreakpoint') }
    "breakpoints após F9: $(Invoke-Vs { @($dte.Debugger.Breakpoints | ForEach-Object { "$(Split-Path $_.File -Leaf):$($_.FileLine)" }) -join ', ' })"
    $dte.ExecuteCommand('DebugAdapterHost.Launch', "/LaunchJson:`"$launch`"")
    Wait-Parada 'início'
    $processo.Refresh(); [Janela]::Salvar($processo.MainWindowHandle, (Join-Path $bin 'parada.png'))
    "Watch: $(Invoke-Vs { $dte.Debugger.GetExpression('Session("usuario")', $false, 3000).Value })"
    foreach ($passo in @('F10', 'Debug.StepOver'), @('F11', 'Debug.StepInto'), @('Shift+F11', 'Debug.StepOut'), @('F5', 'Debug.Start')) {
        Invoke-Vs { $dte.ExecuteCommand($passo[1]) }
        Wait-Parada $passo[0]
        if ($passo[0] -eq 'F11') { [Janela]::Salvar($processo.MainWindowHandle, (Join-Path $bin 'include.png')) }
    }
    # Breakpoint dentro do include, com a depuração já em andamento.
    Invoke-Vs { [void]$dte.ItemOperations.OpenFile((Join-Path $PSScriptRoot 'paginas\comum.inc')) }
    Invoke-Vs { $dte.ActiveDocument.Selection.GotoLine(5) }
    Invoke-Vs { $dte.ExecuteCommand('Debug.ToggleBreakpoint') }
    Invoke-Vs { $dte.ExecuteCommand('Debug.Locals') }
    Invoke-Vs { $dte.ExecuteCommand('Debug.Start') }
    Wait-Parada 'F5 até o breakpoint do include'
    $processo.Refresh(); [Janela]::Salvar($processo.MainWindowHandle, (Join-Path $bin 'locais.png'))
    Invoke-Vs { $dte.ExecuteCommand('Debug.StopDebugging') }; Start-Sleep -Seconds 1
    "modo no fim: $(Invoke-Vs { $dte.Debugger.CurrentMode })"
}
catch { "ERRO: $($_.Exception.Message) (linha $($_.InvocationInfo.ScriptLineNumber))"; try { $processo.Refresh(); [Janela]::Salvar($processo.MainWindowHandle, (Join-Path $bin 'erro.png')) } catch { 'sem imagem' } }
finally {
    try { Invoke-Vs { @($dte.Debugger.Breakpoints | Where-Object { $_.File -like "$PSScriptRoot*" }) | ForEach-Object { $_.Delete() } } 5; Invoke-Vs { $dte.Quit() } 10 } catch { "Fechar: $($_.Exception.Message)" }
    if ($processo -and -not $processo.WaitForExit(12000)) { Stop-Process -Id $processo.Id -Force; 'VS de teste encerrado à força' }
}
