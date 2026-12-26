using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Xunit;

namespace AspDepurador.Nucleo.Testes;

public sealed class SessaoDapTestes : IDisposable
{
    private const string Raiz = @"C:\site";
    private const string Pagina = @"C:\site\pagina.asp";
    private const string Include = @"C:\site\comum.inc";

    private readonly AspFalso _asp = new AspFalso(Raiz);
    private readonly VisualStudioFalso _vs;
    private readonly DocumentoFalso _pagina = new DocumentoFalso("pagina.asp", "http://h/pagina.asp", totalDeLinhas: 20);
    private readonly DocumentoFalso _include;

    public SessaoDapTestes()
    {
        _vs = new VisualStudioFalso(_asp);
        _include = new DocumentoFalso("comum.inc", "http://h/comum.inc", _pagina);
    }

    public void Dispose() => _vs.Dispose();

    [Fact]
    public void Deve_PararNaPrimeiraVisita_Quando_BreakpointFoiMarcadoAntes()
    {
        JObject breakpoint = Iniciar(Pagina, 5);
        Assert.False((bool)breakpoint["verified"]!);

        _asp.Ouvinte!.AoCarregarDocumento(_pagina);

        // Precisa estar marcado quando o aviso retorna: a página executa em seguida.
        Assert.Contains(5, _pagina.LinhasMarcadas);
        JObject mudanca = _vs.EsperarEvento("breakpoint");
        Assert.True((bool)mudanca["breakpoint"]!["verified"]!);
        Assert.Equal((int)breakpoint["id"]!, (int)mudanca["breakpoint"]!["id"]!);

        Parar(MotivoDaParada.Breakpoint, Quadro(_pagina, 5));
        Assert.Equal("breakpoint", (string?)_vs.EsperarEvento("stopped")["reason"]);
        JToken quadro = _vs.PedirComSucesso("stackTrace", new { threadId = 1 })["stackFrames"]!.Single();
        Assert.Equal(5, (int)quadro["line"]!);
        Assert.Equal(10, (int)quadro["endColumn"]!);
        Assert.Equal(Pagina, (string?)quadro["source"]!["path"]);
    }

    [Fact]
    public void Deve_MarcarEmTodasAsPaginas_Quando_BreakpointEstaNoInclude()
    {
        Iniciar(@"c:\SITE\comum.inc", 3);
        var outra = new DocumentoFalso("comum.inc", "http://h/comum.inc", new DocumentoFalso("b.asp", "http://h/b.asp"));

        _asp.Ouvinte!.AoCarregarDocumento(_include);
        _asp.Ouvinte!.AoCarregarDocumento(outra);

        Assert.Contains(3, _include.LinhasMarcadas);
        Assert.Contains(3, outra.LinhasMarcadas);
    }

    [Fact]
    public void Deve_TrocarOsBreakpoints_Quando_MudamDuranteASessao()
    {
        Iniciar(Pagina, 5);
        _asp.Ouvinte!.AoCarregarDocumento(_pagina);

        JToken novos = _vs.PedirComSucesso("setBreakpoints", Breakpoints(Pagina, 7, 99))["breakpoints"]!;

        Assert.Equal(new[] { 7 }, _pagina.LinhasMarcadas);
        Assert.Equal(new[] { true, false }, novos.Select(b => (bool)b["verified"]!));
    }

    [Theory]
    [InlineData("continue", AcaoDeRetomada.Continuar)]
    [InlineData("next", AcaoDeRetomada.Avancar)]
    [InlineData("stepIn", AcaoDeRetomada.Entrar)]
    [InlineData("stepOut", AcaoDeRetomada.Sair)]
    public void Deve_RetomarComAAcaoCerta_Quando_UsuarioAndaNoCodigo(string comando, AcaoDeRetomada esperada)
    {
        Iniciar(Pagina, 5);
        Parar(MotivoDaParada.Passo, Quadro(_pagina, 5));
        Assert.Equal("step", (string?)_vs.EsperarEvento("stopped")["reason"]);

        _vs.PedirComSucesso(comando, new { threadId = 1 });

        Assert.True(_asp.Retomadas.TryTake(out AcaoDeRetomada acao, 3000));
        Assert.Equal(esperada, acao);
    }

