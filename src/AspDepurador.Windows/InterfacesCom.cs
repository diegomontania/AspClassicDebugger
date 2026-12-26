using System;
using System.Runtime.InteropServices;

namespace AspDepurador.Windows;

// Interfaces públicas do Windows SDK (activdbg.idl, dbgprop.idl, ocidl.h) e do pacote Microsoft.VisualStudio.Interop.
// São públicas porque o .NET não atende chamadas COM a tipos internos: o ASP deixaria de nos avisar.
// A ordem dos métodos é a da tabela COM: não reordenar. Os métodos depois do último usado foram omitidos.

[ComImport, Guid("1959530a-8e53-4e09-ad11-1b7334811cad"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDebugProgramProvider2
{
    [PreserveSig] int GetProviderProcessData(uint opcoes, IntPtr porta, IdProcesso processo, ListaCom motores, out DadosProcesso dados);
}

[ComImport, Guid("afdba726-047a-4b83-b8c7-d812fe9caa5c"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDebugProviderProgramNode2
{
    [PreserveSig] int UnmarshalDebuggeeInterface(ref Guid iid, out IntPtr objeto);
}

[ComImport, Guid("51973C30-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IRemoteDebugApplication
{
    [PreserveSig] int ResumeFromBreakPoint(IRemoteDebugApplicationThread thread, int acao, int acaoDeErro);
    [PreserveSig] int CauseBreak();
    [PreserveSig] int ConnectDebugger(IApplicationDebugger depurador);
    [PreserveSig] int DisconnectDebugger();
    [PreserveSig] int GetDebugger(out IApplicationDebugger? depurador);
    [PreserveSig] int CreateInstanceAtApplication(ref Guid clsid, IntPtr externo, uint contexto, ref Guid iid, out IntPtr objeto);
    [PreserveSig] int QueryAlive();
    [PreserveSig] int EnumThreads(out IEnumRemoteDebugApplicationThreads? threads);
    [PreserveSig] int GetName([MarshalAs(UnmanagedType.BStr)] out string nome);
    [PreserveSig] int GetRootNode(out IDebugApplicationNode? raiz);
}

[ComImport, Guid("51973C37-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IRemoteDebugApplicationThread
{
    [PreserveSig] int GetSystemThreadId(out uint id);
    [PreserveSig] int GetApplication(out IRemoteDebugApplication aplicacao);
    [PreserveSig] int EnumStackFrames(out IEnumDebugStackFrames? quadros);
}

[ComImport, Guid("51973C3c-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IEnumRemoteDebugApplicationThreads
{
    [PreserveSig] int Next(uint pedir, out IRemoteDebugApplicationThread thread, out uint obtidos);
}

[ComImport, Guid("51973C2a-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IApplicationDebugger
{
    [PreserveSig] int QueryAlive();
    [PreserveSig] int CreateInstanceAtDebugger(ref Guid clsid, IntPtr externo, uint contexto, ref Guid iid, out IntPtr objeto);
    [PreserveSig] int onDebugOutput([MarshalAs(UnmanagedType.LPWStr)] string texto);
    [PreserveSig] int onHandleBreakPoint(IRemoteDebugApplicationThread thread, int motivo, IntPtr erro);
    [PreserveSig] int onClose();
    [PreserveSig] int onDebuggerEvent(ref Guid iid, IntPtr objeto);
}

/// <summary>IActiveScriptError: o que o motor de script informa sobre o erro.</summary>
[ComImport, Guid("EAE1BA61-A4ED-11cf-8F20-00805F2CD064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IErroDoScript
{
    [PreserveSig] int GetExceptionInfo(out System.Runtime.InteropServices.ComTypes.EXCEPINFO info);
}

[ComImport, Guid("51973C34-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDebugApplicationNode
{
    [PreserveSig] int GetName(int tipo, [MarshalAs(UnmanagedType.BStr)] out string nome);
    [PreserveSig] int GetDocumentClassId(out Guid clsid);
    [PreserveSig] int GetDocument([MarshalAs(UnmanagedType.IUnknown)] out object? documento);
    [PreserveSig] int EnumChildren(out IEnumDebugApplicationNodes? filhos);
}

[ComImport, Guid("51973C3a-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IEnumDebugApplicationNodes
{
    [PreserveSig] int Next(uint pedir, out IDebugApplicationNode no, out uint obtidos);
}

[ComImport, Guid("51973C35-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDebugApplicationNodeEvents
{
    [PreserveSig] int onAddChild(IDebugApplicationNode filho);
    [PreserveSig] int onRemoveChild(IDebugApplicationNode filho);
    [PreserveSig] int onDetach();
    [PreserveSig] int onAttach(IDebugApplicationNode pai);
}

[ComImport, Guid("51973C22-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDebugDocumentText
{
    [PreserveSig] int GetName(int tipo, [MarshalAs(UnmanagedType.BStr)] out string nome);
    [PreserveSig] int GetDocumentClassId(out Guid clsid);
    [PreserveSig] int GetDocumentAttributes(out uint atributos);
    [PreserveSig] int GetSize(out uint linhas, out uint caracteres);
    [PreserveSig] int GetPositionOfLine(uint linha, out uint posicao);
    [PreserveSig] int GetLineOfPosition(uint posicao, out uint linha, out uint coluna);
    [PreserveSig] int GetText(uint posicao, IntPtr texto, IntPtr atributos, ref uint quantidade, uint maximo);
    [PreserveSig] int GetPositionOfContext(IDebugDocumentContext contexto, out uint posicao, out uint quantidade);
    [PreserveSig] int GetContextOfPosition(uint posicao, uint quantidade, out IDebugDocumentContext? contexto);
}

[ComImport, Guid("51973C28-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDebugDocumentContext
{
    [PreserveSig] int GetDocument([MarshalAs(UnmanagedType.IUnknown)] out object? documento);
    [PreserveSig] int EnumCodeContexts(out IEnumDebugCodeContexts? contextos);
}

[ComImport, Guid("51973C1d-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IEnumDebugCodeContexts
{
    [PreserveSig] int Next(uint pedir, out IDebugCodeContext contexto, out uint obtidos);
}

[ComImport, Guid("51973C13-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDebugCodeContext
{
    [PreserveSig] int GetDocumentContext(out IDebugDocumentContext? contexto);
    [PreserveSig] int SetBreakPoint(int estado);
}

[ComImport, Guid("51973C1e-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IEnumDebugStackFrames
{
    [PreserveSig] int Next(uint pedir, out DescritorDeQuadro quadro, out uint obtidos);
}

[ComImport, Guid("51973C17-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDebugStackFrame
{
    [PreserveSig] int GetCodeContext(out IDebugCodeContext? contexto);
    [PreserveSig] int GetDescriptionString(int longa, [MarshalAs(UnmanagedType.BStr)] out string descricao);
    [PreserveSig] int GetLanguageString(int longa, [MarshalAs(UnmanagedType.BStr)] out string linguagem);
    [PreserveSig] int GetThread(out IntPtr thread);
    [PreserveSig] int GetDebugProperty(out IDebugProperty? propriedade);
}

[ComImport, Guid("51973C15-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDebugExpressionContext
{
    [PreserveSig]
    int ParseLanguageText(
        [MarshalAs(UnmanagedType.LPWStr)] string codigo,
        uint baseNumerica,
        [MarshalAs(UnmanagedType.LPWStr)] string delimitador,
        uint opcoes,
        out IDebugExpression? expressao);
}

[ComImport, Guid("51973C14-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDebugExpression
{
    [PreserveSig] int Start(IntPtr aviso);
    [PreserveSig] int Abort();
    [PreserveSig] int QueryIsComplete();
    [PreserveSig] int GetResultAsString(out int resultado, [MarshalAs(UnmanagedType.BStr)] out string texto);
    [PreserveSig] int GetResultAsDebugProperty(out int resultado, out IDebugProperty? propriedade);
}

[ComImport, Guid("51973C50-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDebugProperty
{
    [PreserveSig] int GetPropertyInfo(uint campos, uint baseNumerica, out InfoDePropriedade info);
    [PreserveSig] int GetExtendedInfo(uint quantidade, IntPtr guids, IntPtr valores);
    [PreserveSig] int SetValueAsString([MarshalAs(UnmanagedType.LPWStr)] string valor, uint baseNumerica);
    [PreserveSig] int EnumMembers(uint campos, uint baseNumerica, ref Guid filtro, out IEnumDebugPropertyInfo? membros);
}

[ComImport, Guid("51973C51-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IEnumDebugPropertyInfo
{
    [PreserveSig] int Next(uint pedir, [In, Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] InfoDePropriedade[] itens, out uint obtidos);
}

[StructLayout(LayoutKind.Sequential)]
public struct IdProcesso
{
    public uint Tipo;
    public uint Pid;
    public Guid Guid;
    public uint Reservado;
}

[StructLayout(LayoutKind.Sequential)]
public struct ListaCom
{
    public uint Quantidade;
    public IntPtr Itens;
}

[StructLayout(LayoutKind.Sequential)]
public struct DadosProcesso
{
    public uint Campos;
    public ListaCom Programas;
    public int TemDepurador;
}

[StructLayout(LayoutKind.Sequential)]
public struct DescritorDeQuadro
{
    [MarshalAs(UnmanagedType.Interface)] public IDebugStackFrame Quadro;
    public uint Minimo;
    public uint Limite;
    public int EhFinal;
    [MarshalAs(UnmanagedType.IUnknown)] public object? ObjetoFinal;
}

[StructLayout(LayoutKind.Sequential)]
public struct InfoDePropriedade
{
    public uint CamposValidos;
    [MarshalAs(UnmanagedType.BStr)] public string? Nome;
    [MarshalAs(UnmanagedType.BStr)] public string? Tipo;
    [MarshalAs(UnmanagedType.BStr)] public string? Valor;
    [MarshalAs(UnmanagedType.BStr)] public string? NomeCompleto;
    public uint Atributos;
    [MarshalAs(UnmanagedType.Interface)] public IDebugProperty? Propriedade;
}
