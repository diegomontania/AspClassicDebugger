namespace AspDepurador.Nucleo;

/// <summary>Mensagens do adaptador que o usuário vê no Visual Studio. As que só vão para o log ficam em português.</summary>
public static class Textos
{
    // ---- sessão

    public static string Conectado => Idioma.Escolher(
        "Connected to the site. Open the page in your browser.",
        "Conectado ao site. Abra a página no navegador.",
        "Conectado al sitio. Abra la página en el navegador.",
        "Connecté au site. Ouvrez la page dans le navigateur.",
        "已连接到站点。请在浏览器中打开页面。");

    public static string AguardandoSite => Idioma.Escolher(
        "The site is not running yet. Open any of its pages to start it.",
        "O site ainda não está no ar. Abra qualquer página dele para começar.",
        "El sitio aún no está en ejecución. Abra cualquiera de sus páginas para iniciarlo.",
        "Le site n'est pas encore démarré. Ouvrez l'une de ses pages pour le lancer.",
        "站点尚未运行。请打开站点的任意页面以启动它。");

    public static string SiteSaiuDoAr => Idioma.Escolher(
        "The site stopped (application pool recycled?). Breakpoints will work again when it comes back.",
        "O site saiu do ar (pool reciclado?). Os breakpoints voltam a valer quando ele retornar.",
        "El sitio se detuvo (¿se recicló el grupo de aplicaciones?). Los puntos de interrupción volverán a funcionar cuando regrese.",
        "Le site s'est arrêté (pool d'applications recyclé ?). Les points d'arrêt fonctionneront de nouveau à son retour.",
        "站点已停止（应用程序池被回收？）。站点恢复后断点将重新生效。");

    public static string NaoRetomou => Idioma.Escolher(
        "ASP did not resume the page. Try again or stop debugging.",
        "O ASP não retomou a página. Tente de novo ou encerre a depuração.",
        "ASP no reanudó la página. Inténtelo de nuevo o detenga la depuración.",
        "ASP n'a pas repris la page. Réessayez ou arrêtez le débogage.",
        "ASP 未能继续执行页面。请重试或停止调试。");

    public static string NenhumSite => Idioma.Escolher(
        "No IIS site was chosen.",
        "Nenhum site do IIS foi escolhido.",
        "No se eligió ningún sitio de IIS.",
        "Aucun site IIS n'a été choisi.",
        "未选择 IIS 站点。");

    public static string NaoComecou => Idioma.Escolher(
        "Debugging has not started yet.",
        "A depuração ainda não começou.",
        "La depuración aún no ha comenzado.",
        "Le débogage n'a pas encore commencé.",
        "调试尚未开始。");

    public static string NenhumaPaginaAberta => Idioma.Escolher(
        "No page of the site is open.",
        "Nenhuma página do site está aberta.",
        "No hay ninguna página del sitio abierta.",
        "Aucune page du site n'est ouverte.",
        "站点没有打开的页面。");

    public static string NenhumaPaginaParada => Idioma.Escolher(
        "No page is stopped.",
        "Nenhuma página está parada.",
        "No hay ninguna página detenida.",
        "Aucune page n'est arrêtée.",
        "没有已暂停的页面。");

    public static string ParadaTerminou => Idioma.Escolher(
        "This stop has already ended.",
        "Esta parada já terminou.",
        "Esta pausa ya terminó.",
        "Cet arrêt est déjà terminé.",
        "此次暂停已结束。");

    public static string PaginaAsp => Idioma.Escolher("ASP page", "Página ASP", "Página ASP", "Page ASP", "ASP 页面");

    public static string Globais => Idioma.Escolher("Globals", "Globais", "Globales", "Globales", "全局变量");

    public static string FalhaEncerrou(string detalhe) => Idioma.Escolher(
        $"Debugging stopped because of a failure ({detalhe}).",
        $"A depuração foi encerrada por uma falha ({detalhe}).",
        $"La depuración terminó por un error ({detalhe}).",
        $"Le débogage s'est arrêté à cause d'une erreur ({detalhe}).",
        $"调试因故障而停止（{detalhe}）。");

