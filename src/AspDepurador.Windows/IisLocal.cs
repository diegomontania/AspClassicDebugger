using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;
using AspDepurador.Nucleo;

namespace AspDepurador.Windows;

public sealed class SiteDoIis
{
    public SiteDoIis(string nome, string pool, bool permiteDepuracao)
    {
        Nome = nome;
        Pool = pool;
        PermiteDepuracao = permiteDepuracao;
    }

    public string Nome { get; }
    public string Pool { get; }
    public bool PermiteDepuracao { get; }
}

/// <summary>Consulta e altera o IIS desta máquina pelo appcmd.exe. Exige administrador.</summary>
public sealed class IisLocal
{
    private const string SecaoAsp = "/section:system.webServer/asp";
    private const string SaidaEmXml = "/xml";
    private const int LimiteEmMs = 10000;
    private static readonly string AppCmd = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"inetsrv\appcmd.exe");

    public IReadOnlyList<SiteDoIis> ListarSites() => ListarPoolsPorSite().Select(par => CriarSite(par.Key, par.Value)).ToList();

    public SiteDoIis ObterSite(string nome)
    {
        foreach (KeyValuePair<string, string> par in ListarPoolsPorSite())
        {
            if (string.Equals(par.Key, nome, StringComparison.OrdinalIgnoreCase))
            {
                return CriarSite(par.Key, par.Value);
            }
        }

        throw new DepuracaoException(Textos.SiteNaoExiste(nome));
    }

    public IReadOnlyList<PastaVirtual> ListarPastas(string site)
    {
        return Consultar("list", "vdir")
            .Where(pasta => Ler(pasta, "APP.NAME").StartsWith(site + "/", StringComparison.OrdinalIgnoreCase))
            .Select(pasta => new PastaVirtual(
                Ler(pasta, "VDIR.NAME").Substring(site.Length),
                Environment.ExpandEnvironmentVariables(Ler(pasta, "physicalPath"))))
            .ToList();
    }

    public ISet<int> ListarPortas(string site)
    {
        var portas = new HashSet<int>();
        foreach (string vinculo in Ler(Consultar("list", "site", "/site.name:" + site).Single(), "bindings").Split(','))
        {
            // Formato: http/127.0.0.1:8099:nome
            string[] partes = vinculo.Substring(vinculo.IndexOf('/') + 1).Split(':');
            if (partes.Length >= 2 && int.TryParse(partes[partes.Length - 2], out int porta))
            {
                portas.Add(porta);
            }
        }

        return portas;
    }

    public bool PoolEhDe32Bits(string pool) =>
        string.Equals(Executar("list", "apppool", "/apppool.name:" + pool, "/text:enable32BitAppOnWin64").Trim(), "true", StringComparison.OrdinalIgnoreCase);

    public IReadOnlyList<int> ListarProcessos(string pool)
    {
        return Consultar("list", "wp")
            .Where(processo => string.Equals(Ler(processo, "APPPOOL.NAME"), pool, StringComparison.OrdinalIgnoreCase))
            .Select(processo => int.Parse(Ler(processo, "WP.NAME")))
            .ToList();
    }

    public void DefinirDepuracao(string site, bool ligada)
    {
        string nome = ObterSite(site).Nome;
        string valor = "false";
        if (ligada)
        {
            valor = "true";
        }

        Executar("set", "config", nome, SecaoAsp, "/appAllowDebugging:" + valor, "/commit:apphost");
    }

    private static Dictionary<string, string> ListarPoolsPorSite() => Consultar("list", "app")
        .Where(app => Ler(app, "path") == "/")
        .ToDictionary(app => Ler(app, "SITE.NAME"), app => Ler(app, "APPPOOL.NAME"));

    private static SiteDoIis CriarSite(string nome, string pool)
    {
        bool permite = false;
        try
        {
            permite = PermiteDepuracao(nome);
        }
        catch (DepuracaoException)
        {
            // Site com a configuração quebrada (pasta apagada, por exemplo) não pode impedir o uso dos outros.
        }

        return new SiteDoIis(nome, pool, permite);
    }

    private static bool PermiteDepuracao(string site)
    {
        // Só aparecem os atributos diferentes do padrão, e o padrão é desligado.
        return Consultar("list", "config", site, SecaoAsp)
            .SelectMany(elemento => elemento.DescendantsAndSelf())
            .Any(elemento => string.Equals(Ler(elemento, "appAllowDebugging"), "true", StringComparison.OrdinalIgnoreCase));
    }

    private static string Ler(XElement elemento, string atributo) => (string?)elemento.Attribute(atributo) ?? string.Empty;

    private static IReadOnlyList<XElement> Consultar(params string[] argumentos)
    {
        string xml = Executar(argumentos.Concat(new[] { SaidaEmXml }).ToArray());
        if (string.IsNullOrWhiteSpace(xml))
        {
            return Array.Empty<XElement>();
        }

        return XDocument.Parse(xml).Root!.Elements().ToList();
    }

    private static string Executar(params string[] argumentos)
    {
        if (!File.Exists(AppCmd))
        {
            throw new DepuracaoException(Textos.IisNaoInstalado);
        }

        var inicio = new ProcessStartInfo(AppCmd, string.Join(" ", argumentos.Select(Citar)))
        {
            // Sem CreateNoWindow, o appcmd usa o console deste processo e responde em UTF-8. Com ele, perderia os acentos.
            UseShellExecute = false,
            RedirectStandardOutput = true,
            StandardOutputEncoding = Encoding.GetEncoding(Console.OutputEncoding.CodePage),
        };
        using Process processo = Process.Start(inicio)!;
        Task<string> leitura = processo.StandardOutput.ReadToEndAsync();
        if (!leitura.Wait(LimiteEmMs) || !processo.WaitForExit(LimiteEmMs))
        {
            processo.Kill();
            throw new DepuracaoException(Textos.IisDemorou);
        }

        string saida = leitura.Result;

        // "list" sem resultado também devolve 1, mas sem este elemento. Fora do XML, a palavra muda com o idioma do Windows.
        bool ehConsulta = argumentos.Contains(SaidaEmXml);
        if (processo.ExitCode != 0 && (!ehConsulta || saida.Contains("<ERROR ")))
        {
            throw new DepuracaoException(Textos.IisRecusou(saida.Trim()));
        }

        return saida;
    }

    private static string Citar(string argumento)
    {
        if (argumento.Contains("\""))
        {
            throw new DepuracaoException(Textos.NomeInvalido(argumento));
        }

        return "\"" + argumento + "\"";
    }
}
