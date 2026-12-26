# Instala o .vsix em uma instância separada do VS 2026 (sufixo AspTeste) e depura o site de teste pelo menu do plugin.
# Exige administrador. Desfazer: scripts\testar-plugin.ps1 -Remover
param([switch]$Remover)
$ErrorActionPreference = 'Stop'
$sufixo = 'AspTeste'
$raiz = Split-Path $PSScriptRoot
$saida = Join-Path $raiz 'src\AspDepurador.Plugin\bin\teste-vs'
$ide = 'C:\Program Files\Microsoft Visual Studio\18\Community\Common7\IDE'
$site = 'C:\ProgramData\AspClassicDebugger\site'
$idDoPlugin = 'AspClassicDebugger.7b1f3c52-0d0e-4b39-9a53-2f8f4c1a6d10'
New-Item -ItemType Directory -Force $saida | Out-Null
Start-Transcript (Join-Path $saida 'resultado.txt') | Out-Null

function Invoke-Instalador([string]$argumentos) {
    $p = Start-Process (Join-Path $ide 'VSIXInstaller.exe') -ArgumentList $argumentos -PassThru -WindowStyle Hidden
    if (-not $p.WaitForExit(90000)) { Stop-Process -Id $p.Id -Force; throw 'o VSIXInstaller não terminou' }
    "VSIXInstaller: código $($p.ExitCode)"
}
if ($Remover) {
    Invoke-Instalador "/quiet /rootSuffix:$sufixo /uninstall:$idDoPlugin"
    Stop-Transcript | Out-Null
    return
}

# Cópia do .vsix instalada só para o usuário: a instância separada não aceita extensão para todos.
Add-Type -AssemblyName System.IO.Compression.FileSystem
$vsix = Join-Path $saida 'teste.vsix'
Copy-Item (Join-Path $raiz 'src\AspDepurador.Plugin\bin\Debug\net48\AspDepurador.Plugin.vsix') $vsix -Force
$zip = [IO.Compression.ZipFile]::Open($vsix, 'Update')
foreach ($nome in 'extension.vsixmanifest', 'manifest.json', 'catalog.json') {
    $item = $zip.GetEntry($nome); $leitor = New-Object IO.StreamReader $item.Open(); $texto = $leitor.ReadToEnd(); $leitor.Dispose(); $item.Delete()
    $texto = $texto -replace ' AllUsers="true"', '' -replace '"allUsers":true', '"allUsers":false' -replace '"perMachine":true', '"perMachine":false'
    $gravador = New-Object IO.StreamWriter $zip.CreateEntry($nome).Open(); $gravador.Write($texto); $gravador.Dispose()
}
$zip.Dispose()

Add-Type -ReferencedAssemblies System.Drawing @'
using System; using System.Drawing; using System.Runtime.InteropServices; using System.Runtime.InteropServices.ComTypes;
public static class Vs {
    [StructLayout(LayoutKind.Sequential)] struct R { public int a, b, c, d; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out R r);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("ole32.dll")] static extern int GetRunningObjectTable(int r, out IRunningObjectTable t);
    [DllImport("ole32.dll")] static extern int CreateBindCtx(int r, out IBindCtx c);
    public static void Salvar(IntPtr h, string arquivo) { R r; GetWindowRect(h, out r); if (r.c <= r.a) return; using (var b = new Bitmap(r.c - r.a, r.d - r.b)) { using (var g = Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); PrintWindow(h, dc, 2); g.ReleaseHdc(dc); } b.Save(arquivo); } }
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
$vs = $null; $visita = $null
try {
    Invoke-Instalador "/quiet /rootSuffix:$sufixo `"$vsix`""
    [IO.File]::WriteAllText($escolhas, (@{ $site = 'ASPDEBUG_TESTE' } | ConvertTo-Json))
    & "$env:windir\System32\inetsrv\appcmd.exe" start apppool /apppool.name:ASPDEBUG_TESTE | Out-Null
    # Sem processo no ar, a primeira visita só serviria para o adaptador conectar.
    & curl.exe -s -m 95 http://127.0.0.1:8099/simples.asp | Out-Null
    $vs = Start-Process (Join-Path $ide 'devenv.exe') -ArgumentList "/rootsuffix $sufixo /nosplash `"$site\incluir.asp`"" -PassThru
    $fim = (Get-Date).AddSeconds(100); $dte = $null
    while (-not $dte -and (Get-Date) -lt $fim) { Start-Sleep 1; $dte = [Vs]::Achar($vs.Id) }
    if (-not $dte) { Save-Imagem 'erro'; throw 'o VS não ficou pronto' }
    "VS $(Invoke-Vs { $dte.Version } 60)"
    Invoke-Vs { [void]$dte.ItemOperations.OpenFile("$site\incluir.asp") } 60
    foreach ($nome in 'Depurar', 'EscolherSite', 'LiberarPagina', 'DesligarNoSite') { "comando ${nome}: $(Invoke-Vs { $dte.Commands.Item("Debug.AspClassico$nome").IsAvailable } 5)" }
    $submenu = Invoke-Vs { $dte.CommandBars.Item('MenuBar').Controls.Item('Debug').Controls | Where-Object { $_.Caption -eq 'ASP clássico' } }
    if (-not $submenu -or -not $submenu.Visible) { throw 'o submenu ASP clássico não aparece no menu Debug' }
    'submenu visível no menu Debug'
    Invoke-Vs { $dte.ActiveDocument.Selection.GotoLine(7) }
    Invoke-Vs { $dte.ExecuteCommand('Debug.ToggleBreakpoint') }
    Invoke-Vs { $dte.ExecuteCommand('Debug.AspClassicoDepurar') }
    $fim = (Get-Date).AddSeconds(25)
    while ((Invoke-Vs { $dte.Debugger.CurrentMode }) -eq 1 -and (Get-Date) -lt $fim) { Start-Sleep -Milliseconds 400 }
    "modo após Depurar: $(Invoke-Vs { $dte.Debugger.CurrentMode }) (3 = executando)"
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
    Invoke-Vs { $dte.ExecuteCommand('Debug.StopDebugging') }
    if ($visita.WaitForExit(8000)) { "página ao encerrar: $([IO.File]::ReadAllText("$saida\resposta.txt"))" } else { 'página ao encerrar: PRESA' }
}
catch { "ERRO: $($_.Exception.Message) (linha $($_.InvocationInfo.ScriptLineNumber))"; try { Save-Imagem 'erro' } catch { 'sem imagem' } }
finally {
    if ($null -ne $original) { [IO.File]::WriteAllText($escolhas, $original) } elseif (Test-Path $escolhas) { Remove-Item $escolhas }
    if ($vs) {
        try { Invoke-Vs { @($dte.Debugger.Breakpoints) | ForEach-Object { $_.Delete() } } 4; Invoke-Vs { $dte.Quit() } 5 } catch { "Fechar: $($_.Exception.Message)" }
        if (-not $vs.WaitForExit(10000)) { Stop-Process -Id $vs.Id -Force; 'VS de teste encerrado à força' }
    }
    Stop-Transcript | Out-Null
}
