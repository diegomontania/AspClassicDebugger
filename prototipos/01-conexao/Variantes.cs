// PROTÓTIPO DESCARTÁVEL. Descobre a combinação de chamadas que libera UnmarshalDebuggeeInterface. Uso: Variantes.exe <pid>
using System;
using System.Runtime.InteropServices;
using System.Threading;

[StructLayout(LayoutKind.Sequential)] public struct IdProcesso { public uint tipo, pid; public Guid guid; public uint reservado; }
[StructLayout(LayoutKind.Sequential)] public struct ListaGuids { public uint quantidade; public IntPtr itens; }
[StructLayout(LayoutKind.Sequential)] public struct DadosProcesso { public uint campos; public ListaGuids nos; public int temDepurador; }
[ComImport, Guid("fb8d2032-2858-414c-83d9-f732664e0c7a"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDebugPortNotify2 { [PreserveSig] int AddProgramNode(IntPtr no); [PreserveSig] int RemoveProgramNode(IntPtr no); }
[ComImport, Guid("1959530a-8e53-4e09-ad11-1b7334811cad"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDebugProgramProvider2 {
    [PreserveSig] int GetProviderProcessData(uint opcoes, IntPtr porta, IdProcesso processo, ListaGuids motores, out DadosProcesso dados);
    [PreserveSig] int GetProviderProgramNode(uint opcoes, IntPtr porta, IdProcesso processo, ref Guid motor, ulong programa, out IntPtr no);
    [PreserveSig] int WatchForProviderEvents(uint opcoes, IntPtr porta, IdProcesso processo, ListaGuids motores, ref Guid motorLancador, IDebugPortNotify2 aviso);
    [PreserveSig] int SetLocale(ushort idioma);
}
[ComImport, Guid("afdba726-047a-4b83-b8c7-d812fe9caa5c"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDebugProviderProgramNode2 { [PreserveSig] int UnmarshalDebuggeeInterface(ref Guid iid, out IntPtr objeto); }

[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
public class Aviso : IDebugPortNotify2 {
    public int AddProgramNode(IntPtr no) { Console.WriteLine("   >>> AddProgramNode"); Variantes.Abrir(no, "      pelo aviso"); return 0; }
    public int RemoveProgramNode(IntPtr no) { Console.WriteLine("   >>> RemoveProgramNode"); return 0; }
}

public static class Variantes {
    [DllImport("ole32.dll")] static extern int CoInitializeSecurity(IntPtr a, int b, IntPtr c, IntPtr d, uint e, uint f, IntPtr g, uint h, IntPtr i);
    public static bool Abrir(IntPtr ponteiro, string rotulo) {
        var no = Marshal.GetObjectForIUnknown(ponteiro) as IDebugProviderProgramNode2;
        if (no == null) { Console.WriteLine("{0}: sem IDebugProviderProgramNode2", rotulo); return false; }
        Guid iid = new Guid("51973C30-CB0C-11d0-B5C9-00A0244A0E7A"); IntPtr app; int hr = no.UnmarshalDebuggeeInterface(ref iid, out app);
        Console.WriteLine("{0}: 0x{1:X8}{2}", rotulo, hr, hr >= 0 ? "  <<< ABRIU" : "");
        return hr >= 0;
    }
    static void Listar(IDebugProgramProvider2 provedor, IdProcesso processo, ListaGuids motores, uint opcoes) {
        DadosProcesso dados; int hr = provedor.GetProviderProcessData(opcoes, IntPtr.Zero, processo, motores, out dados);
        Console.WriteLine(" listar opções 0x{0:X2}: 0x{1:X8}, {2} programa(s), depurador {3}", opcoes, hr, dados.nos.quantidade, dados.temDepurador);
        if (hr >= 0) for (int i = 0; i < dados.nos.quantidade; i++) Abrir(Marshal.ReadIntPtr(dados.nos.itens, i * IntPtr.Size), "   abrir");
    }
    [MTAThread] static void Main(string[] args) {
        CoInitializeSecurity(IntPtr.Zero, -1, IntPtr.Zero, IntPtr.Zero, 1, 3, IntPtr.Zero, 0, IntPtr.Zero);
        var provedor = (IDebugProgramProvider2)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("170EC3FC-4E80-40AB-A85A-55900C7C70DE")));
        Guid motor = new Guid("F200A7E7-DEA5-11D0-B854-00A0244A1DE2");
        IntPtr memoria = Marshal.AllocCoTaskMem(16); Marshal.Copy(motor.ToByteArray(), 0, memoria, 16);
        var motores = new ListaGuids { quantidade = 1, itens = memoria }; var processo = new IdProcesso { pid = uint.Parse(args[0]) };
        foreach (uint opcoes in new uint[] { 0x10, 0x30, 0x12, 0x14, 0x16, 0x18 }) Listar(provedor, processo, motores, opcoes);
        foreach (uint opcoes in new uint[] { 0x08, 0x0A, 0x0C, 0x0E }) {
            var aviso = new Aviso();
            Console.WriteLine("inscrever 0x{0:X2}: 0x{1:X8}", opcoes, provedor.WatchForProviderEvents(opcoes, IntPtr.Zero, processo, motores, ref motor, aviso));
            Thread.Sleep(400); Listar(provedor, processo, motores, 0x10); Listar(provedor, processo, motores, 0x14);
            Console.WriteLine("cancelar: 0x{0:X8}", provedor.WatchForProviderEvents(opcoes & ~8u, IntPtr.Zero, processo, motores, ref motor, aviso));
        }
    }
}
