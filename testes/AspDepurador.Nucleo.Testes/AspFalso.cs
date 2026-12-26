using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Threading;

namespace AspDepurador.Nucleo.Testes;

/// <summary>Documento que o ASP falso publica. Guarda as linhas em que um breakpoint foi marcado.</summary>
internal sealed class DocumentoFalso : IDocumentoAsp
{
    private readonly string _conteudo;
    private readonly int _totalDeLinhas;

    public DocumentoFalso(string nome, string? url, IDocumentoAsp? pai = null, string conteudo = "", int totalDeLinhas = 1000)
    {
        Nome = nome;
        Url = url;
        Pai = pai;
        _conteudo = conteudo;
        _totalDeLinhas = totalDeLinhas;
    }

    public string Nome { get; }
    public string? Url { get; }
    public IDocumentoAsp? Pai { get; }
    public HashSet<int> LinhasMarcadas { get; } = new HashSet<int>();

    public string LerConteudo() => _conteudo;

    public bool MarcarBreakpoint(int linha)
    {
        if (linha > _totalDeLinhas)
        {
            return false;
        }

        LinhasMarcadas.Add(linha);
        return true;
    }

    public void DesmarcarBreakpoint(int linha) => LinhasMarcadas.Remove(linha);
}

internal sealed class VariavelFalsa : IVariavelAsp
{
    private readonly IReadOnlyList<IVariavelAsp> _membros;

    public VariavelFalsa(string nome, string valor, string tipo = "Integer", bool ehErro = false, params IVariavelAsp[] membros)
    {
        Nome = nome;
        Valor = valor;
        Tipo = tipo;
        EhErro = ehErro;
        _membros = membros;
    }

    public string Nome { get; }
    public string Valor { get; }
    public string Tipo { get; }
    public bool EhErro { get; }
    public bool PossuiMembros => _membros.Count > 0;

    public IReadOnlyList<IVariavelAsp> ListarMembros() => _membros;
}

internal sealed class QuadroFalso : IQuadroAsp
{
    public QuadroFalso(string descricao, IDocumentoAsp documento, int linha, params IVariavelAsp[] variaveis)
    {
        Descricao = descricao;
        Documento = documento;
        Linha = linha;
        Variaveis = variaveis;
    }

    public string Descricao { get; }
    public IDocumentoAsp? Documento { get; }
    public int Linha { get; }
    public int Tamanho => 9;
    public IReadOnlyList<IVariavelAsp> Variaveis { get; }
    public List<string> Avaliadas { get; } = new List<string>();
    public Func<string, IVariavelAsp> AoAvaliar { get; set; } = expressao => new VariavelFalsa(expressao, "\"ana\"", "String");

    public IReadOnlyList<IVariavelAsp> ListarVariaveis() => Variaveis;

    public IVariavelAsp Avaliar(string expressao, TimeSpan limite)
    {
        Avaliadas.Add(expressao);
        return AoAvaliar(expressao);
    }
}

internal sealed class ParadaFalsa : IParadaAsp
{
    private readonly AspFalso _asp;
    private readonly IReadOnlyList<IQuadroAsp> _quadros;

    public ParadaFalsa(AspFalso asp, MotivoDaParada motivo, params IQuadroAsp[] quadros)
    {
        _asp = asp;
        Motivo = motivo;
        _quadros = quadros;
    }

    public MotivoDaParada Motivo { get; }
    public string? DescricaoDoErro { get; set; }

    public IReadOnlyList<IQuadroAsp> ListarQuadros() => _quadros;

    public void Retomar(AcaoDeRetomada acao)
    {
        if (_asp.RetomadasRecusadas > 0)
        {
            _asp.RetomadasRecusadas--;
            throw new DepuracaoException("O ASP não retomou a página.");
        }

        _asp.Historico.Enqueue("retomar");
        _asp.Retomadas.Add(acao);
    }
}

/// <summary>Faz o papel do IIS com ASP: o teste publica documentos e paradas, e confere o que a sessão pediu.</summary>
internal sealed class AspFalso : IFabricaDeAlvos, IAlvoAsp, IConexaoAsp
{
    public AspFalso(string raiz)
    {
        Pastas = new[] { new PastaVirtual("/", raiz) };
    }

    public IReadOnlyList<PastaVirtual> Pastas { get; }
    public string? SitePreparado { get; private set; }
    public string? ErroAoPreparar { get; set; }
    public string? ErroAoConectar { get; set; }
    public volatile bool EstaNoAr = true;
    public ManualResetEventSlim ConsultaLiberada { get; } = new ManualResetEventSlim(true);

    public bool EstaAtiva
    {
        get
        {
            ConsultaLiberada.Wait();
            return EstaNoAr;
        }
    }

    /// <summary>Roda enquanto a sessão se desconecta, quando o ASP ainda pode mandar avisos.</summary>
    public Action? AoDesconectar { get; set; }

    /// <summary>Quantas das próximas retomadas o ASP recusa.</summary>
    public int RetomadasRecusadas { get; set; }

    public IOuvinteAsp? Ouvinte { get; private set; }
    public BlockingCollection<AcaoDeRetomada> Retomadas { get; } = new BlockingCollection<AcaoDeRetomada>();
    public ManualResetEventSlim Conectou { get; } = new ManualResetEventSlim();
    public ManualResetEventSlim Desconectou { get; } = new ManualResetEventSlim();
    public int Pausas { get; private set; }

    /// <summary>O que aconteceu, na ordem: serve para conferir a sequência do encerramento.</summary>
    public ConcurrentQueue<string> Historico { get; } = new ConcurrentQueue<string>();

    public IAlvoAsp Preparar(string site)
    {
        SitePreparado = site;
        if (ErroAoPreparar != null)
        {
            throw new DepuracaoException(ErroAoPreparar);
        }

        return this;
    }

    public IConexaoAsp? TentarConectar(IOuvinteAsp ouvinte)
    {
        if (ErroAoConectar != null)
        {
            throw new DepuracaoException(ErroAoConectar);
        }

        if (!EstaNoAr)
        {
            return null;
        }

        Ouvinte = ouvinte;
        Conectou.Set();
        return this;
    }

    public void Pausar() => Pausas++;

    public void Dispose()
    {
        Historico.Enqueue("desconectar");
        AoDesconectar?.Invoke();
        Conectou.Reset();
        Desconectou.Set();
    }
}
