using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using AspDepurador.Nucleo;

namespace AspDepurador.Windows;

internal sealed class DocumentoAsp : IDocumentoAsp
{
    private const int NomeTitulo = 1;
    private const int NomeUrl = 3;
    private const int BreakpointRemovido = 0;
    private const int BreakpointLigado = 2;

    private readonly IDebugDocumentText _texto;
    private readonly Dictionary<int, List<IDebugCodeContext>> _marcados = new Dictionary<int, List<IDebugCodeContext>>();

    public DocumentoAsp(IDebugApplicationNode no, IDebugDocumentText texto, IDocumentoAsp? pai)
    {
        _texto = texto;
        Pai = pai;
        no.GetName(NomeTitulo, out string? titulo);
        Nome = titulo ?? string.Empty;
        if (no.GetName(NomeUrl, out string? url) >= 0)
        {
            Url = url;
        }
    }

    /// <summary>Documento que só apareceu na pilha, sem nó na árvore.</summary>
    public DocumentoAsp(IDebugDocumentText texto)
    {
        _texto = texto;
        texto.GetName(NomeTitulo, out string? titulo);
        Nome = titulo ?? string.Empty;
        if (texto.GetName(NomeUrl, out string? url) >= 0)
        {
            Url = url;
        }
    }

    public string Nome { get; }
    public string? Url { get; }
    public IDocumentoAsp? Pai { get; }

    public string LerConteudo()
    {
        if (_texto.GetSize(out _, out uint total) < 0 || total == 0)
        {
            return string.Empty;
        }

        int bytes = checked((int)total * sizeof(char));
        IntPtr texto = Marshal.AllocCoTaskMem(bytes);

        // Entre processos, a leitura falha se a memória dos atributos for nula.
        IntPtr atributos = Marshal.AllocCoTaskMem(bytes);
        try
        {
            uint lidos = 0;
            if (_texto.GetText(0, texto, atributos, ref lidos, total) < 0)
            {
                return string.Empty;
            }

            return Marshal.PtrToStringUni(texto, (int)lidos);
        }
        finally
        {
            Marshal.FreeCoTaskMem(texto);
            Marshal.FreeCoTaskMem(atributos);
        }
    }

    public bool MarcarBreakpoint(int linha)
    {
        if (linha < 1 || _texto.GetSize(out uint total, out _) < 0 || linha > total)
        {
            return false;
        }

        if (_texto.GetPositionOfLine((uint)linha - 1, out uint posicao) < 0
            || _texto.GetContextOfPosition(posicao, 1, out IDebugDocumentContext? contexto) < 0
            || contexto == null
            || contexto.EnumCodeContexts(out IEnumDebugCodeContexts? codigos) < 0
            || codigos == null)
        {
            return false;
        }

        var marcados = new List<IDebugCodeContext>();
        while (codigos.Next(1, out IDebugCodeContext codigo, out uint obtidos) == 0 && obtidos == 1)
        {
            if (codigo.SetBreakPoint(BreakpointLigado) >= 0)
            {
                marcados.Add(codigo);
            }
        }

        _marcados[linha] = marcados;
        return marcados.Count > 0;
    }

    public void DesmarcarBreakpoint(int linha)
    {
        if (!_marcados.TryGetValue(linha, out List<IDebugCodeContext>? codigos))
        {
            return;
        }

        _marcados.Remove(linha);
        foreach (IDebugCodeContext codigo in codigos)
        {
            // Documento já descartado pelo ASP devolve erro, e não há mais o que remover.
            codigo.SetBreakPoint(BreakpointRemovido);
        }
    }

    /// <summary>Informa a linha (a partir de 1) e o tamanho da instrução, sem passar do fim da linha.</summary>
    public (int Linha, int Tamanho) Localizar(IDebugDocumentContext contexto)
    {
        if (_texto.GetPositionOfContext(contexto, out uint posicao, out uint tamanho) < 0
            || _texto.GetLineOfPosition(posicao, out uint linha, out _) < 0)
        {
            return (0, 0);
        }

        if (_texto.GetPositionOfLine(linha + 1, out uint proxima) >= 0 && proxima > posicao)
        {
            tamanho = Math.Min(tamanho, proxima - posicao);
        }

        return ((int)linha + 1, (int)tamanho);
    }
}
