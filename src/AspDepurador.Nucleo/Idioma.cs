using System;
using System.Globalization;
using System.Runtime.InteropServices;

namespace AspDepurador.Nucleo;

/// <summary>
/// Idioma dos textos mostrados ao usuário: o do Windows, ou inglês quando não há tradução.
/// Este arquivo também é compilado no plugin, que não depende do núcleo.
/// </summary>
internal static class Idioma
{
    /// <summary>Força um idioma ("pt", "es", "fr", "zh" ou "en"). O adaptador herda a variável do Visual Studio.</summary>
    public const string Variavel = "ASPCLASSICDEBUGGER_LANG";

    /// <summary>Código de duas letras.</summary>
    public static string Atual { get; set; } = Detectar();

    /// <summary>Exigir todas as traduções aqui impede que um texto novo fique sem alguma delas.</summary>
    public static string Escolher(string ingles, string portugues, string espanhol, string frances, string chines)
    {
        switch (Atual)
        {
            case "pt":
                return portugues;
            case "es":
                return espanhol;
            case "fr":
                return frances;
            case "zh":
                return chines;
            default:
                return ingles;
        }
    }

    /// <summary>Converte "pt-BR" em "pt", por exemplo.</summary>
    public static string Reduzir(string nome) => nome.Split('-', '_')[0].ToLowerInvariant();

    private static string Detectar()
    {
        string? forcado = Environment.GetEnvironmentVariable(Variavel);
        if (!string.IsNullOrWhiteSpace(forcado))
        {
            return Reduzir(forcado!.Trim());
        }

        try
        {
            // Dentro do Visual Studio, CurrentUICulture é o idioma dele, e não o do Windows.
            return Reduzir(CultureInfo.GetCultureInfo(GetUserDefaultUILanguage()).Name);
        }
        catch (CultureNotFoundException)
        {
            return "en";
        }
    }

    [DllImport("kernel32.dll")]
    private static extern ushort GetUserDefaultUILanguage();
}

/// <summary>Nomes dos itens do menu. As mensagens do adaptador citam alguns deles.</summary>
internal static class TextosDoMenu
{
    public static string Depurar => Idioma.Escolher("Debug ASP Classic", "Depurar ASP clássico", "Depurar ASP clásico", "Déboguer ASP classique", "调试 ASP Classic");
    public static string EscolherSite => Idioma.Escolher("Choose IIS Site...", "Escolher site do IIS...", "Elegir sitio de IIS...", "Choisir le site IIS...", "选择 IIS 站点...");
    public static string LiberarPagina => Idioma.Escolher("Release Stuck ASP Page", "Liberar página ASP presa", "Liberar página ASP bloqueada", "Libérer la page ASP bloquée", "释放卡住的 ASP 页面");
    public static string DesligarDepuracao => Idioma.Escolher("Turn Off ASP Debugging on Site", "Desligar depuração ASP no site", "Desactivar depuración ASP en el sitio", "Désactiver le débogage ASP du site", "关闭站点的 ASP 调试");
}
