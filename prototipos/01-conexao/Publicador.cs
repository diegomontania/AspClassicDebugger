// PROTÓTIPO DESCARTÁVEL. Publica uma aplicação pelo ProcessDebugManager para ser encontrada pelo Prototipo.exe.
using System;
using System.Runtime.InteropServices;
using System.Threading;

[ComImport, Guid("56b9fC1C-63A9-4CC1-AC21-087D69A17FAB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IProcessDebugManager64 {
    [PreserveSig] int CreateApplication(out IntPtr app);
    [PreserveSig] int GetDefaultApplication(out IntPtr app);
    [PreserveSig] int AddApplication(IntPtr app, out uint cookie);
    [PreserveSig] int RemoveApplication(uint cookie);
}
[ComImport, Guid("00000001-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IClassFactory { [PreserveSig] int CreateInstance(IntPtr externo, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object objeto); }

static class Publicador {
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibrary(string nome);
    [DllImport("kernel32", CharSet = CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr modulo, string nome);
    delegate int ObterFabrica(ref Guid clsid, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IClassFactory fabrica);
    delegate int DefinirNome(IntPtr este, [MarshalAs(UnmanagedType.LPWStr)] string nome);
    [MTAThread]
    static void Main(string[] args) {
        Guid clsid = new Guid("78a51822-51f4-11d0-8f20-00805f2cd064"), iid = typeof(IClassFactory).GUID, desconhecido = new Guid("00000000-0000-0000-C000-000000000046");
        IntPtr modulo = LoadLibrary(args[0]);
        Console.WriteLine("carregar {0}: {1}", args[0], modulo != IntPtr.Zero ? "ok" : "erro " + Marshal.GetLastWin32Error());
        if (modulo == IntPtr.Zero) return;
        var obter = (ObterFabrica)Marshal.GetDelegateForFunctionPointer(GetProcAddress(modulo, "DllGetClassObject"), typeof(ObterFabrica));
        IClassFactory fabrica; object objeto;
        Console.WriteLine("fábrica: 0x{0:X8}", obter(ref clsid, ref iid, out fabrica));
        Console.WriteLine("criar: 0x{0:X8}", fabrica.CreateInstance(IntPtr.Zero, ref desconhecido, out objeto));
        var gerenciador = (IProcessDebugManager64)objeto;
        IntPtr app; uint cookie = 0;
        Console.WriteLine("CreateApplication: 0x{0:X8}", gerenciador.CreateApplication(out app));
        // SetName é o primeiro método de IDebugApplication64, logo depois dos 3 de IUnknown e dos 11 de IRemoteDebugApplication.
        IntPtr tabela = Marshal.ReadIntPtr(app);
        var definir = (DefinirNome)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(tabela, 14 * IntPtr.Size), typeof(DefinirNome));
        Console.WriteLine("SetName: 0x{0:X8}", definir(app, "W3SVC/6/PUBLICADOR"));
        Console.WriteLine("AddApplication: 0x{0:X8}, cookie {1}", gerenciador.AddApplication(app, out cookie), cookie);
        Console.Out.Flush(); Thread.Sleep(7000);
        Console.WriteLine("RemoveApplication: 0x{0:X8}", gerenciador.RemoveApplication(cookie));
    }
}