    [Fact]
    public void Deve_SepararLocaisEGlobaisSemObjetosDoAsp_Quando_ParadoEmFuncao()
    {
        Iniciar(Pagina, 5);
        Parar(
            MotivoDaParada.Breakpoint,
            Quadro(_include, 3, new VariavelFalsa("valor", "41")),
            Quadro(_pagina, 5, new VariavelFalsa("Session", "{...}", "ISessionObject"), new VariavelFalsa("ScriptingNamespace", "{...}"), new VariavelFalsa("contador", "41")));
        _vs.EsperarEvento("stopped");
        JToken quadros = _vs.PedirComSucesso("stackTrace", new { threadId = 1 })["stackFrames"]!;

        JToken escopos = _vs.PedirComSucesso("scopes", new { frameId = (int)quadros[0]!["id"]! })["scopes"]!;

        Assert.Equal(new[] { "Locals", "Globais" }, escopos.Select(e => (string?)e["name"]));
        Assert.Equal(new[] { "valor" }, NomesDasVariaveis(escopos[0]!));
        Assert.Equal(new[] { "contador" }, NomesDasVariaveis(escopos[1]!));
        JToken daPagina = _vs.PedirComSucesso("scopes", new { frameId = (int)quadros[1]!["id"]! })["scopes"]!;
        Assert.Equal(new[] { "Locals" }, daPagina.Select(e => (string?)e["name"]));
        Assert.Equal(new[] { "contador" }, NomesDasVariaveis(daPagina[0]!));
    }

    [Fact]
    public void Deve_AbrirOsMembros_Quando_VariavelEhObjeto()
    {
        Iniciar(Pagina, 5);
        int quadro = PararEObterQuadro(Quadro(_pagina, 5, new VariavelFalsa("lista", "{...}", "Array", false, new VariavelFalsa("(0)", "7"))));
        JToken escopo = _vs.PedirComSucesso("scopes", new { frameId = quadro })["scopes"]![0]!;

        JToken lista = _vs.PedirComSucesso("variables", new { variablesReference = (int)escopo["variablesReference"]! })["variables"]![0]!;

        Assert.Equal(new[] { "(0)" }, NomesDasVariaveis(lista));
    }

    [Fact]
    public void Deve_AvaliarExpressao_Quando_DigitadaNaWatch()
    {
        Iniciar(Pagina, 5);
        QuadroFalso quadro = Quadro(_pagina, 5);
        int id = PararEObterQuadro(quadro);

        JObject corpo = _vs.PedirComSucesso("evaluate", new { expression = "Session(\"usuario\")", frameId = id, context = "watch" });

        Assert.Equal("\"ana\"", (string?)corpo["result"]);
        Assert.Equal(new[] { "Session(\"usuario\")" }, quadro.Avaliadas);
    }

    [Fact]
    public void Deve_ResponderComoErro_Quando_ExpressaoFalha()
    {
        Iniciar(Pagina, 5);
        QuadroFalso quadro = Quadro(_pagina, 5);
        quadro.AoAvaliar = expressao => new VariavelFalsa(expressao, "Syntax error", "", ehErro: true);
        int id = PararEObterQuadro(quadro);

        JObject resposta = _vs.Pedir("evaluate", new { expression = "1 +", frameId = id });

        Assert.False((bool)resposta["success"]!);
        Assert.Equal("Syntax error", (string?)resposta["message"]);
    }

