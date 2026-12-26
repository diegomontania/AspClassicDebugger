using AspDepurador.Nucleo;

namespace AspDepurador.Plugin;

/// <summary>Textos das janelas do plugin.</summary>
internal static class TextosDoPlugin
{
    public static string EscolherSite => Idioma.Escolher("Choose IIS Site", "Escolher site do IIS", "Elegir sitio de IIS", "Choisir le site IIS", "选择 IIS 站点");
    public static string QualSite => Idioma.Escolher(
        "Which site runs the pages in this folder?",
        "Qual site executa as páginas desta pasta?",
        "¿Qué sitio ejecuta las páginas de esta carpeta?",
        "Quel site exécute les pages de ce dossier ?",
        "哪个站点运行此文件夹中的页面？");
    public static string UsarSite => Idioma.Escolher("Use This Site", "Usar este site", "Usar este sitio", "Utiliser ce site", "使用此站点");
    public static string Cancelar => Idioma.Escolher("Cancel", "Cancelar", "Cancelar", "Annuler", "取消");
    public static string DepuracaoDesligada => Idioma.Escolher("ASP debugging off", "depuração ASP desligada", "depuración ASP desactivada", "débogage ASP désactivé", "ASP 调试已关闭");

    public static string AbraUmaPasta => Idioma.Escolher(
        "Open the site's folder or one of its files before debugging.",
        "Abra a pasta do site ou um arquivo dele antes de depurar.",
        "Abra la carpeta del sitio o uno de sus archivos antes de depurar.",
        "Ouvrez le dossier du site ou l'un de ses fichiers avant de déboguer.",
        "调试前请打开站点文件夹或其中的文件。");

    public static string LigarDepuracao(string site) => Idioma.Escolher(
        $"ASP debugging is off on site \"{site}\". Turn it on now?\n\nIIS restarts the site's application, and its open sessions are lost. The option stays on until you turn it off in this menu. Meanwhile, a script error with no debugger connected can open the Just-In-Time Debugger window and leave the page waiting.",
        $"A depuração ASP está desligada no site \"{site}\". Ligar agora?\n\nO IIS reinicia a aplicação do site, e as sessões abertas nele se perdem. A opção continua ligada até você desligá-la neste menu. Enquanto isso, um erro de script sem o depurador conectado pode abrir a janela do Just-In-Time Debugger e deixar a página esperando.",
        $"La depuración ASP está desactivada en el sitio \"{site}\". ¿Activarla ahora?\n\nIIS reinicia la aplicación del sitio y se pierden las sesiones abiertas. La opción seguirá activa hasta que la desactive en este menú. Mientras tanto, un error de script sin un depurador conectado puede abrir la ventana del depurador Just-In-Time y dejar la página en espera.",
        $"Le débogage ASP est désactivé sur le site \"{site}\". L'activer maintenant ?\n\nIIS redémarre l'application du site et les sessions ouvertes sont perdues. L'option reste active jusqu'à ce que vous la désactiviez dans ce menu. En attendant, une erreur de script sans débogueur connecté peut ouvrir la fenêtre du débogueur juste-à-temps et laisser la page en attente.",
        $"站点 \"{site}\" 的 ASP 调试已关闭。现在打开吗？\n\nIIS 将重启该站点的应用程序，已打开的会话会丢失。此选项会一直保持打开，直到您在此菜单中将其关闭。在此期间，如果没有连接调试器，脚本错误可能会弹出实时调试器窗口，并使页面一直等待。");

    public static string ConfirmarDesligar(string site) => Idioma.Escolher(
        $"Turn off ASP debugging on site \"{site}\"?\n\nIIS restarts the site's application, and its open sessions are lost.",
        $"Desligar a depuração ASP no site \"{site}\"?\n\nO IIS reinicia a aplicação do site, e as sessões abertas nele se perdem.",
        $"¿Desactivar la depuración ASP en el sitio \"{site}\"?\n\nIIS reinicia la aplicación del sitio y se pierden las sesiones abiertas.",
        $"Désactiver le débogage ASP sur le site \"{site}\" ?\n\nIIS redémarre l'application du site et les sessions ouvertes sont perdues.",
        $"关闭站点 \"{site}\" 的 ASP 调试吗？\n\nIIS 将重启该站点的应用程序，已打开的会话会丢失。");

    public static string NenhumaPresa(string site) => Idioma.Escolher(
        $"No stuck pages on site \"{site}\".",
        $"Nenhuma página presa no site \"{site}\".",
        $"No hay páginas bloqueadas en el sitio \"{site}\".",
        $"Aucune page bloquée sur le site \"{site}\".",
        $"站点 \"{site}\" 没有卡住的页面。");

    public static string Liberadas(string site, int quantidade) => Idioma.Escolher(
        $"Pages released on site \"{site}\": {quantidade}. They ran to the end.",
        $"Páginas liberadas no site \"{site}\": {quantidade}. Elas seguiram até o fim.",
        $"Páginas liberadas en el sitio \"{site}\": {quantidade}. Continuaron hasta el final.",
        $"Pages libérées sur le site \"{site}\" : {quantidade}. Elles ont continué jusqu'à la fin.",
        $"站点 \"{site}\" 已释放的页面数：{quantidade}。这些页面已继续执行到结束。");
}
