using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AspDepurador.Nucleo;

internal sealed class BreakpointPedido
{
    public BreakpointPedido(int id, int linha)
    {
        Id = id;
        Linha = linha;
    }

    public int Id { get; }
    public int Linha { get; }
    public bool EstaAtivo { get; set; }
}

/// <summary>Casa os breakpoints do Visual Studio com os documentos que o ASP carregou.</summary>
internal sealed class QuadroDeBreakpoints
{
    private readonly object _trava = new object();
    private readonly Dictionary<string, List<BreakpointPedido>> _pedidos = new Dictionary<string, List<BreakpointPedido>>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<IDocumentoAsp, string?> _documentos = new Dictionary<IDocumentoAsp, string?>();
    private readonly ResolvedorDeCaminhos _resolvedor;
    private readonly Action<BreakpointPedido> _aoMudar;
    private readonly Action<string> _avisar;
    private int _ultimoId;
    private bool _encerrado;

    public QuadroDeBreakpoints(ResolvedorDeCaminhos resolvedor, Action<BreakpointPedido> aoMudar, Action<string> avisar)
    {
        _resolvedor = resolvedor;
        _aoMudar = aoMudar;
        _avisar = avisar;
    }

    public IReadOnlyList<BreakpointPedido> Definir(string arquivo, IEnumerable<int> linhas)
    {
        string caminho = Path.GetFullPath(arquivo);
        lock (_trava)
        {
            List<IDocumentoAsp> documentos = ListarDocumentosDe(caminho);
            if (_pedidos.TryGetValue(caminho, out List<BreakpointPedido>? antigos))
            {
                Desmarcar(documentos, antigos);
            }

            List<BreakpointPedido> novos = linhas.Select(linha => new BreakpointPedido(++_ultimoId, linha)).ToList();
            _pedidos[caminho] = novos;
            foreach (BreakpointPedido pedido in novos)
            {
                foreach (IDocumentoAsp documento in documentos)
                {
                    pedido.EstaAtivo |= documento.MarcarBreakpoint(pedido.Linha);
                }
            }

            return novos;
        }
    }

    public void Incluir(IDocumentoAsp documento)
    {
        lock (_trava)
        {
            if (_encerrado)
            {
                return;
            }

            string? caminho = _resolvedor.Resolver(documento);
            _documentos[documento] = caminho;
            if (caminho == null)
            {
                AvisarSeHouverPedidoPara(documento);
                return;
            }

            if (!_pedidos.TryGetValue(caminho, out List<BreakpointPedido>? pedidos))
            {
                return;
            }

            foreach (BreakpointPedido pedido in pedidos)
            {
                if (documento.MarcarBreakpoint(pedido.Linha) && !pedido.EstaAtivo)
                {
                    pedido.EstaAtivo = true;
                    _aoMudar(pedido);
                }
            }
        }
    }

    public void Remover(IDocumentoAsp documento)
    {
        lock (_trava)
        {
            _documentos.Remove(documento);
        }
    }

    public string? ObterArquivo(IDocumentoAsp documento)
    {
        lock (_trava)
        {
            if (_documentos.TryGetValue(documento, out string? caminho))
            {
                return caminho;
            }

            return _resolvedor.Resolver(documento);
        }
    }

    /// <summary>Tira os breakpoints do ASP e não marca mais nenhum, mesmo em página que carregar depois.</summary>
    public void Encerrar()
    {
        lock (_trava)
        {
            _encerrado = true;
            DesmarcarTudo();
        }
    }

    /// <summary>Tira os breakpoints do ASP. Os pedidos do usuário continuam guardados.</summary>
    public void DesmarcarTudo()
    {
        lock (_trava)
        {
            foreach (KeyValuePair<string, List<BreakpointPedido>> grupo in _pedidos)
            {
                Desmarcar(ListarDocumentosDe(grupo.Key), grupo.Value);
            }

            _documentos.Clear();
        }
    }

    /// <summary>A aplicação ASP acabou: tudo volta a ficar pendente.</summary>
    public void EsquecerDocumentos()
    {
        lock (_trava)
        {
            _documentos.Clear();
            foreach (BreakpointPedido pedido in _pedidos.Values.SelectMany(pedidos => pedidos).Where(pedido => pedido.EstaAtivo))
            {
                pedido.EstaAtivo = false;
                _aoMudar(pedido);
            }
        }
    }

    private static void Desmarcar(List<IDocumentoAsp> documentos, List<BreakpointPedido> pedidos)
    {
        foreach (IDocumentoAsp documento in documentos)
        {
            foreach (BreakpointPedido pedido in pedidos)
            {
                documento.DesmarcarBreakpoint(pedido.Linha);
            }
        }
    }

    private List<IDocumentoAsp> ListarDocumentosDe(string caminho) =>
        _documentos.Where(par => string.Equals(par.Value, caminho, StringComparison.OrdinalIgnoreCase)).Select(par => par.Key).ToList();

    private void AvisarSeHouverPedidoPara(IDocumentoAsp documento)
    {
        string nome = Path.GetFileName(documento.Nome);
        bool temPedido = _pedidos.Any(par => par.Value.Count > 0 && string.Equals(Path.GetFileName(par.Key), nome, StringComparison.OrdinalIgnoreCase));
        if (temPedido)
        {
            _avisar($"Não foi possível saber qual arquivo corresponde a \"{documento.Nome}\". Os breakpoints em arquivos com esse nome podem não parar nesta página.");
        }
    }
}
