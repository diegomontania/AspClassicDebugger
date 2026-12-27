using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using AspDepurador.Nucleo;

namespace AspDepurador.Windows;

internal sealed class ParadaAsp : IParadaAsp
{
    // BREAKRESUMEACTION
    private const int AcaoContinuar = 1;
    private const int AcaoEntrar = 2;
    private const int AcaoAvancar = 3;
    private const int AcaoSair = 4;
    private const int AcaoIgnorar = 5;

    // ERRORRESUMEACTION
    private const int ErroDevolverAoScript = 1;

    private readonly IRemoteDebugApplication _aplicacao;
    private readonly IRemoteDebugApplicationThread _thread;
    private readonly ArvoreDeDocumentos _documentos;
    private readonly Lazy<string?> _descricaoDoErro;

    public ParadaAsp(IRemoteDebugApplication aplicacao, IRemoteDebugApplicationThread thread, int motivo, object? erro, ArvoreDeDocumentos documentos)
    {
        _aplicacao = aplicacao;
        _thread = thread;
        Motivo = TraduzirMotivo(motivo);
        _documentos = documentos;
        _descricaoDoErro = new Lazy<string?>(() => LerDescricao(erro));
    }

    public MotivoDaParada Motivo { get; }
    public bool FoiRetomada { get; private set; }
    public string? DescricaoDoErro => _descricaoDoErro.Value;

    public IReadOnlyList<IQuadroAsp> ListarQuadros()
    {
        var quadros = new List<IQuadroAsp>();
        if (_thread.EnumStackFrames(out IEnumDebugStackFrames? lista) < 0 || lista == null)
        {
            return quadros;
        }

        while (lista.Next(1, out DescritorDeQuadro item, out uint obtidos) == 0 && obtidos == 1)
        {
            quadros.Add(new QuadroAsp(item.Quadro, _documentos));
        }

        return quadros;
    }

    public void Retomar(AcaoDeRetomada acao)
    {
        FoiRetomada = true;
        int resultado;
        if (Motivo == MotivoDaParada.Erro)
        {
            resultado = SeguirSemDepurador(_aplicacao, _thread);
        }
        else
        {
            resultado = _aplicacao.ResumeFromBreakPoint(_thread, TraduzirAcao(acao), ErroDevolverAoScript);
        }

        if (resultado < 0)
        {
            FoiRetomada = false;
            throw new DepuracaoException(Textos.RetomadaRecusada($"0x{resultado:X8}"));
        }
    }

    /// <summary>
    /// Serve para qualquer parada, inclusive quando não se sabe o motivo dela. Em um erro, só "ignorar" deixa o ASP mostrá-lo:
    /// "continuar" responde 200 com a página pela metade, e repetir a instrução (0) entraria em laço infinito.
    /// </summary>
    internal static int SeguirSemDepurador(IRemoteDebugApplication aplicacao, IRemoteDebugApplicationThread thread) =>
        aplicacao.ResumeFromBreakPoint(thread, AcaoIgnorar, ErroDevolverAoScript);

    private static string? LerDescricao(object? erro)
    {
        try
        {
            if (erro is IErroDoScript detalhes && detalhes.GetExceptionInfo(out System.Runtime.InteropServices.ComTypes.EXCEPINFO info) >= 0)
            {
                return info.bstrDescription?.Trim();
            }
        }
        catch (Exception falha) when (falha is COMException || falha is InvalidCastException)
        {
            // A linha do erro já basta: a parada não pode falhar por falta da descrição.
        }

        return null;
    }

    private static int TraduzirAcao(AcaoDeRetomada acao)
    {
        switch (acao)
        {
            case AcaoDeRetomada.Entrar:
                return AcaoEntrar;
            case AcaoDeRetomada.Avancar:
                return AcaoAvancar;
            case AcaoDeRetomada.Sair:
                return AcaoSair;
            default:
                return AcaoContinuar;
        }
    }

    /// <summary>Valores de BREAKREASON, no activdbg.idl.</summary>
    private static MotivoDaParada TraduzirMotivo(int motivo)
    {
        switch (motivo)
        {
            case 0:
                return MotivoDaParada.Passo;
            case 2:
            case 5:
                return MotivoDaParada.Pausa;
            case 6:
            case 7:
                return MotivoDaParada.Erro;
            default:
                return MotivoDaParada.Breakpoint;
        }
    }
}

internal sealed class QuadroAsp : IQuadroAsp
{
    private const uint EhExpressao = 0x1;
    private const uint BaseDecimal = 10;

    private readonly IDebugStackFrame _quadro;

    public QuadroAsp(IDebugStackFrame quadro, ArvoreDeDocumentos documentos)
    {
        _quadro = quadro;
        quadro.GetDescriptionString(1, out string? descricao);
        Descricao = descricao ?? string.Empty;
        if (quadro.GetCodeContext(out IDebugCodeContext? codigo) < 0
            || codigo == null
            || codigo.GetDocumentContext(out IDebugDocumentContext? contexto) < 0
            || contexto == null
            || contexto.GetDocument(out object? objeto) < 0
            || !(objeto is IDebugDocumentText texto))
        {
            return;
        }

        var documento = new DocumentoAsp(texto);
        (Linha, Tamanho) = documento.Localizar(contexto);
        Documento = documentos.Associar(documento);
    }

    public string Descricao { get; }
    public IDocumentoAsp? Documento { get; }
    public int Linha { get; }
    public int Tamanho { get; }

    public IReadOnlyList<IVariavelAsp> ListarVariaveis()
    {
        if (_quadro.GetDebugProperty(out IDebugProperty? propriedade) < 0 || propriedade == null)
        {
            return Array.Empty<IVariavelAsp>();
        }

        return VariavelAsp.ListarMembrosDe(propriedade);
    }

    public IVariavelAsp Avaliar(string expressao, TimeSpan limite)
    {
        if (!(_quadro is IDebugExpressionContext contexto)
            || contexto.ParseLanguageText(expressao, BaseDecimal, string.Empty, EhExpressao, out IDebugExpression? avaliacao) < 0
            || avaliacao == null)
        {
            throw new DepuracaoException(Textos.ExpressaoInvalida);
        }

        int inicio = avaliacao.Start(IntPtr.Zero);
        if (inicio < 0)
        {
            throw new DepuracaoException(Textos.ExpressaoFalhou($"0x{inicio:X8}"));
        }

        var relogio = Stopwatch.StartNew();
        while (avaliacao.QueryIsComplete() != 0)
        {
            if (relogio.Elapsed > limite)
            {
                avaliacao.Abort();
                throw new DepuracaoException(Textos.ExpressaoDemorou);
            }

            Thread.Sleep(10);
        }

        if (avaliacao.GetResultAsDebugProperty(out int _, out IDebugProperty? valor) < 0 || valor == null)
        {
            throw new DepuracaoException(Textos.ExpressaoSemValor);
        }

        return VariavelAsp.Criar(valor);
    }
}
