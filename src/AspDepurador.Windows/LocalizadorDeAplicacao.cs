using System;
using System.Runtime.InteropServices;

namespace AspDepurador.Windows;

/// <summary>Encontra a aplicação ASP dentro de um w3wp.exe. Ver docs/adr/0002.</summary>
internal static class LocalizadorDeAplicacao
{
    private const string NomeDaAplicacaoAsp = "Microsoft Active Server Pages";
    private const uint ListarProgramas = 0x10;

    /// <summary>Sem esta opção, UnmarshalDebuggeeInterface devolve E_FAIL.</summary>
    private const uint NoProcessoDepurado = 0x02;

    private static readonly Guid MsProgramProvider = new Guid("170EC3FC-4E80-40AB-A85A-55900C7C70DE");
    private static readonly Guid MotorDeScript = new Guid("F200A7E7-DEA5-11D0-B854-00A0244A1DE2");

    /// <summary>Retorna nulo enquanto o processo não tiver executado nenhuma página ASP.</summary>
    public static IRemoteDebugApplication? Procurar(int pid)
    {
        var provedor = (IDebugProgramProvider2)Activator.CreateInstance(Type.GetTypeFromCLSID(MsProgramProvider, true)!)!;
        IntPtr motor = Marshal.AllocCoTaskMem(16);
        try
        {
            Marshal.Copy(MotorDeScript.ToByteArray(), 0, motor, 16);
            var processo = new IdProcesso { Pid = (uint)pid };
            var motores = new ListaCom { Quantidade = 1, Itens = motor };
            if (provedor.GetProviderProcessData(ListarProgramas | NoProcessoDepurado, IntPtr.Zero, processo, motores, out DadosProcesso dados) < 0)
            {
                return null;
            }

            return EscolherAsp(dados.Programas);
        }
        finally
        {
            Marshal.FreeCoTaskMem(motor);
        }
    }

    private static IRemoteDebugApplication? EscolherAsp(ListaCom programas)
    {
        IRemoteDebugApplication? achada = null;
        for (int indice = 0; indice < programas.Quantidade; indice++)
        {
            IntPtr ponteiro = Marshal.ReadIntPtr(programas.Itens, indice * IntPtr.Size);
            object no = Marshal.GetObjectForIUnknown(ponteiro);
            Marshal.Release(ponteiro);
            Guid iid = typeof(IRemoteDebugApplication).GUID;
            if (achada != null || !(no is IDebugProviderProgramNode2 programa) || programa.UnmarshalDebuggeeInterface(ref iid, out IntPtr remoto) < 0)
            {
                continue;
            }

            var aplicacao = (IRemoteDebugApplication)Marshal.GetObjectForIUnknown(remoto);
            Marshal.Release(remoto);
            if (aplicacao.GetName(out string nome) >= 0 && nome == NomeDaAplicacaoAsp)
            {
                achada = aplicacao;
            }
        }

        Marshal.FreeCoTaskMem(programas.Itens);
        return achada;
    }
}
