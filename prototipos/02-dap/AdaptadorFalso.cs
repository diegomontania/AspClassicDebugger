// PROTÓTIPO DESCARTÁVEL. Pergunta: o VS 2026 aceita um adaptador nosso e mostra a parada em um .asp?
// Fala DAP pela entrada e saída padrão e finge executar pagina.asp. Não usa IIS.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using Mapa = System.Collections.Generic.Dictionary<string, object>;

static class AdaptadorFalso {
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
    static readonly Stream Entrada = Console.OpenStandardInput(), Saida = Console.OpenStandardOutput();
    static readonly Dictionary<string, List<int>> Breakpoints = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
    static StreamWriter log; static int sequencia, idBreakpoint;
    static string pagina, include; static int linhaPagina = 5, linhaInclude; // linhaInclude 0 = fora da função

    static void Main() {
        string pasta = AppDomain.CurrentDomain.BaseDirectory;
        log = new StreamWriter(Path.Combine(pasta, "adaptador.log"), false, new UTF8Encoding(false)) { AutoFlush = true };
        Registrar("INICIADO", "");
        try { Mapa pedido; while ((pedido = Ler()) != null) Tratar(pedido); } catch (Exception e) { Registrar("ERRO", e.ToString()); }
        Registrar("ENCERRADO", "");
    }
    static void Registrar(string tipo, string texto) { lock (Json) log.WriteLine("{0:HH:mm:ss.fff} {1} {2}", DateTime.Now, tipo, texto); }

    static Mapa Ler() {
        int tamanho = 0;
        while (true) {
            var linha = new StringBuilder(); int b;
            while ((b = Entrada.ReadByte()) != '\n') { if (b < 0) return null; if (b != '\r') linha.Append((char)b); }
            if (linha.Length == 0) break;
            if (linha.ToString().StartsWith("Content-Length:")) tamanho = int.Parse(linha.ToString().Substring(15));
        }
        var dados = new byte[tamanho]; int lidos = 0, n;
        while (lidos < tamanho) { if ((n = Entrada.Read(dados, lidos, tamanho - lidos)) == 0) return null; lidos += n; }
        string texto = Encoding.UTF8.GetString(dados); Registrar("<--", texto);
        return Json.Deserialize<Mapa>(texto);
    }
    static void Enviar(Mapa mensagem) {
        lock (Saida) {
            mensagem["seq"] = ++sequencia; string texto = Json.Serialize(mensagem); byte[] corpo = Encoding.UTF8.GetBytes(texto);
            byte[] cabecalho = Encoding.ASCII.GetBytes("Content-Length: " + corpo.Length + "\r\n\r\n");
            Saida.Write(cabecalho, 0, cabecalho.Length); Saida.Write(corpo, 0, corpo.Length); Saida.Flush(); Registrar("-->", texto);
        }
    }
    static void Evento(string nome, object corpo) { Enviar(new Mapa { { "type", "event" }, { "event", nome }, { "body", corpo } }); }
    static void Parar(string motivo) { ThreadPool.QueueUserWorkItem(_ => { Thread.Sleep(200); Evento("stopped", new { reason = motivo, threadId = 1, allThreadsStopped = true }); }); }
    static bool TemBreakpoint(string arquivo, int linha) { List<int> linhas; lock (Breakpoints) return Breakpoints.TryGetValue(arquivo, out linhas) && linhas.Contains(linha); }

    static void Continuar() {
        // Percorre o programa fingido até o próximo breakpoint; sem nenhum, a "página" termina e recomeça.
        for (int i = 0; i < 40; i++) { Avancar(true); if (TemBreakpoint(linhaInclude > 0 ? include : pagina, linhaInclude > 0 ? linhaInclude : linhaPagina)) { Parar("breakpoint"); return; } }
    }
    static void Avancar(bool entrar) {
        if (linhaInclude > 0) { if (++linhaInclude > 5) { linhaInclude = 0; linhaPagina = 7; } }
        else if (linhaPagina == 6 && entrar) linhaInclude = 4;
        else if (++linhaPagina > 8) linhaPagina = 5;
    }

    static void Tratar(Mapa pedido) {
        string comando = (string)pedido["command"]; object bruto; pedido.TryGetValue("arguments", out bruto); var argumentos = bruto as Mapa ?? new Mapa();
        object corpo = new { }; Action depois = null;
        switch (comando) {
            case "initialize": corpo = new { supportsConfigurationDoneRequest = true, supportsEvaluateForHovers = true }; break;
            case "launch": case "attach":
                pagina = (string)argumentos["program"]; include = Path.Combine(Path.GetDirectoryName(pagina), "comum.inc");
                depois = () => Evento("initialized", new { }); break;
            case "setBreakpoints":
                string arquivo = (string)((Mapa)argumentos["source"])["path"];
                var linhas = ((System.Collections.ArrayList)argumentos["breakpoints"]).Cast<Mapa>().Select(b => (int)b["line"]).ToList();
                lock (Breakpoints) Breakpoints[arquivo] = linhas;
                // Começam pendentes e são ativados depois, como acontecerá com página ainda não aberta.
                var criados = linhas.Select(l => new { id = ++idBreakpoint, line = l }).ToList();
                corpo = new { breakpoints = criados.Select(c => new { c.id, verified = false, c.line, message = "A página ainda não foi aberta." }).ToArray() };
                depois = () => ThreadPool.QueueUserWorkItem(_ => { Thread.Sleep(700); foreach (var c in criados) Evento("breakpoint", new { reason = "changed", breakpoint = new { c.id, verified = true, c.line } }); }); break;
            case "configurationDone": linhaPagina = 8; depois = () => ThreadPool.QueueUserWorkItem(_ => { Thread.Sleep(1500); Continuar(); }); break;
            case "threads": corpo = new { threads = new[] { new { id = 1, name = "Página ASP" } } }; break;
            case "stackTrace":
                var quadros = new List<object>();
                if (linhaInclude > 0) quadros.Add(new { id = 2, name = "Somar", line = linhaInclude, column = 1, source = new { name = "comum.inc", path = include } });
                quadros.Add(new { id = 1, name = "pagina.asp", line = linhaPagina, column = 1, source = new { name = "pagina.asp", path = pagina } });
                corpo = new { stackFrames = quadros, totalFrames = quadros.Count }; break;
            case "scopes": corpo = new { scopes = new[] { new { name = "Locais", variablesReference = 10, expensive = false }, new { name = "Globais", variablesReference = 20, expensive = true } } }; break;
            case "variables":
                corpo = (int)argumentos["variablesReference"] == 10
                    ? new { variables = new[] { new { name = "contador", value = linhaPagina >= 7 ? "42" : "41", type = "Integer", variablesReference = 0 } } }
                    : new { variables = new[] { new { name = "usuarioGlobal", value = "\"teste\"", type = "String", variablesReference = 0 } } }; break;
            case "evaluate": corpo = new { result = "avaliado: " + argumentos["expression"], variablesReference = 0 }; break;
            case "continue": corpo = new { allThreadsContinued = true }; depois = Continuar; break;
            case "next": depois = () => { Avancar(false); Parar("step"); }; break;
            case "stepIn": depois = () => { Avancar(true); Parar("step"); }; break;
            case "stepOut": depois = () => { if (linhaInclude > 0) { linhaInclude = 0; linhaPagina = 7; } Parar("step"); }; break;
            case "disconnect": depois = () => Environment.Exit(0); break;
        }
        Enviar(new Mapa { { "type", "response" }, { "request_seq", pedido["seq"] }, { "success", true }, { "command", comando }, { "body", corpo } });
        if (depois != null) depois();
    }
}
