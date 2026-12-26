using System;
using System.Collections.Generic;
using System.ComponentModel.Design;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using AspDepurador.Nucleo;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Newtonsoft.Json;
using Task = System.Threading.Tasks.Task;

namespace AspDepurador.Plugin;

/// <summary>Menu Debug > ASP clássico. A depuração em si fica no adaptador.</summary>
[PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
[ProvideMenuResource("Menus.ctmenu", 1)]
// O F5 só pode ser atendido com o pacote carregado. A carga é em segundo plano, depois que o Visual Studio abre.
[ProvideAutoLoad(VSConstants.UICONTEXT.ShellInitialized_string, PackageAutoLoadFlags.BackgroundLoad)]
[Guid("2F6B8D1E-3C57-4A9B-B0E4-7D5A1C8F2E63")]
public sealed class PacoteAsp : AsyncPackage
{
    private const string Titulo = "ASP Classic";
    private const int ComandoDepurar = 0x0100;
    private const int ComandoEscolherSite = 0x0101;
    private const int ComandoLiberar = 0x0102;
    private const int ComandoDesligar = 0x0103;
    private const int ComandoDepurarNoMenu = 0x0104;
    private static readonly Guid Comandos = new Guid("8E41D7A5-92C6-4F3D-A1B8-6C0E5F9D3B27");
    private static readonly Guid Motor = new Guid("5D0C9A37-61B4-4E0B-8E7C-9F3A2B7D4C81");

    private readonly EscolhasDeSite _escolhas = new EscolhasDeSite();
    private AtalhoF5? _atalho;
    private uint _registroDoAtalho;
    private bool _iniciando;

    protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
    {
        await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);
        var menu = (OleMenuCommandService)(await GetServiceAsync(typeof(IMenuCommandService)))!;
        OleMenuCommand depurar = Registrar(menu, ComandoDepurar, DepurarAsync);
        OleMenuCommand depurarNoMenu = Registrar(menu, ComandoDepurarNoMenu, DepurarAsync, TextosDoMenu.Depurar);
        await RegistrarAtalhoAsync(depurar, depurarNoMenu);
        Registrar(menu, ComandoEscolherSite, () => EscolherSiteAsync(ObterPasta()), TextosDoMenu.EscolherSite);
        Registrar(menu, ComandoLiberar, LiberarAsync, TextosDoMenu.LiberarPagina);
        Registrar(menu, ComandoDesligar, DesligarAsync, TextosDoMenu.DesligarDepuracao);
    }

    protected override void Dispose(bool disposing)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        if (disposing && _registroDoAtalho != 0 && GetService(typeof(SVsRegisterPriorityCommandTarget)) is IVsRegisterPriorityCommandTarget registro)
        {
            registro.UnregisterPriorityCommandTarget(_registroDoAtalho);
            _registroDoAtalho = 0;
        }

        base.Dispose(disposing);
    }

    private async Task RegistrarAtalhoAsync(params OleMenuCommand[] comandosDeInicio)
    {
        await JoinableTaskFactory.SwitchToMainThreadAsync();
        var selecao = (IVsMonitorSelection)(await GetServiceAsync(typeof(SVsShellMonitorSelection)))!;
        var depurador = (IVsDebugger)(await GetServiceAsync(typeof(SVsShellDebugger)))!;
        var registro = (IVsRegisterPriorityCommandTarget)(await GetServiceAsync(typeof(SVsRegisterPriorityCommandTarget)))!;
        var atalho = new AtalhoF5(selecao, depurador, () => Disparar(DepurarAsync));
        ErrorHandler.ThrowOnFailure(registro.RegisterPriorityCommandTarget(0, atalho, out _registroDoAtalho));
        _atalho = atalho;
        foreach (OleMenuCommand comando in comandosDeInicio)
        {
            comando.BeforeQueryStatus += (_, _) =>
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                comando.Enabled = _atalho.PodeIniciar;
            };
        }
    }

    /// <summary>O texto troca o do Comandos.vsct, que segue o idioma do Visual Studio e não o do Windows.</summary>
    private OleMenuCommand Registrar(OleMenuCommandService menu, int comando, Func<Task> acao, string? texto = null)
    {
        var item = new OleMenuCommand((_, _) => Disparar(acao), new CommandID(Comandos, comando));
        if (texto != null)
        {
            item.Text = texto;
        }

        menu.AddCommand(item);
        return item;
    }

    private void Disparar(Func<Task> acao) => JoinableTaskFactory.RunAsync(() => ExecutarAsync(acao)).FileAndForget("aspclassico/comando");

    private async Task ExecutarAsync(Func<Task> acao)
    {
        try
        {
            await acao();
        }
        catch (Exception erro)
        {
            await JoinableTaskFactory.SwitchToMainThreadAsync();
            Mostrar(erro.Message, OLEMSGICON.OLEMSGICON_WARNING);
        }
    }

    private async Task DepurarAsync()
    {
        await JoinableTaskFactory.SwitchToMainThreadAsync();
        if (_iniciando)
        {
            // F5 apertado de novo enquanto o IIS ainda responde.
            return;
        }

        _iniciando = true;
        try
        {
            SiteDoIis? site = await ObterSiteAsync(ObterPasta());
            if (site == null || !await GarantirDepuracaoLigadaAsync(site))
            {
                return;
            }

            await JoinableTaskFactory.SwitchToMainThreadAsync();
            await IniciarAsync(site.Nome);
        }
        finally
        {
            _iniciando = false;
        }
    }

    /// <summary>Usa o site salvo para a pasta. Se não houver, ou se ele não existir mais, pergunta.</summary>
    private async Task<SiteDoIis?> ObterSiteAsync(string pasta)
    {
        string? salvo = _escolhas.Obter(pasta);
        if (salvo != null)
        {
            IReadOnlyList<SiteDoIis> sites = await Adaptador.ListarSitesAsync();
            SiteDoIis? site = sites.FirstOrDefault(item => item.Nome == salvo);
            if (site != null)
            {
                return site;
            }
        }

        return await EscolherSiteAsync(pasta);
    }

    private async Task<SiteDoIis?> EscolherSiteAsync(string pasta)
    {
        IReadOnlyList<SiteDoIis> sites = await Adaptador.ListarSitesAsync();
        await JoinableTaskFactory.SwitchToMainThreadAsync();
        var janela = new JanelaDeSites(sites, _escolhas.Obter(pasta));
        if (janela.ShowModal() != true || janela.Escolhido == null)
        {
            return null;
        }

        _escolhas.Salvar(pasta, janela.Escolhido.Nome);
        return janela.Escolhido;
    }

    private async Task<bool> GarantirDepuracaoLigadaAsync(SiteDoIis site)
    {
        if (site.PermiteDepuracao)
        {
            return true;
        }

        await JoinableTaskFactory.SwitchToMainThreadAsync();
        string pergunta = TextosDoPlugin.LigarDepuracao(site.Nome);
        if (!Perguntar(pergunta))
        {
            return false;
        }

        await Adaptador.DefinirDepuracaoAsync(site.Nome, true);
        return true;
    }

    private async Task IniciarAsync(string site)
    {
        await JoinableTaskFactory.SwitchToMainThreadAsync();
        var depurador = (IVsDebugger4)(await GetServiceAsync(typeof(SVsShellDebugger)))!;
        var alvo = new VsDebugTargetInfo4
        {
            dlo = (uint)DEBUG_LAUNCH_OPERATION.DLO_CreateProcess,
            bstrExe = Titulo + ": " + site,
            bstrOptions = JsonConvert.SerializeObject(new { type = "asp-classico", request = "launch", site }),
            guidLaunchDebugEngine = Motor,
            LaunchFlags = (uint)__VSDBGLAUNCHFLAGS.DBGLAUNCH_StopDebuggingOnEnd,
        };
        depurador.LaunchDebugTargets4(1, new[] { alvo }, new VsDebugTargetProcessInfo[1]);
    }

    private async Task LiberarAsync()
    {
        await JoinableTaskFactory.SwitchToMainThreadAsync();
        SiteDoIis? site = await ObterSiteAsync(ObterPasta());
        if (site == null)
        {
            return;
        }

        int liberadas = await Adaptador.LiberarPaginasAsync(site.Nome);
        await JoinableTaskFactory.SwitchToMainThreadAsync();
        string mensagem = TextosDoPlugin.NenhumaPresa(site.Nome);
        if (liberadas > 0)
        {
            mensagem = TextosDoPlugin.Liberadas(site.Nome, liberadas);
        }

        Mostrar(mensagem, OLEMSGICON.OLEMSGICON_INFO);
    }

    private async Task DesligarAsync()
    {
        await JoinableTaskFactory.SwitchToMainThreadAsync();
        SiteDoIis? site = await ObterSiteAsync(ObterPasta());
        await JoinableTaskFactory.SwitchToMainThreadAsync();
        if (site == null || !Perguntar(TextosDoPlugin.ConfirmarDesligar(site.Nome)))
        {
            return;
        }

        await Adaptador.DefinirDepuracaoAsync(site.Nome, false);
    }

    /// <summary>Pasta da solução ou pasta aberta. Sem nenhuma, a do arquivo em edição.</summary>
    private string ObterPasta()
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        if (GetService(typeof(SVsSolution)) is IVsSolution solucao
            && ErrorHandler.Succeeded(solucao.GetSolutionInfo(out string? pasta, out _, out _))
            && !string.IsNullOrEmpty(pasta))
        {
            return pasta.TrimEnd('\\');
        }

        string? documento = (GetService(typeof(EnvDTE.DTE)) as EnvDTE.DTE)?.ActiveDocument?.FullName;
        if (string.IsNullOrEmpty(documento))
        {
            throw new AdaptadorException(TextosDoPlugin.AbraUmaPasta);
        }

        return Path.GetDirectoryName(documento)!;
    }

    private void Mostrar(string mensagem, OLEMSGICON icone) =>
        VsShellUtilities.ShowMessageBox(this, mensagem, Titulo, icone, OLEMSGBUTTON.OLEMSGBUTTON_OK, OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_FIRST);

    private bool Perguntar(string mensagem)
    {
        const int Sim = 6;
        return VsShellUtilities.ShowMessageBox(this, mensagem, Titulo, OLEMSGICON.OLEMSGICON_QUERY, OLEMSGBUTTON.OLEMSGBUTTON_YESNO, OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_FIRST) == Sim;
    }
}
