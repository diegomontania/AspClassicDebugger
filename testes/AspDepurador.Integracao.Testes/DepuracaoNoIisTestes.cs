using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AspDepurador.Nucleo.Testes;
using Newtonsoft.Json.Linq;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace AspDepurador.Integracao.Testes;

/// <summary>
/// O adaptador de verdade contra o site ASPDEBUG_TESTE. Exige administrador e o ambiente de scripts/criar-ambiente-teste.ps1.
/// </summary>
public sealed class DepuracaoNoIisTestes : IDisposable
{
    private const string Site = "ASPDEBUG_TESTE";
    private const string Endereco = "http://127.0.0.1:8099/";
    private const string Pasta = @"C:\ProgramData\AspClassicDebugger\site\";

    /// <summary>O adaptador herda o idioma, e estes testes conferem os textos em português.</summary>
    static DepuracaoNoIisTestes() => Environment.SetEnvironmentVariable("ASPCLASSICDEBUGGER_LANG", "pt");

    private readonly string _pagina = "visita" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".asp";
    private Process? _adaptador;
    private VisualStudioFalso? _vs;

    public void Dispose()
    {
        _vs?.Dispose();
        if (_adaptador != null && !_adaptador.WaitForExit(5000))
        {
            _adaptador.Kill();
        }

        File.Delete(Pasta + _pagina);
    }

    [Fact]
    public void Deve_PararNaPrimeiraVisita_E_AndarPeloInclude()
    {
        Gravar("<!--#include file=\"comum.inc\"-->", "<%", "Dim contador", "contador = 41", "contador = Somar(contador)", "Response.Write \"contador=\" & contador", "%>");
        Conectar(_pagina, 5);
        Task<string> resposta = Visitar(_pagina);

        JToken quadro = EsperarParada("breakpoint", _pagina, 5);
        Assert.Equal("41", ObterVariavel(quadro, "contador"));
        Assert.Equal("42", (string?)_vs!.PedirComSucesso("evaluate", new { expression = "contador + 1", frameId = (int)quadro["id"]! })["result"]);
        JObject erro = _vs.Pedir("evaluate", new { expression = "1 +", frameId = (int)quadro["id"]! });
        Assert.False((bool)erro["success"]!, "erro de sintaxe veio como valor: " + erro);

        _vs.PedirComSucesso("stepIn");
        quadro = EsperarParada("step", "comum.inc", 5);
        Assert.Equal("41", ObterVariavel(quadro, "valor"));
        _vs.PedirComSucesso("next");
        EsperarParada("step", "comum.inc", 6);
        _vs.PedirComSucesso("stepOut");
        EsperarParada("step", _pagina, 6);
        _vs.PedirComSucesso("continue");
        Assert.Equal("contador=42", Resultado(resposta));
    }

    [Fact]
    public void Deve_PararNoArquivoCerto_Quando_IncludesTemOMesmoNome()
    {
        File.SetLastWriteTime(Pasta + @"sub\dupla.asp", DateTime.Now);
        Conectar(@"lib\comum.inc", 5);
        Task<string> resposta = Visitar("sub/dupla.asp");

        EsperarParada("breakpoint", @"lib\comum.inc", 5);
        _vs!.PedirComSucesso("continue");
        Assert.Equal("total=4", Resultado(resposta));
    }

    [Fact]
    public void Deve_ManterBreakpoint_Quando_PaginaEhEditadaDuranteASessao()
    {
        Gravar("<%", "x = 1", "x = 2", "Response.Write x", "%>");
        Conectar(_pagina, 3);
        Task<string> resposta = Visitar(_pagina);
        EsperarParada("breakpoint", _pagina, 3);
        _vs!.PedirComSucesso("continue");
        Assert.Equal("2", Resultado(resposta));

        Gravar("<%", "' nova", "x = 1", "x = 3", "Response.Write x", "%>");
        File.SetLastWriteTime(Pasta + _pagina, DateTime.Now.AddSeconds(3));
        DefinirBreakpoints(_pagina, 4);
        Thread.Sleep(1200);
        resposta = Visitar(_pagina);
        EsperarParada("breakpoint", _pagina, 4);
        _vs.PedirComSucesso("continue");
        Assert.Equal("3", Resultado(resposta));
    }

