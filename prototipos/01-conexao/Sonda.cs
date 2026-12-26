// PROTÓTIPO DESCARTÁVEL. Roda dentro do w3wp.exe: descobre por onde chegar à aplicação em depuração do ASP.
using System;
using System.Runtime.InteropServices;
using System.Text;

public static class Sonda {
    delegate int ObterServico(IntPtr este, ref Guid servico, ref Guid iid, out IntPtr objeto);
    delegate int ObterObjeto(IntPtr este, out IntPtr objeto);
    delegate int ObterTexto(IntPtr este, out IntPtr texto);
    delegate int Adicionar(IntPtr este, IntPtr app, out uint cookie);
    [DllImport("ole32.dll")] static extern int CoCreateInstance(ref Guid clsid, IntPtr externo, uint contexto, ref Guid iid, out IntPtr objeto);

    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string nome);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern int GetModuleFileName(IntPtr modulo, StringBuilder caminho, int tamanho);

    static readonly Guid SiteDebug64 = new Guid("d6b96b0a-7463-402c-92ac-89984226942f");
    static readonly Guid AppRemota = new Guid("51973C30-CB0C-11d0-B5C9-00A0244A0E7A");
    static readonly StringBuilder Texto = new StringBuilder();

    static T Metodo<T>(IntPtr objeto, int posicao) { return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(objeto), posicao * IntPtr.Size), typeof(T)); }
    static void Linha(string formato, params object[] valores) { Texto.AppendFormat(formato, valores).AppendLine(); }

    static IntPtr Consultar(IntPtr objeto, string nome, Guid iid) {
        IntPtr resultado; int hr = Marshal.QueryInterface(objeto, ref iid, out resultado);
        Linha("  {0}: 0x{1:X8}", nome, hr);
        return hr >= 0 ? resultado : IntPtr.Zero;
    }

    static string Nome(IntPtr app) {
        // IRemoteDebugApplication.GetName: 3 de IUnknown + 8 métodos anteriores.
        IntPtr texto; int hr = Metodo<ObterTexto>(app, 11)(app, out texto);
        return hr < 0 ? string.Format("erro 0x{0:X8}", hr) : Marshal.PtrToStringBSTR(texto);
    }

    static bool Entregar(IntPtr app) {
        Guid clsid = new Guid("0C0A3666-30C9-11D0-8F20-00805F2CD064"), iid = new Guid("51973C2c-CB0C-11d0-B5C9-00A0244A0E7A"); IntPtr destino;
        int hr = CoCreateInstance(ref clsid, IntPtr.Zero, 4, ref iid, out destino);
        Linha("  prototipo: 0x{0:X8}", hr);
        if (hr < 0) return false;
        uint cookie; hr = Metodo<Adicionar>(destino, 3)(destino, app, out cookie);
        Linha("  entrega: 0x{0:X8}", hr);
        return hr >= 0;
    }

    static bool TentarSite(IntPtr objeto, string origem) {
        Linha("{0}", origem);
        IntPtr site = Consultar(objeto, "IActiveScriptSiteDebug64", SiteDebug64);
        Consultar(objeto, "IActiveScriptSite", new Guid("DB01A1E3-A42B-11cf-8F20-00805F2CD064"));
        if (site == IntPtr.Zero) return false;
        IntPtr app; int hr = Metodo<ObterObjeto>(site, 4)(site, out app);
        Linha("  GetApplication: 0x{0:X8}", hr);
        if (hr < 0 || app == IntPtr.Zero) return false;
        IntPtr remota = Consultar(app, "IRemoteDebugApplication", AppRemota);
        if (remota == IntPtr.Zero) return false;
        Linha("  nome: {0}", Nome(remota));
        return Entregar(remota);
    }

    public static string Executar(IntPtr contexto) {
        Linha("pid {0}", System.Diagnostics.Process.GetCurrentProcess().Id);
        foreach (var nome in new[] { "asp.dll", "vbscript.dll", "pdm.dll", "msdbg2.dll" }) {
            var caminho = new StringBuilder(260); IntPtr modulo = GetModuleHandle(nome);
            if (modulo != IntPtr.Zero) GetModuleFileName(modulo, caminho, 260);
            Linha("modulo {0}: {1}", nome, modulo == IntPtr.Zero ? "NAO carregado" : caminho.ToString());
        }
        if (TentarSite(contexto, "contexto direto")) return Texto.ToString();

        IntPtr provedor = Consultar(contexto, "IServiceProvider", new Guid("6d5140c1-7436-11ce-8034-00aa006009fa"));
        if (provedor != IntPtr.Zero) {
            Guid desconhecido = new Guid("00000000-0000-0000-C000-000000000046");
            foreach (var par in new[] { new object[] { "IActiveScriptSite", new Guid("DB01A1E3-A42B-11cf-8F20-00805F2CD064") }, new object[] { "IActiveScriptSiteDebug64", SiteDebug64 },
                                        new object[] { "SContainerDispatch", new Guid("b722be00-4e68-101b-a2bc-00aa00404770") }, new object[] { "IDebugApplication64", new Guid("4dedc754-04c7-4f10-9e60-16a390fe6e62") },
                                        new object[] { "IRemoteDebugApplication", AppRemota }, new object[] { "IActiveScript", new Guid("BB1A2AE1-A4F9-11cf-8F20-00805F2CD064") } }) {
                Guid servico = (Guid)par[1]; IntPtr objeto;
                int hr = Metodo<ObterServico>(provedor, 3)(provedor, ref servico, ref desconhecido, out objeto);
                Linha("QueryService {0}: 0x{1:X8}", par[0], hr);
                if (hr >= 0 && objeto != IntPtr.Zero && TentarSite(objeto, "via " + par[0])) return Texto.ToString();
            }
        }

        // Alternativa: a aplicação padrão do processo, pelo ProcessDebugManager.
        Guid clsid = new Guid("78a51822-51f4-11d0-8f20-00805f2cd064"), iid = new Guid("56b9fc1c-63a9-4cc1-ac21-087d69a17fab"); IntPtr gerenciador;
        int criar = CoCreateInstance(ref clsid, IntPtr.Zero, 1, ref iid, out gerenciador);
        Linha("ProcessDebugManager: 0x{0:X8}", criar);
        if (criar < 0) return Texto.ToString();
        IntPtr padrao; int obter = Metodo<ObterObjeto>(gerenciador, 4)(gerenciador, out padrao);
        Linha("GetDefaultApplication: 0x{0:X8}, nome '{1}'", obter, obter >= 0 ? Nome(padrao) : "");
        return Texto.ToString();
    }
}
