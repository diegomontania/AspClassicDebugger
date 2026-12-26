using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace AspDepurador.Plugin;

/// <summary>Guarda o site escolhido para cada pasta aberta no Visual Studio.</summary>
internal sealed class EscolhasDeSite
{
    private readonly string _arquivo = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AspClassicDebugger", "sites.json");

    public string? Obter(string pasta)
    {
        Ler().TryGetValue(pasta, out string? site);
        return site;
    }

    public void Salvar(string pasta, string site)
    {
        Dictionary<string, string> escolhas = Ler();
        escolhas[pasta] = site;
        Directory.CreateDirectory(Path.GetDirectoryName(_arquivo)!);
        File.WriteAllText(_arquivo, JsonConvert.SerializeObject(escolhas, Formatting.Indented));
    }

    private Dictionary<string, string> Ler()
    {
        var escolhas = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(_arquivo))
        {
            return escolhas;
        }

        try
        {
            JsonConvert.PopulateObject(File.ReadAllText(_arquivo), escolhas);
        }
        catch (JsonException)
        {
            // Arquivo estragado: o usuário só precisa escolher de novo.
            escolhas.Clear();
        }

        return escolhas;
    }
}
