using System;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AspDepurador.Nucleo;

/// <summary>Lê e escreve mensagens do Debug Adapter Protocol em um par de fluxos.</summary>
public sealed class CanalDap
{
    private const string CabecalhoDeTamanho = "Content-Length:";

    private readonly Stream _entrada;
    private readonly Stream _saida;
    private readonly object _travaDeEscrita = new object();
    private int _sequencia;

    public CanalDap(Stream entrada, Stream saida)
    {
        _entrada = entrada;
        _saida = saida;
    }

    /// <summary>Retorna nulo quando o outro lado fecha a conversa.</summary>
    public JObject? Ler()
    {
        int tamanho = 0;
        while (true)
        {
            string? linha = LerLinha();
            if (linha == null)
            {
                return null;
            }

            if (linha.Length == 0)
            {
                break;
            }

            if (linha.StartsWith(CabecalhoDeTamanho, StringComparison.OrdinalIgnoreCase))
            {
                tamanho = int.Parse(linha.Substring(CabecalhoDeTamanho.Length));
            }
        }

        var corpo = new byte[tamanho];
        int lidos = 0;
        while (lidos < tamanho)
        {
            int quantidade = _entrada.Read(corpo, lidos, tamanho - lidos);
            if (quantidade == 0)
            {
                return null;
            }

            lidos += quantidade;
        }

        return JObject.Parse(Encoding.UTF8.GetString(corpo));
    }

    public void Enviar(JObject mensagem)
    {
        lock (_travaDeEscrita)
        {
            mensagem["seq"] = ++_sequencia;
            byte[] corpo = Encoding.UTF8.GetBytes(mensagem.ToString(Formatting.None));
            byte[] cabecalho = Encoding.ASCII.GetBytes($"{CabecalhoDeTamanho} {corpo.Length}\r\n\r\n");
            _saida.Write(cabecalho, 0, cabecalho.Length);
            _saida.Write(corpo, 0, corpo.Length);
            _saida.Flush();
        }
    }

    private string? LerLinha()
    {
        var linha = new StringBuilder();
        while (true)
        {
            int caractere = _entrada.ReadByte();
            if (caractere < 0)
            {
                return null;
            }

            if (caractere == '\n')
            {
                return linha.ToString().TrimEnd('\r');
            }

            linha.Append((char)caractere);
        }
    }
}
