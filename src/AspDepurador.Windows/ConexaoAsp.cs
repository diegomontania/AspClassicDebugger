using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using AspDepurador.Nucleo;

namespace AspDepurador.Windows;

/// <summary>Ligação com a aplicação ASP de um w3wp.exe. É o depurador que o PDM enxerga; pública porque ele a chama por COM.</summary>
[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
public sealed class ConexaoAsp : IConexaoAsp, IApplicationDebugger
{
    private const int NaoImplementado = unchecked((int)0x80004001);
    private static readonly TimeSpan IntervaloDaConferencia = TimeSpan.FromSeconds(2);

    private readonly IRemoteDebugApplication _aplicacao;
    private readonly IOuvinteAsp _ouvinte;
    private readonly ArvoreDeDocumentos _documentos;
    private readonly Func<bool> _foiSubstituida;
    private readonly Stopwatch _desdeAUltimaConferencia = Stopwatch.StartNew();
    private volatile ParadaAsp? _ultimaParada;
    private volatile bool _fechada;
    private volatile bool _descartada;

    private ConexaoAsp(IRemoteDebugApplication aplicacao, IOuvinteAsp ouvinte, ISet<int> portasDoSite, Func<bool> foiSubstituida, Action<string> registrar)
    {
        _foiSubstituida = foiSubstituida;
        _aplicacao = aplicacao;
        _ouvinte = ouvinte;
        _documentos = new ArvoreDeDocumentos(aplicacao, ouvinte, portasDoSite, registrar);
    }

    public bool EstaAtiva => !_fechada && _aplicacao.QueryAlive() >= 0 && !PerdeuOLugar();

    internal static ConexaoAsp Abrir(IRemoteDebugApplication aplicacao, IOuvinteAsp ouvinte, ISet<int> portasDoSite, Func<bool> foiSubstituida, Action<string> registrar)
    {
        var conexao = new ConexaoAsp(aplicacao, ouvinte, portasDoSite, foiSubstituida, registrar);
        if (aplicacao.ConnectDebugger(conexao) < 0)
        {
            if (!SessaoOrfa.Existe(aplicacao))
            {
                throw new DepuracaoException("Outro depurador já está conectado a este site. Encerre a depuração nele. Se não houver nenhum, use \"Liberar página ASP presa\".");
            }

            registrar("Havia uma página presa por uma sessão que caiu. Liberando.");
            SessaoOrfa.Liberar(aplicacao);
            int resultado = aplicacao.ConnectDebugger(conexao);
            if (resultado < 0)
            {
                throw new DepuracaoException($"O ASP recusou a conexão (0x{resultado:X8}). Recicle o pool do site e tente de novo.");
            }
        }

        conexao._documentos.Acompanhar();
        return conexao;
    }

    public void Pausar() => _aplicacao.CauseBreak();

    public void Dispose()
    {
        _descartada = true;
        _documentos.Parar();
        _aplicacao.DisconnectDebugger();
    }

    /// <summary>
    /// Ao reciclar o pool, o IIS sobe outro processo e o antigo ainda responde por um tempo, sem receber mais páginas.
    /// Com uma página parada, a conexão atual é mantida.
    /// </summary>
    private bool PerdeuOLugar()
    {
        if (_desdeAUltimaConferencia.Elapsed < IntervaloDaConferencia || _ultimaParada?.FoiRetomada == false)
        {
            return false;
        }

        bool perdeu = _foiSubstituida();
        _desdeAUltimaConferencia.Restart();
        return perdeu;
    }

    int IApplicationDebugger.QueryAlive() => 0;

    int IApplicationDebugger.CreateInstanceAtDebugger(ref Guid clsid, IntPtr externo, uint contexto, ref Guid iid, out IntPtr objeto)
    {
        objeto = IntPtr.Zero;
        return NaoImplementado;
    }

    int IApplicationDebugger.onDebugOutput(string texto) => 0;

    /// <summary>Precisa retornar logo: a página só pode ser retomada depois, por outra thread.</summary>
    int IApplicationDebugger.onHandleBreakPoint(IRemoteDebugApplicationThread thread, int motivo, IntPtr erro)
    {
        var parada = new ParadaAsp(_aplicacao, thread, motivo, _documentos);
        if (_descartada)
        {
            ThreadPool.QueueUserWorkItem(_ => parada.Retomar(AcaoDeRetomada.Continuar));
        }
        else
        {
            _ultimaParada = parada;
            _ouvinte.AoParar(parada);
        }

        return 0;
    }

    int IApplicationDebugger.onClose()
    {
        _fechada = true;
        return 0;
    }

    int IApplicationDebugger.onDebuggerEvent(ref Guid iid, IntPtr objeto) => 0;
}
