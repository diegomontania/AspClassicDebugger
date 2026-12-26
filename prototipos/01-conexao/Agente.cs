// PROTÓTIPO DESCARTÁVEL. Rota D: roda dentro do w3wp.exe. O VBScript chama SetSite ao criar o objeto com CreateObject.
// O trabalho fica em Sonda.dll, lida a cada chamada, para ajustar o protótipo sem reiniciar o pool.
using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

[ComImport, Guid("FC4801A3-2BA9-11CF-A229-00AA003D7352"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IObjectWithSite {
    [PreserveSig] int SetSite(IntPtr site);
    [PreserveSig] int GetSite(ref Guid iid, out IntPtr site);
}

[ComVisible(true), Guid("B7A0F6D3-52B4-4E0E-9A55-0C6B7B1E3F42"), ProgId("AspClassicDebugger.Anexar"), ClassInterface(ClassInterfaceType.AutoDispatch)]
public class Anexador : IObjectWithSite {
    string situacao = "SetSite nao foi chamado";
    public string Situacao() { return situacao; }
    int IObjectWithSite.GetSite(ref Guid iid, out IntPtr site) { site = IntPtr.Zero; return unchecked((int)0x80004005); }
    int IObjectWithSite.SetSite(IntPtr site) {
        if (site == IntPtr.Zero) return 0;
        try {
            var sonda = Assembly.Load(File.ReadAllBytes(@"C:\ProgramData\AspClassicDebugger\agente\Sonda.dll"));
            situacao = (string)sonda.GetType("Sonda").GetMethod("Executar").Invoke(null, new object[] { site });
        }
        catch (Exception e) { situacao = e.ToString(); }
        return 0;
    }
}