    public static string FalhaNoPedido(string detalhe) => Idioma.Escolher(
        $"The request failed ({detalhe}).",
        $"Falha ao atender o pedido ({detalhe}).",
        $"La solicitud falló ({detalhe}).",
        $"La demande a échoué ({detalhe}).",
        $"请求失败（{detalhe}）。");

    public static string PedidoNaoSuportado(string comando) => Idioma.Escolher(
        $"Unsupported request: {comando}",
        $"Pedido não suportado: {comando}",
        $"Solicitud no admitida: {comando}",
        $"Demande non prise en charge : {comando}",
        $"不支持的请求：{comando}");

    public static string PedidoSemQuadro => Idioma.Escolher(
        "The request has no stack frame.",
        "Pedido sem quadro da pilha.",
        "La solicitud no indica un marco de pila.",
        "La demande n'indique pas de frame de pile.",
        "请求缺少堆栈帧。");

    public static string ParadaSemErro => Idioma.Escolher(
        "The page did not stop because of an error.",
        "A página não parou por causa de um erro.",
        "La página no se detuvo por un error.",
        "La page ne s'est pas arrêtée à cause d'une erreur.",
        "页面不是因错误而暂停的。");

    public static string ErroDeExecucao(string? documento, int? linha) => Idioma.Escolher(
        $"Runtime error in {documento}, line {linha}",
        $"Erro de execução em {documento}, linha {linha}",
        $"Error de ejecución en {documento}, línea {linha}",
        $"Erreur d'exécution dans {documento}, ligne {linha}",
        $"运行时错误：{documento}，第 {linha} 行");

    // ---- breakpoints

    public static string BreakpointPendente => Idioma.Escolher(
        "Not active yet: the page has not been opened in this session, or the line has no code.",
        "Ainda não ativo: a página não foi aberta nesta sessão ou a linha não tem código.",
        "Aún no está activo: la página no se ha abierto en esta sesión o la línea no tiene código.",
        "Pas encore actif : la page n'a pas été ouverte dans cette session ou la ligne ne contient pas de code.",
        "尚未激活：此会话中未打开该页面，或该行没有代码。");

    public static string BreakpointSemArquivo => Idioma.Escolher(
        "The breakpoint has no file.",
        "Breakpoint sem arquivo.",
        "El punto de interrupción no tiene archivo.",
        "Le point d'arrêt n'a pas de fichier.",
        "断点没有对应的文件。");

    public static string ArquivoDesconhecido(string nome) => Idioma.Escolher(
        $"Could not tell which file matches \"{nome}\". Breakpoints in files with that name may not stop on this page.",
        $"Não foi possível saber qual arquivo corresponde a \"{nome}\". Os breakpoints em arquivos com esse nome podem não parar nesta página.",
        $"No se pudo determinar qué archivo corresponde a \"{nome}\". Es posible que los puntos de interrupción en archivos con ese nombre no se detengan en esta página.",
        $"Impossible de déterminer quel fichier correspond à \"{nome}\". Les points d'arrêt des fichiers portant ce nom peuvent ne pas s'arrêter sur cette page.",
        $"无法确定哪个文件对应 \"{nome}\"。同名文件中的断点可能不会在此页面停下。");

    // ---- expressões

    public static string NaoEhVariavel => Idioma.Escolher("Not a variable.", "Não é uma variável.", "No es una variable.", "Ce n'est pas une variable.", "不是变量。");

    public static string ValorNaoInformado => Idioma.Escolher(
        "ASP did not provide the value.",
        "O ASP não informou o valor.",
        "ASP no proporcionó el valor.",
        "ASP n'a pas fourni la valeur.",
        "ASP 未提供该值。");

