using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.VisualStudio.PlatformUI;

namespace AspDepurador.Plugin;

/// <summary>Lista os sites do IIS para o usuário escolher um.</summary>
internal sealed class JanelaDeSites : DialogWindow
{
    private readonly ListBox _lista = new ListBox { MinHeight = 160, Margin = new Thickness(0, 8, 0, 12) };

    public JanelaDeSites(IReadOnlyList<SiteDoIis> sites, string? atual)
    {
        Title = "Escolher site do IIS";
        Width = 460;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;

        foreach (SiteDoIis site in sites)
        {
            string texto = site.Nome;
            if (!site.PermiteDepuracao)
            {
                texto += "  (depuração ASP desligada)";
            }

            _lista.Items.Add(new ListBoxItem { Content = texto, Tag = site, IsSelected = site.Nome == atual });
        }

        var confirmar = new Button { Content = "Usar este site", IsDefault = true, MinWidth = 110, Padding = new Thickness(8, 4, 8, 4), IsEnabled = _lista.SelectedItem != null };
        var cancelar = new Button { Content = "Cancelar", IsCancel = true, MinWidth = 90, Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(8, 0, 0, 0) };
        _lista.SelectionChanged += (_, _) => confirmar.IsEnabled = _lista.SelectedItem != null;
        _lista.MouseDoubleClick += (_, _) => Confirmar();
        confirmar.Click += (_, _) => Confirmar();

        var botoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        botoes.Children.Add(confirmar);
        botoes.Children.Add(cancelar);
        var painel = new StackPanel { Margin = new Thickness(16) };
        painel.Children.Add(new TextBlock { Text = "Qual site executa as páginas desta pasta?", TextWrapping = TextWrapping.Wrap });
        painel.Children.Add(_lista);
        painel.Children.Add(botoes);
        Content = painel;
    }

    public SiteDoIis? Escolhido => (_lista.SelectedItem as ListBoxItem)?.Tag as SiteDoIis;

    private void Confirmar()
    {
        if (Escolhido != null)
        {
            DialogResult = true;
        }
    }
}
