using System;
using System.Collections.Generic;

namespace AspDepurador.Nucleo;

/// <summary>Página ou include que o ASP carregou.</summary>
public interface IDocumentoAsp
{
    string Nome { get; }

    /// <summary>Nulo quando o ASP não informa, como em include com "../".</summary>
    string? Url { get; }

    /// <summary>Documento que inclui este, ou nulo quando é uma página.</summary>
    IDocumentoAsp? Pai { get; }

    string LerConteudo();

    /// <summary>Retorna falso quando não há código na linha.</summary>
    bool MarcarBreakpoint(int linha);

    void DesmarcarBreakpoint(int linha);
}

public interface IVariavelAsp
{
    string Nome { get; }
    string Valor { get; }
    string Tipo { get; }
    bool PossuiMembros { get; }

    /// <summary>Verdadeiro quando o valor é, na verdade, a mensagem de erro de uma expressão.</summary>
    bool EhErro { get; }

    IReadOnlyList<IVariavelAsp> ListarMembros();
}

public interface IQuadroAsp
{
    string Descricao { get; }
    IDocumentoAsp? Documento { get; }
    int Linha { get; }

    /// <summary>Quantidade de caracteres da instrução parada.</summary>
    int Tamanho { get; }

    IReadOnlyList<IVariavelAsp> ListarVariaveis();

    /// <summary>Executa a expressão de verdade: pode ter efeito colateral.</summary>
    IVariavelAsp Avaliar(string expressao, TimeSpan limite);
}

public enum MotivoDaParada
{
    Breakpoint,
    Passo,
    Pausa,
    Erro,
}

public interface IParadaAsp
{
    MotivoDaParada Motivo { get; }

    /// <summary>Descrição do erro de script. Nula nas outras paradas ou quando o ASP não informa.</summary>
    string? DescricaoDoErro { get; }

    IReadOnlyList<IQuadroAsp> ListarQuadros();

    /// <summary>Faz a página voltar a andar. Se lançar exceção, a página continua parada e pode ser retomada de novo.</summary>
    void Retomar(AcaoDeRetomada acao);
}

public enum AcaoDeRetomada
{
    Continuar,
    Entrar,
    Avancar,
    Sair,

    /// <summary>Segue deixando o erro do script acontecer como se não houvesse depurador.</summary>
    SeguirComErro,
}

/// <summary>Recebe os avisos do ASP. Eles chegam de várias threads.</summary>
public interface IOuvinteAsp
{
    /// <summary>O ASP só executa a página depois que este método retorna.</summary>
    void AoCarregarDocumento(IDocumentoAsp documento);

    void AoDescarregarDocumento(IDocumentoAsp documento);

    void AoParar(IParadaAsp parada);
}

public interface IConexaoAsp : IDisposable
{
    bool EstaAtiva { get; }

    /// <summary>Pede a parada na próxima instrução de qualquer página.</summary>
    void Pausar();
}

/// <summary>Site do IIS local, já validado para depuração.</summary>
public interface IAlvoAsp
{
    IReadOnlyList<PastaVirtual> Pastas { get; }

    /// <summary>Retorna nulo enquanto o site não tiver uma aplicação ASP no ar.</summary>
    IConexaoAsp? TentarConectar(IOuvinteAsp ouvinte);
}

public interface IFabricaDeAlvos
{
    /// <exception cref="DepuracaoException">O site não pode ser depurado.</exception>
    IAlvoAsp Preparar(string site);
}

/// <summary>Problema com uma mensagem que pode ser mostrada ao usuário.</summary>
public sealed class DepuracaoException : Exception
{
    public DepuracaoException(string mensagem) : base(mensagem)
    {
    }
}
