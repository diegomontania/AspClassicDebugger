using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Xunit;

namespace AspDepurador.Nucleo.Testes;

[CollectionDefinition("Idioma", DisableParallelization = true)]
public sealed class ColecaoDeIdioma
{
}

[Collection("Idioma")]
public sealed class IdiomaTestes : IDisposable
{
    private const string Marca = "XPTO";
    private static readonly string[] Idiomas = { "en", "pt", "es", "fr", "zh" };

    private readonly string _original = Idioma.Atual;

    public void Dispose() => Idioma.Atual = _original;

    [Theory]
    [InlineData("pt-BR", "Página ASP")]
    [InlineData("pt-PT", "Página ASP")]
    [InlineData("es-AR", "Página ASP")]
    [InlineData("fr-CA", "Page ASP")]
    [InlineData("zh-Hans-CN", "ASP 页面")]
    [InlineData("en-US", "ASP page")]
    [InlineData("de-DE", "ASP page")]
    public void Deve_UsarATraducao_Quando_WindowsEstaNoIdioma(string windows, string esperado)
    {
        Idioma.Atual = Idioma.Reduzir(windows);

        Assert.Equal(esperado, Textos.PaginaAsp);
    }

    [Fact]
    public void Deve_ManterOsDados_Quando_MensagemEhTraduzida()
    {
        foreach (string idioma in Idiomas)
        {
            Idioma.Atual = idioma;
            foreach (MethodInfo metodo in typeof(Textos).GetMethods(BindingFlags.Public | BindingFlags.Static).Where(m => !m.IsSpecialName))
            {
                object[] dados = metodo.GetParameters().Select(p => p.ParameterType == typeof(string) ? Marca : (object)77).ToArray();
                string texto = (string)metodo.Invoke(null, dados)!;
                Assert.All(dados, dado => Assert.Contains(dado.ToString()!, texto));
            }
        }
    }

    [Fact]
    public void Deve_TerTextoProprio_Quando_IdiomaMuda()
    {
        foreach (PropertyInfo texto in typeof(Textos).GetProperties().Concat(typeof(TextosDoMenu).GetProperties()))
        {
            var variacoes = new HashSet<string>();
            foreach (string idioma in Idiomas)
            {
                Idioma.Atual = idioma;
                variacoes.Add((string)texto.GetValue(null)!);
            }

            // Português e espanhol, ou espanhol e francês, podem coincidir em um texto curto.
            Assert.True(variacoes.Count >= Idiomas.Length - 1, texto.Name + " repete tradução");
            Assert.DoesNotContain(variacoes, string.IsNullOrWhiteSpace);
        }
    }
}