    [Fact]
    public void Deve_PararNoErroNaoTratado_E_MostrarOErroNaPagina_Quando_ScriptFalha()
    {
        Gravar("<%", "On Error Resume Next", "y = 1 / 0", "Response.Write \"tratado=\" & Err.Number", "On Error Goto 0", "naoExiste.Metodo", "Response.Write \"nao chega\"", "%>");
        Conectar(_pagina, 100);

        // Sem depurador conectado, esta página abriria a janela do Just-In-Time Debugger e ficaria presa nela.
        Task<string> resposta = Visitar(_pagina);

        // Parar na linha 6 prova que o erro tratado da linha 3 não parou.
        JToken quadro = EsperarParada("exception", _pagina, 6);
        Assert.Contains("Object required", (string?)_vs!.PedirComSucesso("exceptionInfo", new { threadId = 1 })["description"]);
        Assert.Equal("Empty", ObterVariavel(quadro, "naoExiste"));
        _vs.PedirComSucesso("continue");

        string pagina = Resultado(resposta);
        Assert.Contains("tratado=11", pagina);
        Assert.Contains("Object required", pagina);
        Assert.DoesNotContain("nao chega", pagina);
        Assert.False(_vs.RecebeuEvento("stopped"));
    }

    [Fact]
    public void Deve_MostrarOErroNaPagina_Quando_DepuracaoEncerraNoErro()
    {
        Gravar("<%", "naoExiste.Metodo", "%>");
        Conectar(_pagina, 100);
        Task<string> resposta = Visitar(_pagina);
        EsperarParada("exception", _pagina, 2);

        _vs!.PedirComSucesso("disconnect");

        Assert.Contains("Object required", Resultado(resposta));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Deve_MostrarOErroNaPagina_Quando_AdaptadorMorreNoErro(bool usuarioPedeALiberacao)
    {
        Gravar("<%", "naoExiste.Metodo", "Response.Write \"nao chega\"", "%>");
        Conectar(_pagina, 100);
        Task<string> presa = Visitar(_pagina);
        EsperarParada("exception", _pagina, 2);
        _adaptador!.Kill();
        _adaptador.WaitForExit();
        Assert.False(Terminou(presa, 1000), "a página deveria estar presa");

        if (usuarioPedeALiberacao)
        {
            Assert.Equal("1", ExecutarComando("--liberar " + Site).Trim());
        }
        else
        {
            Conectar(_pagina, 100);
        }

        string pagina = Resultado(presa);
        Assert.Contains("Object required", pagina);
        Assert.DoesNotContain("nao chega", pagina);
    }

    [Fact]
    public void Deve_ResponderComErro_Quando_PaginaTemErroDeSintaxe()
    {
        Gravar("<%", "If x Then", "Response.Write 1", "%>");
        Conectar(_pagina, 100);

        Assert.Contains("500", Resultado(Visitar(_pagina)));
    }

    [Fact]
    public void Deve_ContinuarNoBreakpoint_Quando_ExpressaoDaWatchFalha()
    {
        Gravar("<%", "x = 1", "Response.Write \"fim\"", "%>");
        Conectar(_pagina, 2);
        Task<string> resposta = Visitar(_pagina);
        JToken quadro = EsperarParada("breakpoint", _pagina, 2);

        Assert.False((bool)_vs!.Pedir("evaluate", new { expression = "naoExiste.Metodo", frameId = (int)quadro["id"]! })["success"]!);
        _vs.PedirComSucesso("continue");

        Assert.Equal("fim", Resultado(resposta));
        Assert.False(_vs.RecebeuEvento("stopped"));
    }

    [Fact]
    public void Deve_TerminarAPagina_Quando_DepuracaoEncerraNaParada()
    {
        Gravar("<%", "x = 1", "Response.Write \"fim\"", "%>");
        Conectar(_pagina, 2);
        Task<string> resposta = Visitar(_pagina);
        EsperarParada("breakpoint", _pagina, 2);

        _vs!.PedirComSucesso("disconnect", new { terminateDebuggee = true });

        Assert.Equal("fim", Resultado(resposta));
        Assert.True(_adaptador!.WaitForExit(5000));
        Assert.Equal("fim", Resultado(Visitar(_pagina)));
    }

    [Fact]
    public void Deve_LiberarPaginaPresa_Quando_AdaptadorAnteriorFoiMorto()
    {
        Gravar("<%", "x = 1", "Response.Write \"fim\"", "%>");
        Conectar(_pagina, 2);
        Task<string> presa = Visitar(_pagina);
        EsperarParada("breakpoint", _pagina, 2);
        _adaptador!.Kill();
        _adaptador.WaitForExit();
        Assert.False(Terminou(presa, 1000), "a página deveria estar presa");

        Conectar(_pagina, 2);

        Assert.Equal("fim", Resultado(presa));
        Task<string> resposta = Visitar(_pagina);
        EsperarParada("breakpoint", _pagina, 2);
        _vs!.PedirComSucesso("continue");
        Assert.Equal("fim", Resultado(resposta));
    }

    [Fact]
    public void Deve_LiberarPaginaPresa_Quando_UsuarioPede()
    {
        Gravar("<%", "x = 1", "Response.Write \"fim\"", "%>");
        Conectar(_pagina, 2);
        Task<string> presa = Visitar(_pagina);
        EsperarParada("breakpoint", _pagina, 2);
        _adaptador!.Kill();
        _adaptador.WaitForExit();

        Assert.Equal("1", ExecutarComando("--liberar " + Site).Trim());

        Assert.Equal("fim", Resultado(presa));
        Assert.Equal("fim", Resultado(Visitar(_pagina)));
    }

    [Fact]
    public void Deve_RecusarSegundaSessao_Quando_OutraEstaConectada()
    {
        Gravar("<%", "x = 1", "Response.Write \"fim\"", "%>");
        Conectar(_pagina, 2);
        using Process segundo = IniciarAdaptador();
        using (var outroVs = new VisualStudioFalso(segundo))
        {
            outroVs.PedirComSucesso("initialize");
            outroVs.PedirComSucesso("launch", new { site = Site });
            outroVs.PedirComSucesso("configurationDone");
            outroVs.EsperarEvento("output", corpo => ((string?)corpo["output"])!.Contains("Outro depurador"));
            outroVs.EsperarEvento("terminated");
        }

        Task<string> resposta = Visitar(_pagina);
        EsperarParada("breakpoint", _pagina, 2);
        _vs!.PedirComSucesso("continue");
        Assert.Equal("fim", Resultado(resposta));
    }

    [Fact]
    public void Deve_Reconectar_Quando_PoolEhReciclado()
    {
        Gravar("<%", "x = 1", "Response.Write \"fim\"", "%>");
        Conectar(_pagina, 2);

        ExecutarAppCmd("recycle apppool /apppool.name:" + Site);
        _vs!.EsperarEvento("output", corpo => ((string?)corpo["output"])!.Contains("saiu do ar"), 12000);
        Terminou(Visitar("simples.asp"), 8000);
        try
        {
            _vs.EsperarEvento("output", corpo => ((string?)corpo["output"])!.Contains("Conectado"), 12000);
        }
        catch (TimeoutException erro)
        {
            throw new TimeoutException(erro.Message + Environment.NewLine + LerLog());
        }

        Task<string> resposta = Visitar(_pagina);
        EsperarParada("breakpoint", _pagina, 2);
        _vs.PedirComSucesso("continue");
        Assert.Equal("fim", Resultado(resposta));
    }

    [Fact]
    public void Deve_ConcluirAPagina_Quando_ParadaPassaDoTempoLimiteDoScript()
    {
        Gravar("<%", "Server.ScriptTimeout = 3", "x = 1", "Response.Write \"fim\"", "%>");
        Conectar(_pagina, 3);
        Task<string> resposta = Visitar(_pagina);
        EsperarParada("breakpoint", _pagina, 3);
        Thread.Sleep(8000);
        _vs!.PedirComSucesso("continue");
        Assert.Equal("fim", Resultado(resposta));
    }

    [Fact]
    public void Deve_ListarSites_Quando_PluginPede()
    {
        JToken site = JArray.Parse(ExecutarComando("--listar-sites")).Single(item => (string?)item["nome"] == Site);
        Assert.True((bool)site["depuracao"]!);
    }

    [Fact]
    public void Deve_AtenderProximaVisita_Quando_EncerraComPausaPendente()
    {
        Gravar("<%", "x = 1", "Response.Write \"fim\"", "%>");
        Conectar(_pagina, 100);
        _vs!.PedirComSucesso("pause");

        _vs.PedirComSucesso("disconnect");

        Assert.Equal("fim", Resultado(Visitar(_pagina)));
    }

    [Fact]
    public void Deve_TerminarAsDuasPaginas_Quando_EncerraComOutraEsperando()
    {
        Gravar("<%", "x = 1", "Response.Write \"fim\"", "%>");
        Conectar(_pagina, 2);
        Task<string> primeira = Visitar(_pagina);
        EsperarParada("breakpoint", _pagina, 2);
        Task<string> segunda = Visitar(_pagina);
        Task<string> outra = Visitar("incluir.asp");
        Assert.False(Terminou(segunda, 500), "a segunda página deveria esperar");

        _vs!.PedirComSucesso("disconnect");

        Assert.Equal("fim", Resultado(primeira));
        Assert.Equal("fim", Resultado(segunda));
        Assert.Equal("contador=42", Resultado(outra));
        Assert.Equal("fim", Resultado(Visitar(_pagina)));
    }

    [Fact]
    public void Deve_ContinuarRespondendo_Quando_BreakpointsMudamEnquantoPaginasCarregam()
    {
        Conectar(_pagina, 100);
        for (int volta = 0; volta < 15; volta++)
        {
            // Mudar o conteúdo faz o ASP descartar o documento e carregar outro.
            Gravar("<%", "x = " + volta, "Response.Write x", "%>");
            File.SetLastWriteTime(Pasta + _pagina, DateTime.Now.AddSeconds(volta));
            Task<string> visita = Visitar(_pagina);
            DefinirBreakpoints(_pagina, 90 + volta);
            DefinirBreakpoints("comum.inc", 90 + volta);
            Resultado(visita);
        }
    }

    [Fact]
    public void Deve_LerOsAcentos_Quando_SiteTemNomeAcentuado()
    {
        const string Acentuado = "ASPDEBUG_ação";
        ExecutarAppCmd($"add site /name:\"{Acentuado}\" /bindings:http/127.0.0.1:8098: /physicalPath:\"{Pasta.TrimEnd('\\')}\" /serverAutoStart:false");
        try
        {
            Assert.Contains(JArray.Parse(ExecutarComando("--listar-sites")), item => (string?)item["nome"] == Acentuado);
        }
        finally
        {
            ExecutarAppCmd($"delete site \"{Acentuado}\"");
        }
    }

    private void Conectar(string arquivo, int linha)
    {
        // O site precisa estar no ar para a conexão ser imediata.
        Terminou(Visitar("simples.asp"), 1500);
        _adaptador = IniciarAdaptador();
        _vs = new VisualStudioFalso(_adaptador);
        _vs.PedirComSucesso("initialize");
        _vs.PedirComSucesso("launch", new { site = Site });
        DefinirBreakpoints(arquivo, linha);
        _vs.PedirComSucesso("configurationDone");
        _vs.EsperarEvento("output", corpo => ((string?)corpo["output"])!.Contains("Conectado"));
    }

    private void DefinirBreakpoints(string arquivo, int linha) =>
        _vs!.PedirComSucesso("setBreakpoints", new { source = new { path = Pasta + arquivo }, breakpoints = new[] { new { line = linha } } });

    private JToken EsperarParada(string motivo, string arquivo, int linha)
    {
        Assert.Equal(motivo, (string?)_vs!.EsperarEvento("stopped")["reason"]);
        JToken quadro = _vs.PedirComSucesso("stackTrace", new { threadId = 1 })["stackFrames"]![0]!;
        Assert.True(quadro["source"] != null, "parada sem arquivo: " + quadro + Environment.NewLine + LerLog());
        Assert.Equal((Pasta + arquivo, linha), ((string?)quadro["source"]!["path"], (int)quadro["line"]!));
        return quadro;
    }

    private string? ObterVariavel(JToken quadro, string nome)
    {
        JToken locais = _vs!.PedirComSucesso("scopes", new { frameId = (int)quadro["id"]! })["scopes"]![0]!;
        JToken variaveis = _vs.PedirComSucesso("variables", new { variablesReference = (int)locais["variablesReference"]! })["variables"]!;
        return (string?)variaveis.Single(variavel => (string?)variavel["name"] == nome)["value"];
    }

    private static string LerLog()
    {
        string arquivo = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"AspClassicDebugger\adaptador.log");
        using var leitor = new StreamReader(new FileStream(arquivo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
        return leitor.ReadToEnd();
    }

    private void Gravar(params string[] linhas) => File.WriteAllLines(Pasta + _pagina, linhas, Encoding.GetEncoding(1252));

    private static Process IniciarAdaptador(string argumentos = "")
    {
        string arquivo = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "AspDepurador.Adaptador.exe");
        return Process.Start(new ProcessStartInfo(arquivo, argumentos) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8 })!;
    }

