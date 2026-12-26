using System;
using System.Linq;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.OLE.Interop;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;

namespace AspDepurador.Plugin;

/// <summary>
/// Faz o F5 iniciar a depuração ASP quando o arquivo em edição é de ASP clássico.
/// Nos outros arquivos, e durante uma depuração, o comando segue para o Visual Studio.
/// </summary>
internal sealed class AtalhoF5 : IOleCommandTarget
{
    private const int NaoTratado = (int)Microsoft.VisualStudio.OLE.Interop.Constants.OLECMDERR_E_NOTSUPPORTED;
    private const uint ComandoIniciar = (uint)VSConstants.VSStd97CmdID.Start;
    private static readonly string[] Extensoes = { ".asp", ".inc", ".asa" };

    private readonly IVsMonitorSelection _selecao;
    private readonly IVsDebugger _depurador;
    private readonly Action _depurar;

    public AtalhoF5(IVsMonitorSelection selecao, IVsDebugger depurador, Action depurar)
    {
        _selecao = selecao;
        _depurador = depurador;
        _depurar = depurar;
    }

    /// <summary>Falso durante uma depuração, de qualquer tipo.</summary>
    public bool PodeIniciar
    {
        get
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            var modo = new DBGMODE[1];
            return ErrorHandler.Succeeded(_depurador.GetMode(modo)) && modo[0] == DBGMODE.DBGMODE_Design;
        }
    }

    public int QueryStatus(ref Guid grupo, uint quantidade, OLECMD[] comandos, IntPtr texto)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        if (quantidade != 1 || !DeveTratar(grupo, comandos[0].cmdID))
        {
            return NaoTratado;
        }

        comandos[0].cmdf = (uint)(OLECMDF.OLECMDF_SUPPORTED | OLECMDF.OLECMDF_ENABLED);
        return VSConstants.S_OK;
    }

    public int Exec(ref Guid grupo, uint comando, uint opcoes, IntPtr entrada, IntPtr saida)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        if (!DeveTratar(grupo, comando))
        {
            return NaoTratado;
        }

        _depurar();
        return VSConstants.S_OK;
    }

    private bool DeveTratar(Guid grupo, uint comando)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        return comando == ComandoIniciar && grupo == VSConstants.GUID_VSStandardCommandSet97 && PodeIniciar && ArquivoEhAsp();
    }

    private bool ArquivoEhAsp()
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        if (ErrorHandler.Failed(_selecao.GetCurrentElementValue((uint)VSConstants.VSSELELEMID.SEID_DocumentFrame, out object janela))
            || !(janela is IVsWindowFrame quadro)
            || ErrorHandler.Failed(quadro.GetProperty((int)__VSFPROPID.VSFPROPID_pszMkDocument, out object caminho))
            || !(caminho is string arquivo))
        {
            return false;
        }

        return Extensoes.Any(extensao => arquivo.EndsWith(extensao, StringComparison.OrdinalIgnoreCase));
    }
}
