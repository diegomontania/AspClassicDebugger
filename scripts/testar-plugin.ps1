# Depura o site de teste pelo F5, no VS 2026 desta máquina, com o plugin instalado. Exige administrador.
# -Instalar: antes, instala o .vsix gerado para todos os usuários. Exige o VS fechado.
# Desfazer: "C:\Program Files\Microsoft Visual Studio\18\Community\Common7\IDE\VSIXInstaller.exe" /admin /uninstall:AspClassicDebugger.7b1f3c52-0d0e-4b39-9a53-2f8f4c1a6d10
param([switch]$Instalar, [ValidateSet('Debug', 'Release')][string]$Configuracao = 'Debug')
$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot
$saida = Join-Path $raiz 'src\AspDepurador.Plugin\bin\teste-vs'
$ide = 'C:\Program Files\Microsoft Visual Studio\18\Community\Common7\IDE'
$site = 'C:\ProgramData\AspClassicDebugger\site'
New-Item -ItemType Directory -Force $saida | Out-Null
Start-Transcript (Join-Path $saida 'resultado.txt') | Out-Null
if ($Instalar -and (Get-Process devenv -ErrorAction SilentlyContinue)) { 'ERRO: feche o Visual Studio antes'; Stop-Transcript | Out-Null; return }

Add-Type -ReferencedAssemblies System.Drawing @'
using System; using System.Drawing; using System.Runtime.InteropServices; using System.Runtime.InteropServices.ComTypes;
public static class Vs {
    [StructLayout(LayoutKind.Sequential)] struct R { public int a, b, c, d; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out R r);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("ole32.dll")] static extern int GetRunningObjectTable(int r, out IRunningObjectTable t);
    [DllImport("ole32.dll")] static extern int CreateBindCtx(int r, out IBindCtx c);
    public static void Salvar(IntPtr h, string arquivo) { R r; GetWindowRect(h, out r); if (r.c <= r.a) return; using (var b = new Bitmap(r.c - r.a, r.d - r.b)) { using (var g = Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); PrintWindow(h, dc, 2); g.ReleaseHdc(dc); } b.Save(arquivo); } }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string classe, string titulo);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr a, IntPtr b);
    public static IntPtr Janela(string titulo) { return FindWindow(null, titulo); }
    public static void Fechar(IntPtr h) { PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); }
    public static object Achar(int pid) {
        IRunningObjectTable t; IBindCtx c; GetRunningObjectTable(0, out t); CreateBindCtx(0, out c);
        IEnumMoniker e; t.EnumRunning(out e); var m = new IMoniker[1];
        while (e.Next(1, m, IntPtr.Zero) == 0) { string n; m[0].GetDisplayName(c, null, out n); if (n.StartsWith("!VisualStudio.DTE.") && n.EndsWith(":" + pid)) { object o; t.GetObject(m[0], out o); return o; } }
        return null;
    }
}
'@
function Invoke-Vs([scriptblock]$acao, [int]$limite = 20) {
    $fim = (Get-Date).AddSeconds($limite)
    while ($true) { try { return & $acao } catch { if ((Get-Date) -gt $fim) { throw }; Start-Sleep -Milliseconds 250 } }
}
function Save-Imagem([string]$nome) { $vs.Refresh(); [Vs]::Salvar($vs.MainWindowHandle, (Join-Path $saida "$nome.png")) }
function Wait-Parada([string]$rotulo) {
    $fim = (Get-Date).AddSeconds(12)
    do { Start-Sleep -Milliseconds 400; $modo = Invoke-Vs { $dte.Debugger.CurrentMode } } while ($modo -ne 2 -and (Get-Date) -lt $fim)
    if ($modo -ne 2) { throw "${rotulo}: não parou (modo $modo)" }
    Start-Sleep -Milliseconds 600
    $linha = Invoke-Vs { "$($dte.ActiveDocument.Name):$($dte.ActiveDocument.Selection.ActivePoint.Line)" }
    $pilha = Invoke-Vs { @($dte.Debugger.CurrentThread.StackFrames | ForEach-Object { $_.FunctionName }) -join ' < ' }
    $locais = Invoke-Vs { @($dte.Debugger.CurrentStackFrame.Locals | ForEach-Object { "$($_.Name){$(@($_.DataMembers | ForEach-Object { "$($_.Name)=$($_.Value)" }) -join ',')}" }) -join ', ' }
    "${rotulo}: $linha | pilha $pilha | locais $locais"
}