    public static string ExpressaoInvalida => Idioma.Escolher(
        "The expression could not be parsed.",
        "Não foi possível interpretar a expressão.",
        "No se pudo interpretar la expresión.",
        "L'expression n'a pas pu être interprétée.",
        "无法解析表达式。");

    public static string ExpressaoFalhou(string codigo) => Idioma.Escolher(
        $"The expression could not be evaluated ({codigo}).",
        $"Não foi possível avaliar a expressão ({codigo}).",
        $"No se pudo evaluar la expresión ({codigo}).",
        $"L'expression n'a pas pu être évaluée ({codigo}).",
        $"无法计算表达式（{codigo}）。");

    public static string ExpressaoDemorou => Idioma.Escolher(
        "The expression took too long and was canceled.",
        "A expressão demorou demais e foi cancelada.",
        "La expresión tardó demasiado y se canceló.",
        "L'expression a pris trop de temps et a été annulée.",
        "表达式计算超时，已取消。");

    public static string ExpressaoSemValor => Idioma.Escolher(
        "The expression did not return a value.",
        "A expressão não devolveu um valor.",
        "La expresión no devolvió ningún valor.",
        "L'expression n'a renvoyé aucune valeur.",
        "表达式没有返回值。");

    // ---- conexão com o ASP

    public static string OutroDepurador => Idioma.Escolher(
        $"Another debugger is already connected to this site. Stop debugging there. If there is none, use \"{TextosDoMenu.LiberarPagina}\".",
        $"Outro depurador já está conectado a este site. Encerre a depuração nele. Se não houver nenhum, use \"{TextosDoMenu.LiberarPagina}\".",
        $"Otro depurador ya está conectado a este sitio. Detenga la depuración allí. Si no hay ninguno, use \"{TextosDoMenu.LiberarPagina}\".",
        $"Un autre débogueur est déjà connecté à ce site. Arrêtez le débogage de ce côté. S'il n'y en a aucun, utilisez \"{TextosDoMenu.LiberarPagina}\".",
        $"另一个调试器已连接到此站点。请先在那里停止调试。如果没有其他调试器，请使用 \"{TextosDoMenu.LiberarPagina}\"。");

    public static string DepuradorAtivo => Idioma.Escolher(
        "A debugger is active on this site. Stop debugging there to release the page.",
        "Há um depurador ativo neste site. Encerre a depuração nele para liberar a página.",
        "Hay un depurador activo en este sitio. Detenga la depuración allí para liberar la página.",
        "Un débogueur est actif sur ce site. Arrêtez-y le débogage pour libérer la page.",
        "此站点上有活动的调试器。请停止该调试以释放页面。");

    public static string ConexaoRecusada(string codigo) => Idioma.Escolher(
        $"ASP refused the connection ({codigo}). Recycle the site's application pool and try again.",
        $"O ASP recusou a conexão ({codigo}). Recicle o pool do site e tente de novo.",
        $"ASP rechazó la conexión ({codigo}). Recicle el grupo de aplicaciones del sitio e inténtelo de nuevo.",
        $"ASP a refusé la connexion ({codigo}). Recyclez le pool d'applications du site et réessayez.",
        $"ASP 拒绝了连接（{codigo}）。请回收站点的应用程序池后重试。");

    public static string RetomadaRecusada(string codigo) => Idioma.Escolher(
        $"ASP did not resume the page ({codigo}).",
        $"O ASP não retomou a página ({codigo}).",
        $"ASP no reanudó la página ({codigo}).",
        $"ASP n'a pas repris la page ({codigo}).",
        $"ASP 未能继续执行页面（{codigo}）。");

    // ---- IIS