    [Fact]
    public void Deve_NuncaExecutarCodigo_Quando_MousePassaSobreOTexto()
    {
        Iniciar(Pagina, 5);
        QuadroFalso quadro = Quadro(_pagina, 5, new VariavelFalsa("contador", "41"));
        int id = PararEObterQuadro(quadro);

        Assert.Equal("41", (string?)_vs.PedirComSucesso("evaluate", new { expression = "Contador", frameId = id, context = "hover" })["result"]);
        Assert.False((bool)_vs.Pedir("evaluate", new { expression = "GravarNoBanco", frameId = id, context = "hover" })["success"]!);
        Assert.Empty(quadro.Avaliadas);
    }

    [Fact]
    public void Deve_LiberarAPagina_Quando_UsuarioEncerraComPaginaParada()
    {
        Iniciar(Pagina, 5);
        _asp.Ouvinte!.AoCarregarDocumento(_pagina);
        Parar(MotivoDaParada.Breakpoint, Quadro(_pagina, 5));
        _vs.EsperarEvento("stopped");

        _vs.PedirComSucesso("disconnect", new { terminateDebuggee = true });

        ConferirEncerramento();
    }

    [Fact]
    public void Deve_LiberarAPagina_Quando_VisualStudioCai()
    {
        Iniciar(Pagina, 5);
        _asp.Ouvinte!.AoCarregarDocumento(_pagina);
        Parar(MotivoDaParada.Breakpoint, Quadro(_pagina, 5));
        _vs.EsperarEvento("stopped");

        _vs.CairSemAvisar();

        ConferirEncerramento();
    }

    [Theory]
    [InlineData("continue")]
    [InlineData("next")]
    [InlineData("stepIn")]
    public void Deve_PararNaLinhaEDepoisDeixarOErroAcontecer_Quando_ScriptFalha(string comando)
    {
        Iniciar(Pagina, 5);
        _asp.Ouvinte!.AoCarregarDocumento(_pagina);

        _asp.Ouvinte.AoParar(new ParadaFalsa(_asp, MotivoDaParada.Erro, Quadro(_pagina, 8, new VariavelFalsa("total", "3"))) { DescricaoDoErro = "Object required" });

        Assert.Equal("exception", (string?)_vs.EsperarEvento("stopped")["reason"]);
        JToken quadro = _vs.PedirComSucesso("stackTrace", new { threadId = 1 })["stackFrames"]![0]!;
        Assert.Equal(8, (int)quadro["line"]!);
        Assert.Contains("linha 8: Object required", (string?)_vs.PedirComSucesso("exceptionInfo", new { threadId = 1 })["description"]);
        Assert.Empty(_asp.Retomadas);
        Assert.DoesNotContain(_vs.Log.ToArray(), linha => linha.Contains("Object required"));

        _vs.PedirComSucesso(comando, new { threadId = 1 });

        Assert.True(_asp.Retomadas.TryTake(out AcaoDeRetomada acao, 3000));
        Assert.Equal(AcaoDeRetomada.SeguirComErro, acao);
    }

    [Fact]
    public void Deve_SeguirSemParar_Quando_ErroNaoTemArquivo()
    {
        Iniciar(Pagina, 5);

        Parar(MotivoDaParada.Erro);

        Assert.True(_asp.Retomadas.TryTake(out AcaoDeRetomada acao, 3000));
        Assert.Equal(AcaoDeRetomada.SeguirComErro, acao);
        Assert.False(_vs.RecebeuEvento("stopped"));
    }

    [Fact]
    public void Deve_RecusarDetalhesDoErro_Quando_ParadaEhDeBreakpoint()
    {
        PararNaPagina();

        Assert.False((bool)_vs.Pedir("exceptionInfo", new { threadId = 1 })["success"]!);
    }

