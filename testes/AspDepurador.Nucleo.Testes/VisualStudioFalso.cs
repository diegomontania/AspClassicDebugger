using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Xunit;

namespace AspDepurador.Nucleo.Testes;

/// <summary>Faz o papel do Visual Studio na conversa DAP com a sessão.</summary>
internal sealed class VisualStudioFalso : IDisposable
{
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(4);

    /// <summary>Os testes conferem os textos em português, seja qual for o idioma da máquina.</summary>
    static VisualStudioFalso() => Environment.SetEnvironmentVariable("ASPCLASSICDEBUGGER_LANG", "pt");

    private readonly Stream _paraSessao;
    private readonly Stream _daSessao;
    private readonly CanalDap _canal;
    private readonly List<JObject> _recebidas = new List<JObject>();
    private int _pedidos;

    public VisualStudioFalso(IFabricaDeAlvos fabrica)
    {
        var paraSessao = new AnonymousPipeServerStream(PipeDirection.Out);
        var daSessao = new AnonymousPipeServerStream(PipeDirection.In);
        _paraSessao = paraSessao;
        _daSessao = daSessao;
        var entrada = new AnonymousPipeClientStream(PipeDirection.In, paraSessao.ClientSafePipeHandle);
        var saida = new AnonymousPipeClientStream(PipeDirection.Out, daSessao.ClientSafePipeHandle);
        var sessao = new SessaoDap(new CanalDap(entrada, saida), fabrica, linha => { lock (Log) { Log.Add(linha); } });
        Sessao = Task.Run(sessao.Executar);
        _canal = new CanalDap(_daSessao, _paraSessao);
        new Thread(Receber) { IsBackground = true }.Start();
    }

    /// <summary>Conversa com o adaptador de verdade, em outro processo.</summary>
    public VisualStudioFalso(Process adaptador)
    {
        Sessao = Task.Run(adaptador.WaitForExit);
        _paraSessao = adaptador.StandardInput.BaseStream;
        _daSessao = adaptador.StandardOutput.BaseStream;
        _canal = new CanalDap(_daSessao, _paraSessao);
        new Thread(Receber) { IsBackground = true }.Start();
    }

    public Task Sessao { get; }
    public List<string> Log { get; } = new List<string>();

    public JObject Pedir(string comando, object? argumentos = null)
    {
        int numero = ++_pedidos;
        _canal.Enviar(new JObject
        {
            ["type"] = "request",
            ["command"] = comando,
            ["arguments"] = JObject.FromObject(argumentos ?? new object()),
        });
        JObject resposta = Esperar(m => (string?)m["type"] == "response" && (int)m["request_seq"]! == numero, "resposta de " + comando);
        return resposta;
    }

    public JObject PedirComSucesso(string comando, object? argumentos = null)
    {
        JObject resposta = Pedir(comando, argumentos);
        Assert.True((bool)resposta["success"]!, comando + ": " + resposta);
        return (JObject?)resposta["body"] ?? new JObject();
    }

    public JObject EsperarEvento(string nome, Func<JObject, bool>? filtro = null, int limiteEmMs = 4000)
    {
        JObject evento = Esperar(m => (string?)m["event"] == nome && (filtro == null || filtro((JObject)m["body"]!)), "evento " + nome, limiteEmMs);
        return (JObject?)evento["body"] ?? new JObject();
    }

    public bool RecebeuEvento(string nome)
    {
        lock (_recebidas)
        {
            return _recebidas.Any(m => (string?)m["event"] == nome);
        }
    }

    public void CairSemAvisar() => _paraSessao.Dispose();

    public void Dispose()
    {
        _paraSessao.Dispose();
        Sessao.Wait(Limite);
        _daSessao.Dispose();
    }

    private void Receber()
    {
        try
        {
            while (_canal.Ler() is JObject mensagem)
            {
                lock (_recebidas)
                {
                    _recebidas.Add(mensagem);
                    Monitor.PulseAll(_recebidas);
                }
            }
        }
        catch (Exception erro) when (erro is ObjectDisposedException || erro is IOException)
        {
            // O teste terminou.
        }
    }

    private JObject Esperar(Func<JObject, bool> filtro, string descricao, int limiteEmMs = 4000)
    {
        DateTime fim = DateTime.UtcNow.AddMilliseconds(limiteEmMs);
        lock (_recebidas)
        {
            while (true)
            {
                JObject? achada = _recebidas.FirstOrDefault(filtro);
                if (achada != null)
                {
                    _recebidas.Remove(achada);
                    return achada;
                }

                TimeSpan resta = fim - DateTime.UtcNow;
                if (resta <= TimeSpan.Zero || !Monitor.Wait(_recebidas, resta))
                {
                    throw new TimeoutException("Não chegou: " + descricao);
                }
            }
        }
    }
}
