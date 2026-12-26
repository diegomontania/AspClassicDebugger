using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace AspDepurador.Windows;

/// <summary>Define quem pode chamar este processo por COM. Precisa rodar antes de qualquer outra chamada COM.</summary>
public static class SegurancaCom
{
    /// <summary>Só o sistema, os administradores e as identidades dos pools do IIS (IIS_IUSRS), e só na própria máquina.</summary>
    private const string QuemPodeChamar = "O:BAG:BAD:(A;;CCDC;;;SY)(A;;CCDC;;;BA)(A;;CCDC;;;S-1-5-32-568)";
    private const uint NivelConectar = 2;
    private const uint RepresentacaoImpersonar = 3;

    public static void Configurar()
    {
        if (!ConvertStringSecurityDescriptorToSecurityDescriptor(QuemPodeChamar, 1, out IntPtr relativo, IntPtr.Zero))
        {
            throw new Win32Exception();
        }

        // O COM exige o descritor no formato absoluto. A memória precisa durar enquanto o processo existir.
        int tamanho = 0, dacl = 0, sacl = 0, dono = 0, grupo = 0;
        MakeAbsoluteSD(relativo, IntPtr.Zero, ref tamanho, IntPtr.Zero, ref dacl, IntPtr.Zero, ref sacl, IntPtr.Zero, ref dono, IntPtr.Zero, ref grupo);
        IntPtr absoluto = Marshal.AllocHGlobal(tamanho);
        bool converteu = MakeAbsoluteSD(
            relativo,
            absoluto, ref tamanho,
            Marshal.AllocHGlobal(dacl), ref dacl,
            Marshal.AllocHGlobal(Math.Max(sacl, 1)), ref sacl,
            Marshal.AllocHGlobal(dono), ref dono,
            Marshal.AllocHGlobal(grupo), ref grupo);
        if (!converteu)
        {
            throw new Win32Exception();
        }

        Marshal.ThrowExceptionForHR(CoInitializeSecurity(absoluto, -1, IntPtr.Zero, IntPtr.Zero, NivelConectar, RepresentacaoImpersonar, IntPtr.Zero, 0, IntPtr.Zero));
    }

    [DllImport("ole32.dll")]
    private static extern int CoInitializeSecurity(IntPtr descritor, int quantidade, IntPtr servicos, IntPtr reservado1, uint autenticacao, uint representacao, IntPtr lista, uint capacidades, IntPtr reservado3);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool ConvertStringSecurityDescriptorToSecurityDescriptor(string texto, uint revisao, out IntPtr descritor, IntPtr tamanho);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool MakeAbsoluteSD(IntPtr relativo, IntPtr absoluto, ref int tamanho, IntPtr dacl, ref int tamanhoDacl, IntPtr sacl, ref int tamanhoSacl, IntPtr dono, ref int tamanhoDono, IntPtr grupo, ref int tamanhoGrupo);
}
