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
    private static readonly TimeSpan LimiteDasRetomadas = TimeSpan.FromSeconds(2);

    private readonly IRemoteDebugApplication _aplicacao;
    private readonly IOuvinteAsp _ouvinte;
    private readonly ArvoreDeDocumentos _documentos;
    private readonly Func<bool> _foiSubstituida;
    private readonly Action<string> _registrar;
    private readonly Stopwatch _desdeAUltimaConferencia = Stopwatch.StartNew();
    private volatile ParadaAsp? _ultimaParada;
    private volatile bool _fechada;
    private volatile bool _descartada;
    private int _retomadasPendentes;

    private ConexaoAsp(IRemoteDebugApplication aplicacao, IOuvinteAsp ouvinte, ISet<int> portasDoSite, Func<bool> foiSubstituida, Action<string> registrar)
    {
        _foiSubstituida = foiSubstituida;
        _registrar = registrar;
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
                throw new DepuracaoException(Textos.OutroDepurador);
            }

            registrar("Havia uma página presa por uma sessão que caiu. Liberando.");
            SessaoOrfa.Liberar(aplicacao);
            int resultado = aplicacao.ConnectDebugger(conexao);
            if (resultado < 0)
            {
                throw new DepuracaoException(Textos.ConexaoRecusada($"0x{resultado:X8}"));
            }
        }

        try
        {
            conexao._documentos.Acompanhar();
        }
        catch
        {
            // Sem isto o ASP continuaria preso a um depurador que ninguém mais controla.
            conexao.Dispose();
            throw;
        }

        return conexao;
    }

    public void Pausar() => _aplicacao.CauseBreak();

    public void Dispose()
    {
        _descartada = true;
        try
        {
            _documentos.Parar();
        }
        finally
        {
            // Também retoma uma página que tenha parado sem ninguém ver.
            int esquecidas = SessaoOrfa.Liberar(_aplicacao);
            if (esquecidas > 0)
            {
                _registrar($"Páginas liberadas ao desconectar: {esquecidas}");
            }

            SpinWait.SpinUntil(() => Volatile.Read(ref _retomadasPendentes) == 0, LimiteDasRetomadas);
        }
    }

    private void RetomarSemUsuario(ParadaAsp parada)
    {
        try
        {
            parada.Retomar(AcaoDeRetomada.Continuar);
        }
        catch (Exception erro)
        {
            _registrar($"Falha ao retomar depois de desconectar: {erro.GetType().Name} 0x{erro.HResult:X8}");
        }
        finally
        {
            Interlocked.Decrement(ref _retomadasPendentes);
        }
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

        // Uma página pode ter parado enquanto o IIS respondia.
        return perdeu && _ultimaParada?.FoiRetomada != false;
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
        // O ponteiro só vale durante esta chamada. O objeto .NET o mantém vivo para a leitura, feita depois.
        object? detalhes = null;
        if (erro != IntPtr.Zero)
        {
            detalhes = Marshal.GetObjectForIUnknown(erro);
        }

        var parada = new ParadaAsp(_aplicacao, thread, motivo, detalhes, _documentos);
        if (_descartada)
        {
            Interlocked.Increment(ref _retomadasPendentes);
            ThreadPool.QueueUserWorkItem(_ => RetomarSemUsuario(parada));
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
