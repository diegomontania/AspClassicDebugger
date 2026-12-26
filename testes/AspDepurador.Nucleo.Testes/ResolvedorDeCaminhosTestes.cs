using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Xunit;

namespace AspDepurador.Nucleo.Testes;

public sealed class ResolvedorDeCaminhosTestes : IDisposable
{
    private readonly string _raiz = Path.Combine(Path.GetTempPath(), "aspdep-" + Guid.NewGuid().ToString("N"));
    private readonly string _virtual;
    private readonly ResolvedorDeCaminhos _resolvedor;

    public ResolvedorDeCaminhosTestes()
    {
        _virtual = _raiz + "-virtual";
        Directory.CreateDirectory(_raiz);
        Directory.CreateDirectory(_virtual);
        _resolvedor = new ResolvedorDeCaminhos(new[]
        {
            new PastaVirtual("/", _raiz),
            new PastaVirtual("/imagens", _virtual),
        });
    }

    public void Dispose()
    {
        Directory.Delete(_raiz, true);
        Directory.Delete(_virtual, true);
    }

    [Theory]
    [InlineData("http://localhost:81/cadastro/cliente.asp", @"cadastro\cliente.asp")]
    [InlineData("http://localhost:81/p%C3%A1gina%20nova.asp?id=1", "página nova.asp")]
    [InlineData("http://localhost:81/LM/W3SVC/6/ROOT/global.asa", "global.asa")]
    [InlineData("http://localhost:81/LM/W3SVC/6/ROOT/loja/global.asa", @"loja\global.asa")]
    public void Deve_ConverterUrlEmArquivo_Quando_UrlEstaNoSite(string url, string esperado)
    {
        Assert.Equal(Path.Combine(_raiz, esperado), _resolvedor.Resolver(new DocumentoFalso("x", url)));
    }

    [Fact]
    public void Deve_UsarPastaVirtualMaisEspecifica_Quando_UrlEstaNela()
    {
        Assert.Equal(Path.Combine(_virtual, "a.asp"), _resolvedor.Resolver(new DocumentoFalso("a.asp", "http://h/Imagens/a.asp")));
        Assert.Equal(Path.Combine(_raiz, @"imagens2\a.asp"), _resolvedor.Resolver(new DocumentoFalso("a.asp", "http://h/imagens2/a.asp")));
    }

    [Fact]
    public void Deve_UsarDiretivaDoPai_Quando_AspNaoInformaUrlDoInclude()
    {
        string esperado = Gravar("comum.inc", "raiz");
        Gravar(@"lib\comum.inc", "lib");
        Gravar(@"sub\pagina.asp", "<!-- #INCLUDE FILE = \"..\\comum.inc\" -->");
        var pagina = new DocumentoFalso("sub/pagina.asp", "http://h/sub/pagina.asp");

        Assert.Equal(esperado, _resolvedor.Resolver(new DocumentoFalso("comum.inc", null, pagina)));
    }

    [Fact]
    public void Deve_CompararConteudo_Quando_DoisIncludesTemOMesmoNome()
    {
        Gravar("comum.inc", "primeiro ação");
        string esperado = Gravar(@"lib\comum.inc", "segundo ação\r\n");
        Gravar(@"sub\dupla.asp", "<!--#include file=\"../comum.inc\"--><!--#include file='../lib/comum.inc'-->");
        var pagina = new DocumentoFalso("sub/dupla.asp", "http://h/sub/dupla.asp");

        Assert.Equal(esperado, _resolvedor.Resolver(new DocumentoFalso("comum.inc", null, pagina, "segundo ação\n")));
    }

    [Fact]
    public void Deve_NaoAdivinhar_Quando_OsCandidatosSaoIguais()
    {
        Gravar("comum.inc", "igual");
        Gravar(@"lib\comum.inc", "igual");
        Gravar(@"sub\dupla.asp", "<!--#include file=\"../comum.inc\"--><!--#include file=\"../lib/comum.inc\"-->");
        var pagina = new DocumentoFalso("sub/dupla.asp", "http://h/sub/dupla.asp");

        Assert.Null(_resolvedor.Resolver(new DocumentoFalso("comum.inc", null, pagina, "igual")));
    }

    private string Gravar(string relativo, string texto)
    {
        string arquivo = Path.Combine(_raiz, relativo);
        Directory.CreateDirectory(Path.GetDirectoryName(arquivo)!);
        File.WriteAllText(arquivo, texto, Encoding.GetEncoding(1252));
        return arquivo;
    }
}