$escolhas = Join-Path $env:LOCALAPPDATA 'AspClassicDebugger\sites.json'
$original = $null
if (Test-Path $escolhas) { $original = [IO.File]::ReadAllText($escolhas) }
$vs = $null; $visita = $null; $siteEstavaParado = $false
$appcmd = "$env:windir\System32\inetsrv\appcmd.exe"
try {
    if ($Instalar) {
        $vsix = Join-Path $raiz "src\AspDepurador.Plugin\bin\$Configuracao\net48\AspDepurador.Plugin.vsix"
        $instalador = Start-Process (Join-Path $ide 'VSIXInstaller.exe') -ArgumentList "/quiet /admin `"$vsix`"" -PassThru
        if (-not $instalador.WaitForExit(120000)) { throw 'o VSIXInstaller não terminou' }
        "VSIXInstaller: código $($instalador.ExitCode)"
    }
    [IO.File]::WriteAllText($escolhas, (@{ $site = 'ASPDEBUG_TESTE' } | ConvertTo-Json))
    $siteEstavaParado = [bool](& $appcmd list site ASPDEBUG_TESTE /state:Stopped)
    & $appcmd start apppool /apppool.name:ASPDEBUG_TESTE | Out-Null
    & $appcmd start site ASPDEBUG_TESTE | Out-Null
    # Sem processo no ar, a primeira visita só serviria para o adaptador conectar.
    if (-not (& curl.exe -s -m 95 http://127.0.0.1:8099/simples.asp)) { throw 'o site de teste não respondeu' }
    $vs = Start-Process (Join-Path $ide 'devenv.exe') -ArgumentList "/nosplash `"$site\incluir.asp`"" -PassThru
    $fim = (Get-Date).AddSeconds(100); $dte = $null
    while (-not $dte -and (Get-Date) -lt $fim) { Start-Sleep 1; $dte = [Vs]::Achar($vs.Id) }
    if (-not $dte) { Save-Imagem 'erro'; throw 'o VS não ficou pronto' }
    "VS $(Invoke-Vs { $dte.Version } 60)"
    Invoke-Vs { [void]$dte.ItemOperations.OpenFile("$site\incluir.asp") } 60
    foreach ($id in 0x100..0x103) { "comando $(Invoke-Vs { $c = $dte.Commands.Item('{8E41D7A5-92C6-4F3D-A1B8-6C0E5F9D3B27}', $id); "$($c.Name): $($c.IsAvailable)" } 30)" }
    $submenu = Invoke-Vs { $dte.CommandBars.Item('MenuBar').Controls.Item('Debug').Controls | Where-Object { $_.Caption -eq 'ASP clássico' } }
    if (-not $submenu -or -not $submenu.Visible) { throw 'o submenu ASP clássico não aparece no menu Debug' }
    'submenu visível no menu Debug'
    $botao = Invoke-Vs { $dte.CommandBars.Item('Standard').Controls | Where-Object { $_.Caption -like 'ASP cl*' } }
    if (-not $botao -or -not $botao.Visible) { throw 'o botão ASP clássico não aparece na barra padrão' }
    "botão na barra padrão: posição $($botao.Index), ativo $($botao.Enabled), tipo $($botao.Type) (13 = com seta)"
    "opções da seta: $(Invoke-Vs { @($botao.Controls | ForEach-Object { $_.Caption }) -join ' | ' } 5)"
    Invoke-Vs { [void]$dte.ItemOperations.OpenFile("$raiz\GLOSSARY.md") }; Start-Sleep 1
    "F5 em arquivo comum: disponível $(Invoke-Vs { $dte.Commands.Item('Debug.Start').IsAvailable })"
    Invoke-Vs { [void]$dte.ItemOperations.OpenFile("$site\incluir.asp") }
    Invoke-Vs { $dte.ExecuteCommand('Debug.AspClassicoEscolherSite') }
    $fim = (Get-Date).AddSeconds(10)
    do { Start-Sleep -Milliseconds 500; $janela = [Vs]::Janela('Escolher site do IIS') } while ($janela -eq [IntPtr]::Zero -and (Get-Date) -lt $fim)
    if ($janela -eq [IntPtr]::Zero) { throw 'a janela de escolher o site não abriu' }
    Start-Sleep -Milliseconds 700; [Vs]::Salvar($janela, (Join-Path $saida 'sites.png')); [Vs]::Fechar($janela); 'janela de sites: imagem salva'
    $fim = (Get-Date).AddSeconds(20)
    do { Start-Sleep -Milliseconds 500; $disponivel = Invoke-Vs { $dte.Commands.Item('Debug.Start').IsAvailable } } while (-not $disponivel -and (Get-Date) -lt $fim)
    "F5 em arquivo ASP: disponível $disponivel"
    Invoke-Vs { @($dte.Debugger.Breakpoints | Where-Object { $_.File -like "$site*" }) | ForEach-Object { $_.Delete() } }
    Invoke-Vs { $dte.ActiveDocument.Selection.GotoLine(7) }
    Invoke-Vs { $dte.ExecuteCommand('Debug.ToggleBreakpoint') }
    Invoke-Vs { $dte.ExecuteCommand('Debug.Start') }
    $fim = (Get-Date).AddSeconds(25)
    while ((Invoke-Vs { $dte.Debugger.CurrentMode }) -eq 1 -and (Get-Date) -lt $fim) { Start-Sleep -Milliseconds 400 }
    "modo após F5: $(Invoke-Vs { $dte.Debugger.CurrentMode }) (3 = executando)"
    Start-Sleep 3
    $visita = Start-Process curl.exe -ArgumentList "-s -m 60 -o `"$saida\resposta.txt`" http://127.0.0.1:8099/incluir.asp" -PassThru -WindowStyle Hidden
    Wait-Parada 'breakpoint'
    "Watch contador + 1: $(Invoke-Vs { $dte.Debugger.GetExpression('contador + 1', $false, 3000).Value })"
    Invoke-Vs { $dte.ExecuteCommand('Debug.Locals') }; Start-Sleep 1; Save-Imagem 'parada'
    foreach ($passo in @('F11', 'Debug.StepInto'), @('F10', 'Debug.StepOver'), @('Shift+F11', 'Debug.StepOut')) {
        Invoke-Vs { $dte.ExecuteCommand($passo[1]) }
        Wait-Parada $passo[0]
        if ($passo[0] -eq 'F11') { Save-Imagem 'include' }
    }
    "botão durante a parada: ativo $(Invoke-Vs { $botao.Enabled })"
    Invoke-Vs { $dte.ExecuteCommand('Debug.Start') }
    if ($visita.WaitForExit(8000)) { "F5 na parada continuou a página: $([IO.File]::ReadAllText("$saida\resposta.txt"))" } else { 'F5 na parada: página PRESA' }
    Invoke-Vs { $dte.ExecuteCommand('Debug.StopDebugging') }
    if ($visita.WaitForExit(8000)) { "página ao encerrar: $([IO.File]::ReadAllText("$saida\resposta.txt"))" } else { 'página ao encerrar: PRESA' }
}
catch { "ERRO: $($_.Exception.Message) (linha $($_.InvocationInfo.ScriptLineNumber))"; try { Save-Imagem 'erro' } catch { 'sem imagem' } }
finally {
    if ($siteEstavaParado) { & $appcmd stop site ASPDEBUG_TESTE | Out-Null }
    if ($null -ne $original) { [IO.File]::WriteAllText($escolhas, $original) } elseif (Test-Path $escolhas) { Remove-Item $escolhas }
    if ($vs) {
        try { Invoke-Vs { @($dte.Debugger.Breakpoints | Where-Object { $_.File -like "$site*" }) | ForEach-Object { $_.Delete() } } 4; Invoke-Vs { $dte.Quit() } 5 } catch { "Fechar: $($_.Exception.Message)" }
        if (-not $vs.WaitForExit(10000)) { Stop-Process -Id $vs.Id -Force; 'VS de teste encerrado à força' }
    }
    Stop-Transcript | Out-Null
}
