namespace AspDepurador.Nucleo;

/// <summary>Liga um caminho da URL do site a uma pasta do disco.</summary>
public sealed class PastaVirtual
{
    public PastaVirtual(string caminho, string pastaFisica)
    {
        Caminho = "/" + caminho.Trim('/');
        PastaFisica = pastaFisica;
    }

    public string Caminho { get; }
    public string PastaFisica { get; }
}
