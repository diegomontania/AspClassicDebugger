using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Security.Principal;
using AspDepurador.Nucleo;

namespace AspDepurador.Windows;

/// <summary>Valida um site do IIS desta máquina e o prepara para a depuração.</summary>
public sealed class FabricaDeAlvosIis : IFabricaDeAlvos
{
    private readonly IisLocal _iis;
    private readonly Action<string> _registrar;

    public FabricaDeAlvosIis(IisLocal iis, Action<string> registrar)
    {
        _iis = iis;
        _registrar = registrar;
    }

    public static void ExigirAdministrador()
    {
        using WindowsIdentity usuario = WindowsIdentity.GetCurrent();
        if (!new WindowsPrincipal(usuario).IsInRole(WindowsBuiltInRole.Administrator))
        {
            throw new DepuracaoException("Para depurar ASP clássico, abra o Visual Studio como administrador. O Windows não deixa um usuário comum acessar o processo do IIS.");
        }
    }

    public IAlvoAsp Preparar(string site)
    {
        ExigirAdministrador();
        SiteDoIis encontrado = _iis.ObterSite(site);
        if (!encontrado.PermiteDepuracao)
        {
            throw new DepuracaoException($"A depuração ASP está desligada no site \"{encontrado.Nome}\". Ligue-a no menu Depurar ASP clássico.");
        }

        if (_iis.PoolEhDe32Bits(encontrado.Pool))
        {
            throw new DepuracaoException($"O pool \"{encontrado.Pool}\" é de 32 bits. Só pools de 64 bits são suportados.");
        }

        return new AlvoIis(_iis, encontrado, _registrar);
    }

    /// <summary>Libera páginas presas a pedido do usuário. Retorna quantas foram liberadas.</summary>
    public int LiberarPaginas(string site)
    {
        ExigirAdministrador();
        int liberadas = 0;
        foreach (int pid in _iis.ListarProcessos(_iis.ObterSite(site).Pool))
        {
            IRemoteDebugApplication? aplicacao = LocalizadorDeAplicacao.Procurar(pid);
            if (aplicacao == null)
            {
                continue;
            }

            if (aplicacao.GetDebugger(out IApplicationDebugger? depurador) >= 0 && depurador != null && depurador.QueryAlive() >= 0)
            {
                throw new DepuracaoException("Há um depurador ativo neste site. Encerre a depuração nele para liberar a página.");
            }

            liberadas += SessaoOrfa.Liberar(aplicacao);
        }

        return liberadas;
    }

    private sealed class AlvoIis : IAlvoAsp
    {
        private readonly IisLocal _iis;
        private readonly SiteDoIis _site;
        private readonly ISet<int> _portas;
        private readonly Action<string> _registrar;

        public AlvoIis(IisLocal iis, SiteDoIis site, Action<string> registrar)
        {
            _iis = iis;
            _site = site;
            _registrar = registrar;
            Pastas = iis.ListarPastas(site.Nome);
            _portas = iis.ListarPortas(site.Nome);
        }

        public IReadOnlyList<PastaVirtual> Pastas { get; }

        public IConexaoAsp? TentarConectar(IOuvinteAsp ouvinte)
        {
            // Na reciclagem há dois processos por um tempo, e as visitas novas vão para o mais recente.
            foreach (int pid in _iis.ListarProcessos(_site.Pool).OrderByDescending(ObterInicio))
            {
                IRemoteDebugApplication? aplicacao = LocalizadorDeAplicacao.Procurar(pid);
                if (aplicacao != null)
                {
                    _registrar("Conectando ao processo " + pid);
                    return ConexaoAsp.Abrir(aplicacao, ouvinte, _portas, () => FoiSubstituido(pid), _registrar);
                }
            }

            return null;
        }

        private bool FoiSubstituido(int pid)
        {
            try
            {
                DateTime inicio = ObterInicio(pid);
                return _iis.ListarProcessos(_site.Pool).Any(outro => outro != pid && ObterInicio(outro) > inicio && LocalizadorDeAplicacao.Procurar(outro) != null);
            }
            catch (DepuracaoException erro)
            {
                // Uma consulta que falhou não é motivo para derrubar a sessão: a próxima acontece em seguida.
                _registrar("Não foi possível conferir os processos do pool: " + erro.Message);
                return false;
            }
        }

        private static DateTime ObterInicio(int pid)
        {
            try
            {
                using Process processo = Process.GetProcessById(pid);
                return processo.StartTime;
            }
            catch (Exception erro) when (erro is ArgumentException || erro is InvalidOperationException || erro is Win32Exception)
            {
                return DateTime.MinValue;
            }
        }
    }
}
