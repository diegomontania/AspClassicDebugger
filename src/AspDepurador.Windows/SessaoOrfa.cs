using System;
using System.Collections.Generic;
using AspDepurador.Nucleo;

namespace AspDepurador.Windows;

/// <summary>Trata a sessão de um depurador que deixou de existir sem se desconectar.</summary>
internal static class SessaoOrfa
{
    private const int AcaoContinuar = 1;

    /// <summary>Repetir a instrução (0) prenderia a página para sempre se ela tivesse parado em um erro.</summary>
    private const int ErroDevolverAoScript = 1;

    /// <summary>Só responde sim quando há certeza de que o depurador registrado não responde mais.</summary>
    public static bool Existe(IRemoteDebugApplication aplicacao)
    {
        return aplicacao.GetDebugger(out IApplicationDebugger? depurador) >= 0 && depurador != null && depurador.QueryAlive() < 0;
    }

    /// <summary>Desfaz a sessão e deixa as páginas paradas seguirem até o fim. Retorna quantas foram liberadas.</summary>
    public static int Liberar(IRemoteDebugApplication aplicacao)
    {
        IReadOnlyList<IRemoteDebugApplicationThread> paradas = ListarThreadsParadas(aplicacao);
        aplicacao.DisconnectDebugger();
        foreach (IRemoteDebugApplicationThread thread in paradas)
        {
            aplicacao.ResumeFromBreakPoint(thread, AcaoContinuar, ErroDevolverAoScript);
        }

        return paradas.Count;
    }

    private static IReadOnlyList<IRemoteDebugApplicationThread> ListarThreadsParadas(IRemoteDebugApplication aplicacao)
    {
        var paradas = new List<IRemoteDebugApplicationThread>();
        if (aplicacao.EnumThreads(out IEnumRemoteDebugApplicationThreads? threads) < 0 || threads == null)
        {
            return paradas;
        }

        while (threads.Next(1, out IRemoteDebugApplicationThread thread, out uint obtidos) == 0 && obtidos == 1)
        {
            // Só a thread parada por um depurador mostra a pilha.
            if (thread.EnumStackFrames(out IEnumDebugStackFrames? quadros) >= 0
                && quadros != null
                && quadros.Next(1, out DescritorDeQuadro _, out uint obtidosDaPilha) == 0
                && obtidosDaPilha == 1)
            {
                paradas.Add(thread);
            }
        }

        return paradas;
    }
}
