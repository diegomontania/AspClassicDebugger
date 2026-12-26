using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.VisualStudio.PlatformUI;
using Microsoft.VisualStudio.Shell;

namespace AspDepurador.Plugin;

/// <summary>Lista os sites do IIS para o usuário escolher um.</summary>
internal sealed class JanelaDeSites : DialogWindow
{
    private const int ModoEscuroDaJanela = 20;
    private const int MeioTom = 128;

    private readonly ListBox _lista = new ListBox { MinHeight = 160, Margin = new Thickness(0, 8, 0, 12) };

    public JanelaDeSites(IReadOnlyList<SiteDoIis> sites, string? atual)
    {
        Title = TextosDoPlugin.EscolherSite;
        Width = 580;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        AplicarTemaDoVisualStudio();

        foreach (SiteDoIis site in sites)
        {
            string texto = site.Nome;
            if (!site.PermiteDepuracao)
            {
                texto += $"  ({TextosDoPlugin.DepuracaoDesligada})";
            }

            _lista.Items.Add(new ListBoxItem { Content = texto, Tag = site, IsSelected = site.Nome == atual });
        }

        var confirmar = new Button { Content = TextosDoPlugin.UsarSite, IsDefault = true, MinWidth = 110, Padding = new Thickness(8, 4, 8, 4), IsEnabled = _lista.SelectedItem != null };
        var cancelar = new Button { Content = TextosDoPlugin.Cancelar, IsCancel = true, MinWidth = 90, Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(8, 0, 0, 0) };
        _lista.SelectionChanged += (_, _) => confirmar.IsEnabled = _lista.SelectedItem != null;
        _lista.MouseDoubleClick += (_, _) => Confirmar();
        confirmar.Click += (_, _) => Confirmar();

        var botoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        botoes.Children.Add(confirmar);
        botoes.Children.Add(cancelar);
        var painel = new StackPanel { Margin = new Thickness(16) };
        painel.Children.Add(new TextBlock { Text = TextosDoPlugin.QualSite, TextWrapping = TextWrapping.Wrap });
        painel.Children.Add(_lista);
        painel.Children.Add(botoes);
        Content = painel;
    }

    public SiteDoIis? Escolhido => (_lista.SelectedItem as ListBoxItem)?.Tag as SiteDoIis;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        // A barra de título é do Windows e não acompanha o tema do Visual Studio sozinha.
        int escura = 0;
        if (Background is SolidColorBrush fundo && (fundo.Color.R + fundo.Color.G + fundo.Color.B) / 3 < MeioTom)
        {
            escura = 1;
        }

        DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, ModoEscuroDaJanela, ref escura, sizeof(int));
    }

    /// <summary>Usa as cores do tema ativo e acompanha se o usuário trocar.</summary>
    private void AplicarTemaDoVisualStudio()
    {
        ThemedDialogStyleLoader.SetUseDefaultThemedDialogStyles(this, true);
        SetResourceReference(BackgroundProperty, ThemedDialogColors.WindowPanelBrushKey);
        SetResourceReference(ForegroundProperty, ThemedDialogColors.WindowPanelTextBrushKey);
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr janela, int atributo, ref int valor, int tamanho);

    private void Confirmar()
    {
        if (Escolhido != null)
        {
            DialogResult = true;
        }
    }
}