    public static string ExigeAdministrador => Idioma.Escolher(
        "To debug ASP Classic, run Visual Studio as administrator. Windows does not let a standard user access the IIS process.",
        "Para depurar ASP clássico, abra o Visual Studio como administrador. O Windows não deixa um usuário comum acessar o processo do IIS.",
        "Para depurar ASP clásico, ejecute Visual Studio como administrador. Windows no permite que un usuario estándar acceda al proceso de IIS.",
        "Pour déboguer ASP classique, exécutez Visual Studio en tant qu'administrateur. Windows ne permet pas à un utilisateur standard d'accéder au processus IIS.",
        "要调试 ASP Classic，请以管理员身份运行 Visual Studio。Windows 不允许普通用户访问 IIS 进程。");

    public static string DepuracaoDesligada(string site) => Idioma.Escolher(
        $"ASP debugging is off on site \"{site}\". Turn it on with \"{TextosDoMenu.Depurar}\".",
        $"A depuração ASP está desligada no site \"{site}\". Ligue-a em \"{TextosDoMenu.Depurar}\".",
        $"La depuración ASP está desactivada en el sitio \"{site}\". Actívela con \"{TextosDoMenu.Depurar}\".",
        $"Le débogage ASP est désactivé sur le site \"{site}\". Activez-le avec \"{TextosDoMenu.Depurar}\".",
        $"站点 \"{site}\" 的 ASP 调试已关闭。请通过 \"{TextosDoMenu.Depurar}\" 打开。");

    public static string PoolDe32Bits(string pool) => Idioma.Escolher(
        $"Application pool \"{pool}\" is 32-bit. Only 64-bit pools are supported.",
        $"O pool \"{pool}\" é de 32 bits. Só pools de 64 bits são suportados.",
        $"El grupo de aplicaciones \"{pool}\" es de 32 bits. Solo se admiten grupos de 64 bits.",
        $"Le pool d'applications \"{pool}\" est en 32 bits. Seuls les pools 64 bits sont pris en charge.",
        $"应用程序池 \"{pool}\" 是 32 位的。仅支持 64 位应用程序池。");

    public static string SiteNaoExiste(string site) => Idioma.Escolher(
        $"Site \"{site}\" does not exist in IIS on this computer.",
        $"O site \"{site}\" não existe no IIS desta máquina.",
        $"El sitio \"{site}\" no existe en IIS en este equipo.",
        $"Le site \"{site}\" n'existe pas dans IIS sur cet ordinateur.",
        $"此计算机的 IIS 中不存在站点 \"{site}\"。");

    public static string IisNaoInstalado => Idioma.Escolher(
        "IIS is not installed on this computer.",
        "O IIS não está instalado nesta máquina.",
        "IIS no está instalado en este equipo.",
        "IIS n'est pas installé sur cet ordinateur.",
        "此计算机未安装 IIS。");

    public static string IisDemorou => Idioma.Escolher(
        "IIS took too long to respond.",
        "O IIS demorou demais para responder.",
        "IIS tardó demasiado en responder.",
        "IIS a mis trop de temps à répondre.",
        "IIS 响应超时。");

    public static string IisRecusou(string resposta) => Idioma.Escolher(
        $"IIS refused the command: {resposta}",
        $"O IIS recusou o comando: {resposta}",
        $"IIS rechazó el comando: {resposta}",
        $"IIS a refusé la commande : {resposta}",
        $"IIS 拒绝了该命令：{resposta}");

    public static string NomeInvalido(string nome) => Idioma.Escolher(
        $"Invalid name: {nome}",
        $"Nome inválido: {nome}",
        $"Nombre no válido: {nome}",
        $"Nom non valide : {nome}",
        $"名称无效：{nome}");

    public static string ArgumentosInvalidos => Idioma.Escolher("Invalid arguments.", "Argumentos inválidos.", "Argumentos no válidos.", "Arguments non valides.", "参数无效。");

    public static string FalhaInesperada(string detalhe) => Idioma.Escolher(
        $"Unexpected failure: {detalhe}",
        $"Falha inesperada: {detalhe}",
        $"Error inesperado: {detalhe}",
        $"Échec inattendu : {detalhe}",
        $"意外故障：{detalhe}");
}