    [Fact]
    public void Deve_ReconectarEMarcarDeNovo_Quando_PoolRecicla()
    {
        Iniciar(Pagina, 5);
        _asp.Ouvinte!.AoCarregarDocumento(_pagina);
        _vs.EsperarEvento("breakpoint");

        _asp.EstaNoAr = false;
        Assert.True(_asp.Desconectou.Wait(3000));
        Assert.False((bool)_vs.EsperarEvento("breakpoint")["breakpoint"]!["verified"]!);
        _asp.EstaNoAr = true;
        Assert.True(_asp.Conectou.Wait(3000));

        var nova = new DocumentoFalso("pagina.asp", "http://h/pagina.asp");
        _asp.Ouvinte!.AoCarregarDocumento(nova);
        Assert.Contains(5, nova.LinhasMarcadas);
    }

    [Fact]
    public void Deve_NaoMarcarNemPrender_Quando_AspAvisaDuranteOEncerramento()
    {
        Iniciar(Pagina, 5);
        _asp.AoDesconectar = () =>
        {
            _asp.Ouvinte!.AoCarregarDocumento(_pagina);
            Parar(MotivoDaParada.Breakpoint, Quadro(_pagina, 5));
        };

        _vs.PedirComSucesso("disconnect");

        ConferirFimDaSessao();
        Assert.Empty(_pagina.LinhasMarcadas);
        Assert.Single(_asp.Retomadas);
    }

    [Fact]
    public void Deve_LiberarAPagina_Quando_ConsultaAoIisNaoResponde()
    {
        PararNaPagina();
        _asp.ConsultaLiberada.Reset();
        System.Threading.Thread.Sleep(400);
        try
        {
            _vs.CairSemAvisar();
            Assert.True(_asp.Retomadas.TryTake(out _, 2000), "a página continuou presa");
        }
        finally
        {
            _asp.ConsultaLiberada.Set();
        }
    }

    [Fact]
    public void Deve_LiberarAPaginaESairDaParada_Quando_PoolReciclaComPaginaParada()
    {
        PararNaPagina();

        _asp.EstaNoAr = false;

        Assert.True(_asp.Retomadas.TryTake(out _, 3000), "a página continuou presa");
        _vs.EsperarEvento("continued");
        Assert.True(_asp.Desconectou.Wait(3000));
        Assert.Empty(_pagina.LinhasMarcadas);
    }

    [Fact]
    public void Deve_ContinuarParado_Quando_AspRecusaARetomada()
    {
        PararNaPagina();
        _asp.RetomadasRecusadas = 1;

        _vs.PedirComSucesso("continue");

        _vs.EsperarEvento("stopped");
        _vs.PedirComSucesso("continue");
        Assert.True(_asp.Retomadas.TryTake(out _, 3000));
    }

    [Fact]
    public void Deve_PausarDeNovo_Quando_PoolReciclouComPausaPendente()
    {
        Iniciar(Pagina, 5);
        _vs.EsperarEvento("output", corpo => ((string?)corpo["output"])!.Contains("Conectado"));
        _vs.PedirComSucesso("pause");
        _asp.EstaNoAr = false;
        Assert.True(_asp.Desconectou.Wait(3000));
        _asp.EstaNoAr = true;
        Assert.True(_asp.Conectou.Wait(3000));
        _vs.EsperarEvento("output", corpo => ((string?)corpo["output"])!.Contains("saiu do ar"));
        _vs.EsperarEvento("output", corpo => ((string?)corpo["output"])!.Contains("Conectado"));

        _vs.PedirComSucesso("pause");

        Assert.Equal(2, _asp.Pausas);
    }

    [Fact]
    public void Deve_RecusarOInicio_Quando_SiteNaoPodeSerDepurado()
    {
        _asp.ErroAoPreparar = "Abra o Visual Studio como administrador.";
        _vs.PedirComSucesso("initialize");

        JObject resposta = _vs.Pedir("launch", new { site = "MEU_SITE" });

        Assert.Equal("MEU_SITE", _asp.SitePreparado);
        Assert.False((bool)resposta["success"]!);
        Assert.Equal("Abra o Visual Studio como administrador.", (string?)resposta["message"]);
    }