    private static void ExecutarAppCmd(string argumentos)
    {
        string arquivo = Path.Combine(Environment.SystemDirectory, @"inetsrv\appcmd.exe");
        using Process processo = Process.Start(new ProcessStartInfo(arquivo, argumentos) { UseShellExecute = false, CreateNoWindow = true })!;
        processo.WaitForExit();
        Assert.Equal(0, processo.ExitCode);
    }

    private static string ExecutarComando(string argumentos)
    {
        using Process processo = IniciarAdaptador(argumentos);
        string saida = processo.StandardOutput.ReadToEnd();
        string erro = processo.StandardError.ReadToEnd();
        processo.WaitForExit();
        Assert.True(processo.ExitCode == 0, erro);
        return saida;
    }

    private static Task<string> Visitar(string pagina) => Task.Run(() =>
    {
        var pedido = (HttpWebRequest)WebRequest.Create(Endereco + pagina);
        pedido.Proxy = null;
        pedido.KeepAlive = false;
        pedido.Timeout = 20000;
        try
        {
            return Ler(pedido.GetResponse());
        }
        catch (WebException erro) when (erro.Response != null)
        {
            return $"{(int)((HttpWebResponse)erro.Response).StatusCode} {Ler(erro.Response)}";
        }
    });

    private static string Ler(WebResponse resposta)
    {
        using var leitor = new StreamReader(resposta.GetResponseStream()!, Encoding.GetEncoding(1252));
        return leitor.ReadToEnd().Trim();
    }

    private static bool Terminou(Task<string> visita, int limiteEmMs) => visita.Wait(limiteEmMs);

    private static string Resultado(Task<string> visita)
    {
        Assert.True(Terminou(visita, 10000), "a página não terminou");
        return visita.Result;
    }
}
