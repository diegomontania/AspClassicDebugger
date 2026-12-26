using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using AspDepurador.Nucleo;

namespace AspDepurador.Windows;

/// <summary>Acompanha os documentos que o ASP carrega e descarta. Pública porque o ASP a chama por COM.</summary>
[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
public sealed class ArvoreDeDocumentos : IDebugApplicationNodeEvents
{
    private readonly object _trava = new object();
    private readonly Dictionary<object, DocumentoAsp> _documentos = new Dictionary<object, DocumentoAsp>();
    private readonly List<KeyValuePair<IConnectionPoint, int>> _inscricoes = new List<KeyValuePair<IConnectionPoint, int>>();
    private readonly IRemoteDebugApplication _aplicacao;
    private readonly IOuvinteAsp _ouvinte;
    private readonly ISet<int> _portasDoSite;
    private readonly Action<string> _registrar;
    private bool _parado;

    internal ArvoreDeDocumentos(IRemoteDebugApplication aplicacao, IOuvinteAsp ouvinte, ISet<int> portasDoSite, Action<string> registrar)
    {
        _aplicacao = aplicacao;
        _ouvinte = ouvinte;
        _portasDoSite = portasDoSite;
        _registrar = registrar;
    }

    internal void Acompanhar()
    {
        if (_aplicacao.GetRootNode(out IDebugApplicationNode? raiz) >= 0 && raiz != null)
        {
            Percorrer(raiz, null);
        }
    }

    internal void Parar()
    {
        KeyValuePair<IConnectionPoint, int>[] inscricoes;
        lock (_trava)
        {
            _parado = true;
            inscricoes = _inscricoes.ToArray();
            _inscricoes.Clear();
        }

        // Fora da trava: o ASP pode estar esperando a resposta de um aviso que precisa dela.
        foreach (KeyValuePair<IConnectionPoint, int> inscricao in inscricoes)
        {
            Cancelar(inscricao.Key, inscricao.Value);
        }
    }

    private static void Cancelar(IConnectionPoint ponto, int inscricao)
    {
        try
        {
            ponto.Unadvise(inscricao);
        }
        catch (Exception erro) when (erro is COMException || erro is InvalidCastException || erro is UnauthorizedAccessException)
        {
            // O nó já não existe no ASP.
        }
    }

    /// <summary>
    /// Acha o documento da árvore que corresponde a um da pilha. O ASP entrega objetos diferentes para o mesmo documento,
    /// e só o da árvore sabe em que página o include está.
    /// </summary>
    internal DocumentoAsp Associar(DocumentoAsp daPilha)
    {
        List<DocumentoAsp> candidatos;
        lock (_trava)
        {
            candidatos = _documentos.Values.Where(documento => documento.Nome == daPilha.Nome && documento.Url == daPilha.Url).ToList();
        }

        if (candidatos.Count > 1)
        {
            string conteudo = daPilha.LerConteudo();
            candidatos.RemoveAll(documento => documento.LerConteudo() != conteudo);
        }

        // Mais de um igual: é o mesmo include em várias páginas. A última carregada é a versão atual.
        return candidatos.LastOrDefault() ?? daPilha;
    }

    // O ASP espera estes métodos retornarem. Uma exceção aqui viraria erro na página do usuário.
    int IDebugApplicationNodeEvents.onAddChild(IDebugApplicationNode filho)
    {
        Proteger(() => Percorrer(filho, null));
        return 0;
    }

    int IDebugApplicationNodeEvents.onRemoveChild(IDebugApplicationNode filho)
    {
        Proteger(() => Esquecer(filho));
        return 0;
    }

    int IDebugApplicationNodeEvents.onDetach() => 0;

    int IDebugApplicationNodeEvents.onAttach(IDebugApplicationNode pai) => 0;

    private void Percorrer(IDebugApplicationNode no, DocumentoAsp? pai)
    {
        // Um nó que falha não pode impedir os outros nem derrubar a conexão.
        DocumentoAsp? documento = pai;
        Proteger(() => Inscrever(no));
        Proteger(() => documento = Incluir(no, pai));
        foreach (IDebugApplicationNode filho in ListarFilhos(no))
        {
            Percorrer(filho, documento);
        }
    }

    private DocumentoAsp? Incluir(IDebugApplicationNode no, DocumentoAsp? pai)
    {
        if (no.GetDocument(out object? objeto) < 0 || !(objeto is IDebugDocumentText texto))
        {
            return pai;
        }

        var documento = new DocumentoAsp(no, texto, pai);
        lock (_trava)
        {
            if (_documentos.TryGetValue(texto, out DocumentoAsp? conhecido))
            {
                return conhecido;
            }

            _documentos[texto] = documento;
        }

        if (EhDoSite(documento))
        {
            Proteger(() => _ouvinte.AoCarregarDocumento(documento));
        }

        return documento;
    }

    /// <summary>Um pool pode atender mais de um site, e a pasta de um não serve para o outro.</summary>
    private bool EhDoSite(IDocumentoAsp documento)
    {
        IDocumentoAsp pagina = documento;
        while (pagina.Pai != null)
        {
            pagina = pagina.Pai;
        }

        return pagina.Url == null || !Uri.TryCreate(pagina.Url, UriKind.Absolute, out Uri? endereco) || _portasDoSite.Contains(endereco.Port);
    }

    private void Esquecer(IDebugApplicationNode no)
    {
        if (no.GetDocument(out object? texto) >= 0 && texto != null)
        {
            DocumentoAsp? documento;
            lock (_trava)
            {
                _documentos.TryGetValue(texto, out documento);
                _documentos.Remove(texto);
            }

            if (documento != null)
            {
                _ouvinte.AoDescarregarDocumento(documento);
            }
        }

        foreach (IDebugApplicationNode filho in ListarFilhos(no))
        {
            Esquecer(filho);
        }
    }

    private void Inscrever(IDebugApplicationNode no)
    {
        if (!(no is IConnectionPointContainer pontos))
        {
            return;
        }

        Guid iid = typeof(IDebugApplicationNodeEvents).GUID;
        pontos.FindConnectionPoint(ref iid, out IConnectionPoint? ponto);
        ponto!.Advise(this, out int inscricao);
        lock (_trava)
        {
            if (!_parado)
            {
                _inscricoes.Add(new KeyValuePair<IConnectionPoint, int>(ponto, inscricao));
                return;
            }
        }

        Cancelar(ponto, inscricao);
    }

    private static IReadOnlyList<IDebugApplicationNode> ListarFilhos(IDebugApplicationNode no)
    {
        var filhos = new List<IDebugApplicationNode>();
        if (no.EnumChildren(out IEnumDebugApplicationNodes? lista) < 0 || lista == null)
        {
            return filhos;
        }

        while (lista.Next(1, out IDebugApplicationNode filho, out uint obtidos) == 0 && obtidos == 1)
        {
            filhos.Add(filho);
        }

        return filhos;
    }

    private void Proteger(Action acao)
    {
        try
        {
            acao();
        }
        catch (Exception erro)
        {
            _registrar($"Falha ao tratar um documento: {erro.GetType().Name} 0x{erro.HResult:X8}");
        }
    }
}
