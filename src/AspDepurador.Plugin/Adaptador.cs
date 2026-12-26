using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace AspDepurador.Plugin;

internal sealed class SiteDoIis
{
    [JsonProperty("nome")]
    public string Nome { get; set; } = string.Empty;

    [JsonProperty("depuracao")]
    public bool PermiteDepuracao { get; set; }
}

/// <summary>O adaptador recusou um pedido. A mensagem pode ser mostrada ao usuário.</summary>
internal sealed class AdaptadorException : Exception
{
    public AdaptadorException(string mensagem) : base(mensagem)
    {
    }
}

/// <summary>Executa os comandos do adaptador. O plugin não acessa o IIS diretamente.</summary>
internal static class Adaptador
{
    private static readonly string Executavel = Path.Combine(
        Path.GetDirectoryName(typeof(Adaptador).Assembly.Location)!, "adaptador", "AspDepurador.Adaptador.exe");

    public static async Task<IReadOnlyList<SiteDoIis>> ListarSitesAsync()
    {
        string json = await ExecutarAsync("--listar-sites");
        return JsonConvert.DeserializeObject<List<SiteDoIis>>(json) ?? new List<SiteDoIis>();
    }

    public static Task DefinirDepuracaoAsync(string site, bool ligada)
    {
        string acao = "desligar";
        if (ligada)
        {
            acao = "ligar";
        }

        return ExecutarAsync($"--depuracao \"{site}\" {acao}");
    }

    public static async Task<int> LiberarPaginasAsync(string site) => int.Parse(await ExecutarAsync($"--liberar \"{site}\""));

    private static Task<string> ExecutarAsync(string argumentos) => Task.Run(async () =>
    {
        var inicio = new ProcessStartInfo(Executavel, argumentos)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        using Process processo = Process.Start(inicio)!;
        Task<string> saida = processo.StandardOutput.ReadToEndAsync();
        Task<string> erro = processo.StandardError.ReadToEndAsync();
        await Task.WhenAll(saida, erro).ConfigureAwait(false);
        processo.WaitForExit();
        if (processo.ExitCode != 0)
        {
            throw new AdaptadorException((await erro.ConfigureAwait(false)).Trim());
        }

        return (await saida.ConfigureAwait(false)).Trim();
    });
}
