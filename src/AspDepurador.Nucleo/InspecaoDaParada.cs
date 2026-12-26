using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace AspDepurador.Nucleo;

internal sealed class EscopoDeVariaveis
{
    public EscopoDeVariaveis(string nome, int referencia, bool ehCaro)
    {
        Nome = nome;
        Referencia = referencia;
        EhCaro = ehCaro;
    }

    public string Nome { get; }
    public int Referencia { get; }
    public bool EhCaro { get; }
}

/// <summary>Pilha e variáveis de uma única parada. É descartada quando a página volta a andar.</summary>
internal sealed class InspecaoDaParada
{
    /// <summary>Precisa ser igual ao LocalsScopeName do Motor.pkgdef. O Visual Studio mostra o conteúdo, e não este nome.</summary>
    private const string EscopoLocais = "Locals";

    /// <summary>Só o código da página tem este membro: serve para distingui-lo de uma função.</summary>
    private const string MarcaDoCodigoDaPagina = "ScriptingNamespace";

    private static readonly HashSet<string> ObjetosDoAsp = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Response", "Request", "Server", "Session", "Application", "ObjectContext", MarcaDoCodigoDaPagina,
    };

    private static readonly Regex Identificador = new Regex(@"^[A-Za-z]\w*$");

    private readonly Dictionary<int, Func<IReadOnlyList<IVariavelAsp>>> _referencias = new Dictionary<int, Func<IReadOnlyList<IVariavelAsp>>>();
    private readonly Dictionary<int, IReadOnlyList<IVariavelAsp>> _variaveisPorQuadro = new Dictionary<int, IReadOnlyList<IVariavelAsp>>();
    private readonly int _primeiroId;
    private readonly IReadOnlyList<IQuadroAsp> _quadros;

    public InspecaoDaParada(IParadaAsp parada, int primeiroId)
    {
        Parada = parada;
        _primeiroId = primeiroId;
        _quadros = parada.ListarQuadros();
    }

    public IParadaAsp Parada { get; }

    /// <summary>Os números seguem de uma parada para a outra: um pedido atrasado não acerta o quadro errado.</summary>
    public int ProximoId => _primeiroId + _quadros.Count;

    public IReadOnlyList<KeyValuePair<int, IQuadroAsp>> ListarQuadros() =>
        _quadros.Select((quadro, indice) => new KeyValuePair<int, IQuadroAsp>(_primeiroId + indice, quadro)).ToList();

    public IQuadroAsp ObterQuadro(int id) => _quadros[ObterIndice(id)];

    public IReadOnlyList<EscopoDeVariaveis> ListarEscopos(int idDoQuadro)
    {
        int indice = ObterIndice(idDoQuadro);
        var escopos = new List<EscopoDeVariaveis>
        {
            new EscopoDeVariaveis(EscopoLocais, CriarReferencia(() => ListarSemObjetosDoAsp(indice)), false),
        };

        int daPagina = AcharCodigoDaPagina(indice);
        if (daPagina > indice)
        {
            escopos.Add(new EscopoDeVariaveis(Textos.Globais, CriarReferencia(() => ListarSemObjetosDoAsp(daPagina)), true));
        }

        return escopos;
    }

    public IReadOnlyList<IVariavelAsp> ListarVariaveis(int referencia)
    {
        if (_referencias.TryGetValue(referencia, out Func<IReadOnlyList<IVariavelAsp>>? listar))
        {
            return listar();
        }

        return Array.Empty<IVariavelAsp>();
    }

    /// <summary>Retorna 0 quando a variável não tem o que abrir.</summary>
    public int ObterReferenciaDosMembros(IVariavelAsp variavel)
    {
        if (!variavel.PossuiMembros)
        {
            return 0;
        }

        return CriarReferencia(variavel.ListarMembros);
    }

    /// <summary>Procura uma variável pelo nome, sem executar código. Retorna nulo quando não acha.</summary>
    public IVariavelAsp? ProcurarVariavel(int idDoQuadro, string nome)
    {
        if (!Identificador.IsMatch(nome))
        {
            return null;
        }

        int indice = ObterIndice(idDoQuadro);
        return Procurar(indice, nome) ?? Procurar(AcharCodigoDaPagina(indice), nome);
    }

    private IVariavelAsp? Procurar(int indice, string nome)
    {
        if (indice < 0)
        {
            return null;
        }

        return ListarTodas(indice).FirstOrDefault(variavel => string.Equals(variavel.Nome, nome, StringComparison.OrdinalIgnoreCase));
    }

    private int ObterIndice(int id)
    {
        int indice = id - _primeiroId;
        if (indice < 0 || indice >= _quadros.Count)
        {
            throw new DepuracaoException(Textos.ParadaTerminou);
        }

        return indice;
    }

    private int AcharCodigoDaPagina(int aPartirDe)
    {
        for (int indice = aPartirDe; indice < _quadros.Count; indice++)
        {
            if (ListarTodas(indice).Any(variavel => variavel.Nome == MarcaDoCodigoDaPagina))
            {
                return indice;
            }
        }

        return -1;
    }

    private IReadOnlyList<IVariavelAsp> ListarSemObjetosDoAsp(int indice) =>
        ListarTodas(indice).Where(variavel => !ObjetosDoAsp.Contains(variavel.Nome)).ToList();

    private IReadOnlyList<IVariavelAsp> ListarTodas(int indice)
    {
        if (!_variaveisPorQuadro.TryGetValue(indice, out IReadOnlyList<IVariavelAsp>? variaveis))
        {
            variaveis = _quadros[indice].ListarVariaveis();
            _variaveisPorQuadro[indice] = variaveis;
        }

        return variaveis;
    }

    private int CriarReferencia(Func<IReadOnlyList<IVariavelAsp>> listar)
    {
        int referencia = _referencias.Count + 1;
        _referencias[referencia] = listar;
        return referencia;
    }
}
