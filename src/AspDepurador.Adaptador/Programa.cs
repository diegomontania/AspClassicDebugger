using System;
using System.IO;
using System.Linq;
using System.Text;
using AspDepurador.Nucleo;
using AspDepurador.Windows;
using Newtonsoft.Json;

namespace AspDepurador.Adaptador;

/// <summary>
/// Sem argumentos, conversa com o Visual Studio por DAP. Com argumentos, executa um comando para o plugin:
/// --listar-sites | --depuracao &lt;site&gt; ligar|desligar | --liberar &lt;site&gt;
/// </summary>
internal static class Programa
{
    [MTAThread]
    private static int Main(string[] argumentos)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        using var log = new ArquivoDeLog(EscolherLog(argumentos));
        try
        {
            SegurancaCom.Configurar();
            var iis = new IisLocal();
            var fabrica = new FabricaDeAlvosIis(iis, log.Registrar);
            if (argumentos.Length == 0)
            {
                var canal = new CanalDap(Console.OpenStandardInput(), Console.OpenStandardOutput());
                new SessaoDap(canal, fabrica, log.Registrar).Executar();
                return 0;
            }

            Console.WriteLine(ExecutarComando(argumentos, iis, fabrica));
            return 0;
        }
        catch (DepuracaoException erro)
        {
            log.Registrar(erro.Message);
            Console.Error.WriteLine(erro.Message);
            return 1;
        }
        catch (Exception erro)
        {
            log.Registrar(erro.ToString());
            Console.Error.WriteLine(Textos.FalhaInesperada($"{erro.GetType().Name} 0x{erro.HResult:X8}"));
            return 2;
        }
    }

    /// <summary>Os comandos do menu têm arquivo próprio para não apagar o registro da sessão que falhou.</summary>
    private static string EscolherLog(string[] argumentos)
    {
        if (argumentos.Length == 0)
        {
            return "adaptador.log";
        }

        return "comandos.log";
    }

    private static string ExecutarComando(string[] argumentos, IisLocal iis, FabricaDeAlvosIis fabrica)
    {
        switch (argumentos[0])
        {
            case "--listar-sites" when argumentos.Length == 1:
                FabricaDeAlvosIis.ExigirAdministrador();
                return JsonConvert.SerializeObject(iis.ListarSites().Select(site => new { nome = site.Nome, depuracao = site.PermiteDepuracao }));
            case "--depuracao" when argumentos.Length == 3 && (argumentos[2] == "ligar" || argumentos[2] == "desligar"):
                FabricaDeAlvosIis.ExigirAdministrador();
                iis.DefinirDepuracao(argumentos[1], argumentos[2] == "ligar");
                return "ok";
            case "--liberar" when argumentos.Length == 2:
                return fabrica.LiberarPaginas(argumentos[1]).ToString();
            default:
                throw new DepuracaoException(Textos.ArgumentosInvalidos);
        }
    }
}

/// <summary>Registra o andamento da última sessão. Nunca recebe valores de variáveis.</summary>
internal sealed class ArquivoDeLog : IDisposable
{
    private readonly object _trava = new object();
    private readonly StreamWriter? _arquivo;

    public ArquivoDeLog(string nome)
    {
        try
        {
            string pasta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AspClassicDebugger");
            Directory.CreateDirectory(pasta);
            var fluxo = new FileStream(Path.Combine(pasta, nome), FileMode.Create, FileAccess.Write, FileShare.Read);
            _arquivo = new StreamWriter(fluxo, new UTF8Encoding(false)) { AutoFlush = true };
        }
        catch (IOException)
        {
            // Depurar sem log é melhor que não depurar.
        }
        catch (UnauthorizedAccessException)
        {
            // Idem.
        }
    }

    public void Registrar(string texto)
    {
        lock (_trava)
        {
            _arquivo?.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {texto}");
        }
    }

    public void Dispose()
    {
        lock (_trava)
        {
            _arquivo?.Dispose();
        }
    }
}
