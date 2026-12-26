using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace AspDepurador.Nucleo;

/// <summary>Descobre qual arquivo do disco corresponde a um documento do ASP.</summary>
public sealed class ResolvedorDeCaminhos
{
    private static readonly Regex GlobalAsa = new Regex(@"^/LM/W3SVC/\d+/ROOT(?<app>/.*)?/global\.asa$", RegexOptions.IgnoreCase);
    private static readonly Regex DiretivaInclude = new Regex(@"<!--\s*#include\s+(?<tipo>file|virtual)\s*=\s*[""'](?<alvo>[^""']+)[""']", RegexOptions.IgnoreCase);
    private static readonly Regex ForaDoAscii = new Regex(@"[^\x20-\x7E\n]+");

    private readonly IReadOnlyList<PastaVirtual> _pastas;

    public ResolvedorDeCaminhos(IEnumerable<PastaVirtual> pastas)
    {
        // A pasta virtual mais específica vence a raiz do site.
        _pastas = pastas.OrderByDescending(pasta => pasta.Caminho.Length).ToList();
    }

    /// <summary>Retorna nulo quando não há certeza sobre o arquivo.</summary>
    public string? Resolver(IDocumentoAsp documento)
    {
        if (documento.Url != null)
        {
            return ConverterUrl(documento.Url);
        }

        if (documento.Pai == null)
        {
            return null;
        }

        string? arquivoDoPai = Resolver(documento.Pai);
        if (arquivoDoPai == null || !File.Exists(arquivoDoPai))
        {
            return null;
        }

        return EscolherInclude(documento, arquivoDoPai);
    }

    private string? ConverterUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? endereco))
        {
            return null;
        }

        string caminho = Uri.UnescapeDataString(endereco.AbsolutePath);
        Match global = GlobalAsa.Match(caminho);
        if (global.Success)
        {
            caminho = global.Groups["app"].Value + "/global.asa";
        }

        return ConverterCaminhoVirtual(caminho);
    }

    private string? ConverterCaminhoVirtual(string caminho)
    {
        foreach (PastaVirtual pasta in _pastas)
        {
            string prefixo = pasta.Caminho.TrimEnd('/') + "/";
            if (caminho.StartsWith(prefixo, StringComparison.OrdinalIgnoreCase))
            {
                return Juntar(pasta.PastaFisica, caminho.Substring(prefixo.Length));
            }
        }

        return null;
    }

    private string? EscolherInclude(IDocumentoAsp documento, string arquivoDoPai)
    {
        string nome = NomeDoArquivo(documento.Nome);
        List<string> candidatos = ListarIncludes(arquivoDoPai)
            .Where(arquivo => string.Equals(Path.GetFileName(arquivo), nome, StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (candidatos.Count > 1)
        {
            string conteudo = Normalizar(documento.LerConteudo());
            candidatos.RemoveAll(arquivo => !File.Exists(arquivo) || Normalizar(LerArquivo(arquivo)) != conteudo);
        }

        if (candidatos.Count == 1)
        {
            return candidatos[0];
        }

        return null;
    }

    private IEnumerable<string> ListarIncludes(string arquivo)
    {
        foreach (Match diretiva in DiretivaInclude.Matches(LerArquivo(arquivo)))
        {
            string alvo = diretiva.Groups["alvo"].Value.Trim();
            string? incluido;
            if (string.Equals(diretiva.Groups["tipo"].Value, "virtual", StringComparison.OrdinalIgnoreCase))
            {
                incluido = ConverterCaminhoVirtual("/" + alvo.Replace('\\', '/').TrimStart('/'));
            }
            else
            {
                incluido = Juntar(Path.GetDirectoryName(arquivo)!, alvo);
            }

            if (incluido != null)
            {
                yield return incluido;
            }
        }
    }

    private static string? Juntar(string pasta, string relativo)
    {
        try
        {
            return Path.GetFullPath(Path.Combine(pasta, relativo.Replace('/', '\\')));
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static string NomeDoArquivo(string nome) => nome.Substring(nome.LastIndexOfAny(new[] { '/', '\\' }) + 1);

    private static string LerArquivo(string arquivo)
    {
        // O editor pode estar com o arquivo aberto para gravação.
        using var fluxo = new FileStream(arquivo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var leitor = new StreamReader(fluxo, Encoding.GetEncoding(1252));
        return leitor.ReadToEnd();
    }

    /// <summary>Descarta acentos e quebras: o ASP pode ter lido o arquivo com outra codificação.</summary>
    private static string Normalizar(string texto) => ForaDoAscii.Replace(texto.Replace("\r", string.Empty), string.Empty).TrimEnd();
}
