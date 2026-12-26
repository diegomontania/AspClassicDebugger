// PROTÓTIPO DESCARTÁVEL. Pergunta: um programa nosso consegue parar um .asp em uma linha e ler uma variável?
// Rota E: MsProgramProvider (pdm.dll), a interface pública que o Visual Studio usa para listar o que dá para anexar.
// Uso: Prototipo.exe <pid> <filtro do nome> [listar | derrubar | recuperar]
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading;

[StructLayout(LayoutKind.Sequential)] public struct IdProcesso { public uint tipo, pid; public Guid guid; public uint reservado; }
[StructLayout(LayoutKind.Sequential)] public struct ListaGuids { public uint quantidade; public IntPtr itens; }
[StructLayout(LayoutKind.Sequential)] public struct DadosProcesso { public uint campos; public ListaGuids nos; public int temDepurador; }
[ComImport, Guid("1959530a-8e53-4e09-ad11-1b7334811cad"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDebugProgramProvider2 {
    [PreserveSig] int GetProviderProcessData(uint opcoes, IntPtr porta, IdProcesso processo, ListaGuids motores, out DadosProcesso dados);
}
[ComImport, Guid("426e255c-f1ce-4d02-a931-f9a254bf7f0f"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDebugProgramNode2 {
    [PreserveSig] int GetProgramName([MarshalAs(UnmanagedType.BStr)] out string nome);
    [PreserveSig] int GetHostName(uint tipo, [MarshalAs(UnmanagedType.BStr)] out string nome);
    [PreserveSig] int GetHostPid(out IdProcesso processo);
    [PreserveSig] int GetHostMachineName_V7(IntPtr nome);
    [PreserveSig] int Attach_V7(IntPtr programa, IntPtr retorno, uint motivo);
    [PreserveSig] int GetEngineInfo([MarshalAs(UnmanagedType.BStr)] out string nome, out Guid motor);
}
[ComImport, Guid("afdba726-047a-4b83-b8c7-d812fe9caa5c"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDebugProviderProgramNode2 { [PreserveSig] int UnmarshalDebuggeeInterface(ref Guid iid, out IntPtr objeto); }
[ComImport, Guid("51973C30-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IRemoteDebugApplication {
    [PreserveSig] int ResumeFromBreakPoint(IRemoteDebugApplicationThread thread, int acao, int acaoErro);
    [PreserveSig] int CauseBreak();
    [PreserveSig] int ConnectDebugger(IApplicationDebugger depurador);
    [PreserveSig] int DisconnectDebugger();
    [PreserveSig] int GetDebugger(out IApplicationDebugger depurador);
    [PreserveSig] int CreateInstanceAtApplication(ref Guid clsid, IntPtr externo, uint contexto, ref Guid iid, out IntPtr objeto);
    [PreserveSig] int QueryAlive();
    [PreserveSig] int EnumThreads(out IEnumRemoteDebugApplicationThreads lista);
    [PreserveSig] int GetName([MarshalAs(UnmanagedType.BStr)] out string nome);
    [PreserveSig] int GetRootNode(out IDebugApplicationNode raiz);
    [PreserveSig] int EnumGlobalExpressionContexts(out IntPtr lista);
}
[ComImport, Guid("51973C37-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IRemoteDebugApplicationThread {
    [PreserveSig] int GetSystemThreadId(out uint id);
    [PreserveSig] int GetApplication(out IRemoteDebugApplication app);
    [PreserveSig] int EnumStackFrames(out IEnumDebugStackFrames quadros);
    [PreserveSig] int GetDescription([MarshalAs(UnmanagedType.BStr)] out string descricao, [MarshalAs(UnmanagedType.BStr)] out string estado);
    [PreserveSig] int SetNextStatement(IntPtr quadro, IntPtr codigo);
    [PreserveSig] int GetState(out uint estado);
}
[ComImport, Guid("51973C3c-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IEnumRemoteDebugApplicationThreads { [PreserveSig] int Next(uint pedir, out IRemoteDebugApplicationThread thread, out uint obtidos); }
[ComImport, Guid("51973C2a-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IApplicationDebugger {
    [PreserveSig] int QueryAlive();
    [PreserveSig] int CreateInstanceAtDebugger(ref Guid clsid, IntPtr externo, uint contexto, ref Guid iid, out IntPtr objeto);
    [PreserveSig] int onDebugOutput([MarshalAs(UnmanagedType.LPWStr)] string texto);
    [PreserveSig] int onHandleBreakPoint(IRemoteDebugApplicationThread thread, int motivo, IntPtr erro);
    [PreserveSig] int onClose();
    [PreserveSig] int onDebuggerEvent(ref Guid iid, IntPtr objeto);
}
[ComImport, Guid("51973C34-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDebugApplicationNode {
    [PreserveSig] int GetName(int tipo, [MarshalAs(UnmanagedType.BStr)] out string nome);
    [PreserveSig] int GetDocumentClassId(out Guid clsid);
    [PreserveSig] int GetDocument([MarshalAs(UnmanagedType.IUnknown)] out object documento);
    [PreserveSig] int EnumChildren(out IEnumDebugApplicationNodes filhos);
    [PreserveSig] int GetParent(out IDebugApplicationNode pai);
}
[ComImport, Guid("51973C3a-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IEnumDebugApplicationNodes { [PreserveSig] int Next(uint pedir, out IDebugApplicationNode no, out uint obtidos); }
[ComImport, Guid("51973C22-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDebugDocumentText {
    [PreserveSig] int GetName(int tipo, [MarshalAs(UnmanagedType.BStr)] out string nome);
    [PreserveSig] int GetDocumentClassId(out Guid clsid);
    [PreserveSig] int GetDocumentAttributes(out uint atributos);
    [PreserveSig] int GetSize(out uint linhas, out uint caracteres);
    [PreserveSig] int GetPositionOfLine(uint linha, out uint posicao);
    [PreserveSig] int GetLineOfPosition(uint posicao, out uint linha, out uint coluna);
    [PreserveSig] int GetText(uint posicao, IntPtr texto, IntPtr atributos, ref uint quantidade, uint maximo);
    [PreserveSig] int GetPositionOfContext(IDebugDocumentContext contexto, out uint posicao, out uint quantidade);
    [PreserveSig] int GetContextOfPosition(uint posicao, uint quantidade, out IDebugDocumentContext contexto);
}
[ComImport, Guid("51973C28-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDebugDocumentContext {
    [PreserveSig] int GetDocument([MarshalAs(UnmanagedType.IUnknown)] out object documento);
    [PreserveSig] int EnumCodeContexts(out IEnumDebugCodeContexts contextos);
}
[ComImport, Guid("51973C1d-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IEnumDebugCodeContexts { [PreserveSig] int Next(uint pedir, out IDebugCodeContext contexto, out uint obtidos); }
[ComImport, Guid("51973C13-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDebugCodeContext {
    [PreserveSig] int GetDocumentContext(out IDebugDocumentContext contexto);
    [PreserveSig] int SetBreakPoint(int estado);
}
[StructLayout(LayoutKind.Sequential)]
public struct QuadroPilha {
    [MarshalAs(UnmanagedType.Interface)] public IDebugStackFrame quadro;
    public uint minimo, limite;
    public int ehFinal;
    [MarshalAs(UnmanagedType.IUnknown)] public object objetoFinal;
}
[ComImport, Guid("51973C1e-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IEnumDebugStackFrames { [PreserveSig] int Next(uint pedir, out QuadroPilha quadro, out uint obtidos); }
[ComImport, Guid("51973C17-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDebugStackFrame {
    [PreserveSig] int GetCodeContext(out IDebugCodeContext contexto);
    [PreserveSig] int GetDescriptionString(int longa, [MarshalAs(UnmanagedType.BStr)] out string descricao);
    [PreserveSig] int GetLanguageString(int longa, [MarshalAs(UnmanagedType.BStr)] out string linguagem);
    [PreserveSig] int GetThread(out IntPtr thread);
    [PreserveSig] int GetDebugProperty(out IDebugProperty propriedade);
}
[ComImport, Guid("51973C15-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDebugExpressionContext {
    [PreserveSig] int ParseLanguageText([MarshalAs(UnmanagedType.LPWStr)] string codigo, uint baseNumerica, [MarshalAs(UnmanagedType.LPWStr)] string delimitador, uint opcoes, out IDebugExpression expressao);
}
[ComImport, Guid("51973C14-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDebugExpression {
    [PreserveSig] int Start(IntPtr retorno);
    [PreserveSig] int Abort();
    [PreserveSig] int QueryIsComplete();
    [PreserveSig] int GetResultAsString(out int resultado, [MarshalAs(UnmanagedType.BStr)] out string texto);
}

[StructLayout(LayoutKind.Sequential)]
public struct InfoPropriedade {
    public uint validos;
    [MarshalAs(UnmanagedType.BStr)] public string nome, tipo, valor, nomeCompleto;
    public uint atributos;
    [MarshalAs(UnmanagedType.Interface)] public IDebugProperty propriedade;
}
[ComImport, Guid("51973C50-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDebugProperty {
    [PreserveSig] int GetPropertyInfo(uint campos, uint baseNumerica, out InfoPropriedade info);
    [PreserveSig] int GetExtendedInfo(uint quantidade, IntPtr guids, IntPtr valores);
    [PreserveSig] int SetValueAsString([MarshalAs(UnmanagedType.LPWStr)] string valor, uint baseNumerica);
    [PreserveSig] int EnumMembers(uint campos, uint baseNumerica, ref Guid filtro, out IEnumDebugPropertyInfo membros);
}
[ComImport, Guid("51973C51-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IEnumDebugPropertyInfo { [PreserveSig] int Next(uint pedir, [In, Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] InfoPropriedade[] itens, out uint obtidos); }

static class Saida {
    static readonly Stopwatch Relogio = Stopwatch.StartNew();
    public static void Escrever(string formato, params object[] valores) {
        lock (Relogio) { Console.WriteLine("[{0,6} ms] {1}", Relogio.ElapsedMilliseconds, string.Format(formato, valores)); Console.Out.Flush(); }
    }
    public static bool Ok(string acao, int hr) { Escrever("{0}: 0x{1:X8}", acao, hr); return hr >= 0; }
}

[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
public class Depurador : IApplicationDebugger {
    public IRemoteDebugApplicationThread Parada;
    public int Motivo;
    public readonly AutoResetEvent Parou = new AutoResetEvent(false);
    public int QueryAlive() { return 0; }
    public int CreateInstanceAtDebugger(ref Guid clsid, IntPtr externo, uint contexto, ref Guid iid, out IntPtr objeto) { objeto = IntPtr.Zero; return unchecked((int)0x80004001); }
    public int onDebugOutput(string texto) { Saida.Escrever("saída: {0}", texto); return 0; }
    // Precisa retornar logo: a retomada é feita depois, por ResumeFromBreakPoint, em outra thread.
    public int onHandleBreakPoint(IRemoteDebugApplicationThread thread, int motivo, IntPtr erro) {
        Saida.Escrever(">>> onHandleBreakPoint, motivo {0}", motivo);
        Parada = thread; Motivo = motivo; Parou.Set();
        return 0;
    }
    public int onClose() { Saida.Escrever(">>> onClose"); return 0; }
    public int onDebuggerEvent(ref Guid iid, IntPtr objeto) { return 0; }
}

static class Programa {
    [DllImport("ole32.dll")] internal static extern int CoInitializeSecurity(IntPtr descritor, int quantidade, IntPtr servicos, IntPtr r1, uint autenticacao, uint representacao, IntPtr lista, uint capacidades, IntPtr r3);
    const string Pagina = "http://127.0.0.1:8099/simples.asp";
    const int LinhaBreakpoint = 5;

    [MTAThread]
    static int Main(string[] args) {
        Console.OutputEncoding = new System.Text.UTF8Encoding(false);
        // Descritor nulo aceita chamadas da identidade do pool. Só para o protótipo, enquanto ele estiver aberto.
        Saida.Ok("CoInitializeSecurity", CoInitializeSecurity(IntPtr.Zero, -1, IntPtr.Zero, IntPtr.Zero, 1, 3, IntPtr.Zero, 0, IntPtr.Zero));
        uint pid = uint.Parse(args[0]); string filtro = args[1], modo = args.Length > 2 ? args[2] : "";
        bool derrubar = modo == "derrubar";
        IRemoteDebugApplication app = null;
        var depurador = new Depurador();
        int resultado = 1;
        try {
            app = ObterAplicacao(pid, filtro);
            if (app == null) { Saida.Escrever("RESULTADO: nenhuma aplicação do filtro no processo {0}.", pid); return 2; }
            if (modo == "listar") { app = null; return 0; }
            if (modo == "recuperar") { Recuperar(app); app = null; return 0; }
            if (!Saida.Ok("ConnectDebugger", app.ConnectDebugger(depurador))) return 3;

            IDebugDocumentText texto = null;
            for (int i = 0; i < 20 && texto == null; i++) { texto = Procurar(app, "simples.asp", i == 0); if (texto == null) { if (i == 3) Pedir("requisição para carregar o documento"); Thread.Sleep(300); } }
            if (texto == null) { Saida.Escrever("Documento não encontrado; tento CauseBreak."); Saida.Ok("CauseBreak", app.CauseBreak()); }
            else if (!Marcar(texto)) return 4;

            Pedir("requisição com breakpoint");
            if (!depurador.Parou.WaitOne(15000)) { Saida.Escrever("RESULTADO: o script não parou."); return 5; }
            Mostrar(depurador.Parada);
            if (derrubar) { Saida.Escrever("Encerrando à força, com a página parada."); Process.GetCurrentProcess().Kill(); }
            Saida.Ok("ResumeFromBreakPoint", app.ResumeFromBreakPoint(depurador.Parada, 1, 0));
            Thread.Sleep(2000);
            resultado = 0;
            Saida.Escrever("RESULTADO: fluxo completo.");
        }
        catch (Exception e) { Saida.Escrever("EXCEÇÃO: {0}", e); }
        finally {
            if (app != null) try { Saida.Ok("DisconnectDebugger", app.DisconnectDebugger()); } catch (Exception e) { Saida.Escrever("Desconectar: {0}", e.Message); }
        }
        return resultado;
    }

    internal static void Pedir(string nome, string endereco = Pagina) {
        var tarefa = new Thread(() => {
            try {
                var pedido = (HttpWebRequest)WebRequest.Create(endereco); pedido.Proxy = null; pedido.Timeout = 40000;
                using (var resposta = pedido.GetResponse()) using (var leitor = new StreamReader(resposta.GetResponseStream())) Saida.Escrever("{0}: '{1}'", nome, leitor.ReadToEnd().Trim());
            }
            catch (Exception e) { Saida.Escrever("{0}: falhou, {1}", nome, e.Message); }
        });
        tarefa.IsBackground = true; tarefa.Start();
    }

    internal static IRemoteDebugApplication ObterAplicacao(uint pid, string filtro) {
        var provedor = (IDebugProgramProvider2)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("170EC3FC-4E80-40AB-A85A-55900C7C70DE")));
        IntPtr motor = Marshal.AllocCoTaskMem(16);
        Marshal.Copy(new Guid("F200A7E7-DEA5-11D0-B854-00A0244A1DE2").ToByteArray(), 0, motor, 16);
        var processo = new IdProcesso { tipo = 0, pid = pid };
        IRemoteDebugApplication achada = null;
        // 0x12 = PFLAG_GET_PROGRAM_NODES | PFLAG_DEBUGGEE. Sem PFLAG_DEBUGGEE, UnmarshalDebuggeeInterface devolve E_FAIL.
        foreach (uint quantidade in new uint[] { 1, 0 }) {
            DadosProcesso dados;
            int hr = provedor.GetProviderProcessData(0x12, IntPtr.Zero, processo, new ListaGuids { quantidade = quantidade, itens = quantidade == 0 ? IntPtr.Zero : motor }, out dados);
            Saida.Escrever("GetProviderProcessData (filtro de motor: {0}): 0x{1:X8}, campos {2}, programas {3}", quantidade, hr, dados.campos, dados.nos.quantidade);
            if (hr < 0) continue;
            for (int i = 0; i < dados.nos.quantidade; i++) {
                object no = Marshal.GetObjectForIUnknown(Marshal.ReadIntPtr(dados.nos.itens, i * IntPtr.Size));
                var comInterface = no as IDebugProviderProgramNode2;
                if (comInterface == null) { Saida.Escrever("programa {0}: sem IDebugProviderProgramNode2", i); continue; }
                var programa = no as IDebugProgramNode2; string titulo, nomeMotor; Guid idMotor; IdProcesso hospedeiro;
                int h1 = programa.GetProgramName(out titulo), h2 = programa.GetEngineInfo(out nomeMotor, out idMotor), h3 = programa.GetHostPid(out hospedeiro);
                Saida.Escrever("programa {0}: título '{1}' (0x{2:X8}), motor {3} {4} (0x{5:X8}), pid {6} (0x{7:X8})", i, titulo, h1, nomeMotor, idMotor, h2, hospedeiro.pid, h3);
                Guid iid = typeof(IRemoteDebugApplication).GUID; IntPtr ponteiro;
                hr = comInterface.UnmarshalDebuggeeInterface(ref iid, out ponteiro);
                if (hr < 0) { Saida.Escrever("programa {0}: UnmarshalDebuggeeInterface 0x{1:X8}", i, hr); continue; }
                var app = (IRemoteDebugApplication)Marshal.GetObjectForIUnknown(ponteiro);
                string nome; hr = app.GetName(out nome);
                Saida.Escrever("programa {0}: '{1}' (0x{2:X8})", i, nome, hr);
                if (achada == null && nome != null && nome.Replace((char)92, '/').IndexOf(filtro, StringComparison.OrdinalIgnoreCase) >= 0) achada = app;
            }
            if (achada != null) break;
        }
        return achada;
    }

    // Depois que um depurador morre com a página parada, a sessão dele continua presa à aplicação.
    internal static void Recuperar(IRemoteDebugApplication app) {
        IApplicationDebugger antigo; int hr = app.GetDebugger(out antigo);
        Saida.Escrever("GetDebugger: 0x{0:X8}, há depurador: {1}", hr, antigo != null);
        IEnumRemoteDebugApplicationThreads lista; IRemoteDebugApplicationThread thread, parada = null; uint obtidos;
        if (Saida.Ok("EnumThreads", app.EnumThreads(out lista)) && lista != null)
            while (lista.Next(1, out thread, out obtidos) == 0 && obtidos == 1) {
                uint id, estado; IEnumDebugStackFrames quadros; QuadroPilha q; uint n = 0;
                thread.GetSystemThreadId(out id); thread.GetState(out estado);
                int pilha = thread.EnumStackFrames(out quadros); if (pilha >= 0 && quadros != null) quadros.Next(1, out q, out n);
                Saida.Escrever("thread {0}: estado 0x{1:X}, pilha 0x{2:X8}, tem quadro: {3}", id, estado, pilha, n == 1);
                if (n == 1) parada = thread;
            }
        Saida.Ok("DisconnectDebugger", app.DisconnectDebugger());
        if (parada != null) Saida.Ok("ResumeFromBreakPoint após desconectar", app.ResumeFromBreakPoint(parada, 1, 0));
        var novo = new Depurador();
        if (Saida.Ok("ConnectDebugger", app.ConnectDebugger(novo))) {
            if (parada != null) Saida.Ok("ResumeFromBreakPoint após reconectar", app.ResumeFromBreakPoint(parada, 1, 0));
            Thread.Sleep(300);
            Saida.Ok("DisconnectDebugger", app.DisconnectDebugger());
        }
    }

    static IDebugDocumentText Procurar(IRemoteDebugApplication app, string arquivo, bool listar) {
        IDebugApplicationNode raiz;
        if (app.GetRootNode(out raiz) < 0 || raiz == null) return null;
        return Percorrer(raiz, arquivo, 0, listar);
    }

    static IDebugDocumentText Percorrer(IDebugApplicationNode no, string arquivo, int nivel, bool listar) {
        string nome; no.GetName(1, out nome);
        if (listar) Saida.Escrever("nó {0}{1}", new string(' ', nivel * 2), nome);
        object documento;
        if (nome != null && nome.EndsWith(arquivo, StringComparison.OrdinalIgnoreCase) && no.GetDocument(out documento) >= 0) {
            var texto = documento as IDebugDocumentText;
            if (texto != null) { Saida.Escrever("Documento: {0}", nome); return texto; }
        }
        IEnumDebugApplicationNodes filhos;
        if (no.EnumChildren(out filhos) < 0 || filhos == null) return null;
        IDebugApplicationNode filho; uint obtidos;
        while (filhos.Next(1, out filho, out obtidos) == 0 && obtidos == 1) { var achado = Percorrer(filho, arquivo, nivel + 1, listar); if (achado != null) return achado; }
        return null;
    }

    static bool Marcar(IDebugDocumentText texto) {
        uint posicao; IDebugDocumentContext contexto; IEnumDebugCodeContexts codigos; IDebugCodeContext codigo; uint obtidos;
        if (!Saida.Ok("GetPositionOfLine", texto.GetPositionOfLine(LinhaBreakpoint - 1, out posicao))) return false;
        if (!Saida.Ok("GetContextOfPosition", texto.GetContextOfPosition(posicao, 1, out contexto))) return false;
        if (!Saida.Ok("EnumCodeContexts", contexto.EnumCodeContexts(out codigos)) || codigos == null) return false;
        int marcados = 0;
        while (codigos.Next(1, out codigo, out obtidos) == 0 && obtidos == 1) if (Saida.Ok("SetBreakPoint", codigo.SetBreakPoint(2))) marcados++;
        Saida.Escrever("Breakpoints marcados: {0}", marcados);
        return marcados > 0;
    }

    static void Mostrar(IRemoteDebugApplicationThread thread) {
        IEnumDebugStackFrames quadros; QuadroPilha q; uint obtidos;
        if (!Saida.Ok("EnumStackFrames", thread.EnumStackFrames(out quadros))) return;
        while (quadros.Next(1, out q, out obtidos) == 0 && obtidos == 1) {
            string descricao; q.quadro.GetDescriptionString(1, out descricao);
            IDebugCodeContext codigo; IDebugDocumentContext contexto; object documento; uint posicao, tamanho, linha = 0, coluna; string nome = "?";
            if (q.quadro.GetCodeContext(out codigo) >= 0 && codigo.GetDocumentContext(out contexto) >= 0 && contexto.GetDocument(out documento) >= 0) {
                var texto = documento as IDebugDocumentText;
                if (texto != null) { texto.GetName(1, out nome); if (texto.GetPositionOfContext(contexto, out posicao, out tamanho) >= 0) texto.GetLineOfPosition(posicao, out linha, out coluna); }
            }
            Saida.Escrever("PARADO em {0}, linha {1}, quadro '{2}'", nome, linha + 1, descricao);
            var expressoes = q.quadro as IDebugExpressionContext;
            if (expressoes == null) { Saida.Escrever("O quadro não avalia expressões."); continue; }
            IDebugExpression expressao;
            if (!Saida.Ok("ParseLanguageText", expressoes.ParseLanguageText("contador", 10, "", 1, out expressao))) continue;
            Saida.Ok("Start", expressao.Start(IntPtr.Zero));
            for (int i = 0; i < 50 && expressao.QueryIsComplete() != 0; i++) Thread.Sleep(50);
            int hr; string valor; expressao.GetResultAsString(out hr, out valor);
            Saida.Escrever("contador = {0} (0x{1:X8})", valor, hr);
        }
    }
}
