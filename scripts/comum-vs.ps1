# Funções comuns dos scripts que controlam o VS 2026 por automação.
$ide = 'C:\Program Files\Microsoft Visual Studio\18\Community\Common7\IDE'
$appcmd = "$env:windir\System32\inetsrv\appcmd.exe"
$grupoDeComandos = '{8E41D7A5-92C6-4F3D-A1B8-6C0E5F9D3B27}'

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
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr depois, int x, int y, int l, int a, uint f);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int modo);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    public static void Posicionar(IntPtr h, int largura, int altura) { SetProcessDPIAware(); ShowWindow(h, 9); SetWindowPos(h, new IntPtr(-1), 40, 40, largura, altura, 0x40); }
    [StructLayout(LayoutKind.Sequential)] struct P { public int x, y; }
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(P p);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    public static void TrazerParaFrente(IntPtr h) { SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, 0x43); SetForegroundWindow(h); }
    delegate bool AoAchar(IntPtr h, IntPtr p);
    [DllImport("user32.dll")] static extern bool EnumWindows(AoAchar a, IntPtr p);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint f, int x, int y, int d, IntPtr e);
    public static void Clicar(int x, int y) { SetCursorPos(x, y); mouse_event(2, 0, 0, 0, IntPtr.Zero); mouse_event(4, 0, 0, 0, IntPtr.Zero); }
    // DTE.MainWindow.HWnd pode vir zerado, e MainWindowHandle do processo pode ser um aviso do Copilot.
    public static IntPtr MaiorJanela(int processo) {
        IntPtr maior = IntPtr.Zero; long area = 0;
        EnumWindows((h, p) => {
            int pid; GetWindowThreadProcessId(h, out pid); R r;
            if (pid == processo && IsWindowVisible(h) && GetWindowRect(h, out r)) { long a = (long)(r.c - r.a) * (r.d - r.b); if (a > area) { area = a; maior = h; } }
            return true;
        }, IntPtr.Zero);
        return maior;
    }
    public static void EsconderAvisos(IntPtr principal) {
        int dono; GetWindowThreadProcessId(principal, out dono);
        EnumWindows((h, p) => { int pid; GetWindowThreadProcessId(h, out pid); if (pid == dono && h != principal && IsWindowVisible(h)) ShowWindow(h, 0); return true; }, IntPtr.Zero);
    }
    public static bool EstaDescoberta(IntPtr h) {
        R r; GetWindowRect(h, out r); int dono, pid; GetWindowThreadProcessId(h, out dono);
        for (int x = r.a + 12; x < r.c - 12; x += 40) for (int y = r.b + 12; y < r.d - 12; y += 40) { GetWindowThreadProcessId(WindowFromPoint(new P { x = x, y = y }), out pid); if (pid != dono) return false; }
        return true;
    }
    public static void Fotografar(IntPtr h, string arquivo) { R r; GetWindowRect(h, out r); using (var b = new Bitmap(r.c - r.a, r.d - r.b)) { using (var g = Graphics.FromImage(b)) g.CopyFromScreen(r.a, r.b, 0, 0, b.Size); b.Save(arquivo); } }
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
function Start-Vs([string]$argumentos) {
    $processo = Start-Process (Join-Path $ide 'devenv.exe') -ArgumentList $argumentos -PassThru
    $fim = (Get-Date).AddSeconds(90); $automacao = $null
    while (-not $automacao -and (Get-Date) -lt $fim) { Start-Sleep -Milliseconds 700; $automacao = [Vs]::Achar($processo.Id) }
    if (-not $automacao) {
        $processo.Refresh()
        try { [Vs]::Fotografar($processo.MainWindowHandle, (Join-Path (Split-Path $PSScriptRoot) 'src\AspDepurador.Plugin\bin\vs-nao-abriu.png')) } catch { 'sem imagem' }
        Stop-Process -Id $processo.Id -Force; throw "o VS não ficou pronto: $($processo.MainWindowTitle)"
    }
    @{ Processo = $processo; Dte = $automacao }
}
function Stop-Vs($processo, $automacao) {
    try { Invoke-Vs { $automacao.Quit() } 5 } catch { "Fechar: $($_.Exception.Message)" }
    if (-not $processo.WaitForExit(10000)) { Stop-Process -Id $processo.Id -Force; 'VS de teste encerrado à força' }
}