    [Fact]
    public void Deve_EncerrarComAviso_Quando_OutroDepuradorEstaConectado()
    {
        _asp.ErroAoConectar = "Outro depurador já está conectado.";
        _vs.PedirComSucesso("initialize");
        _vs.PedirComSucesso("launch", new { site = "S" });
        _vs.PedirComSucesso("configurationDone");

        _vs.EsperarEvento("output", corpo => ((string?)corpo["output"])!.Contains("Outro depurador"));
        _vs.EsperarEvento("terminated");
    }

    [Fact]
    public void Deve_NaoGravarValores_Quando_RegistraNoLog()
    {
        Iniciar(Pagina, 5);
        QuadroFalso quadro = Quadro(_pagina, 5, new VariavelFalsa("senha", "\"segredo123\"", "String"));
        quadro.AoAvaliar = expressao => new VariavelFalsa(expressao, "\"segredo123\"", "String");
        int id = PararEObterQuadro(quadro);
        JToken escopo = _vs.PedirComSucesso("scopes", new { frameId = id })["scopes"]![0]!;
        _vs.PedirComSucesso("variables", new { variablesReference = (int)escopo["variablesReference"]! });
        _vs.PedirComSucesso("evaluate", new { expression = "senha & \"segredo123\"", frameId = id });

        lock (_vs.Log)
        {
            Assert.NotEmpty(_vs.Log);
            Assert.DoesNotContain(_vs.Log, linha => linha.Contains("segredo123"));
        }
    }

    private JObject Iniciar(string arquivo, int linha)
    {
        _vs.PedirComSucesso("initialize");
        _vs.PedirComSucesso("launch", new { site = "S" });
        _vs.EsperarEvento("initialized");
        JToken resposta = _vs.PedirComSucesso("setBreakpoints", Breakpoints(arquivo, linha))["breakpoints"]!;
        _vs.PedirComSucesso("configurationDone");
        Assert.True(_asp.Conectou.Wait(3000), "não conectou");
        return (JObject)resposta.Single();
    }

    private static object Breakpoints(string arquivo, params int[] linhas) =>
        new { source = new { path = arquivo }, breakpoints = linhas.Select(linha => new { line = linha }).ToArray() };

    private static QuadroFalso Quadro(IDocumentoAsp documento, int linha, params IVariavelAsp[] variaveis) =>
        new QuadroFalso("VBScript global code", documento, linha, variaveis);

    private void PararNaPagina()
    {
        Iniciar(Pagina, 5);
        _asp.Ouvinte!.AoCarregarDocumento(_pagina);
        Parar(MotivoDaParada.Breakpoint, Quadro(_pagina, 5));
        _vs.EsperarEvento("stopped");
    }

    private void Parar(MotivoDaParada motivo, params IQuadroAsp[] quadros) => _asp.Ouvinte!.AoParar(new ParadaFalsa(_asp, motivo, quadros));

    private int PararEObterQuadro(IQuadroAsp quadro)
    {
        Parar(MotivoDaParada.Breakpoint, quadro);
        _vs.EsperarEvento("stopped");
        return (int)_vs.PedirComSucesso("stackTrace", new { threadId = 1 })["stackFrames"]![0]!["id"]!;
    }

    private string?[] NomesDasVariaveis(JToken origem) =>
        _vs.PedirComSucesso("variables", new { variablesReference = (int)origem["variablesReference"]! })["variables"]!.Select(v => (string?)v["name"]).ToArray();

    private void ConferirEncerramento()
    {
        Assert.True(_asp.Desconectou.Wait(3000), "não desconectou");
        Assert.Equal(new[] { "retomar", "desconectar" }, _asp.Historico);
        Assert.Equal(AcaoDeRetomada.Continuar, _asp.Retomadas.Take());
        Assert.Empty(_pagina.LinhasMarcadas);
        ConferirFimDaSessao();
    }

    private void ConferirFimDaSessao() => Assert.True(_vs.Sessao.Wait(3000), "a sessão não terminou");
}
