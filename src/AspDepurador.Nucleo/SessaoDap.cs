using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace AspDepurador.Nucleo;

/// <summary>Conduz uma sessão: atende os pedidos do Visual Studio e repassa a ele o que acontece no ASP.</summary>
public sealed class SessaoDap : IOuvinteAsp
{
    private const int IdDaThread = 1;
    private const int LimitePadraoDaExpressaoEmMs = 5000;
    private static readonly TimeSpan IntervaloDoVigia = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan LimiteDoVigia = TimeSpan.FromSeconds(12);
    private static readonly TimeSpan LimiteDasRetomadas = TimeSpan.FromSeconds(3);

    private readonly CanalDap _canal;
    private readonly IFabricaDeAlvos _fabrica;
    private readonly Action<string> _registrar;
    private readonly ManualResetEventSlim _encerrar = new ManualResetEventSlim();
    private readonly object _trava = new object();
    private readonly Queue<IParadaAsp> _paradasNaFila = new Queue<IParadaAsp>();
    private readonly List<Task> _retomadasNoEncerramento = new List<Task>();

    private IAlvoAsp? _alvo;
    private QuadroDeBreakpoints? _breakpoints;
    private IConexaoAsp? _conexao;
    private InspecaoDaParada? _inspecao;
    private Thread? _vigia;
    private int _proximoIdDeQuadro = 1;
    private bool _pausaPedida;
    private bool _encerrando;

    public SessaoDap(CanalDap canal, IFabricaDeAlvos fabrica, Action<string> registrar)
    {
        _canal = canal;
        _fabrica = fabrica;
        _registrar = registrar;
    }

    /// <summary>Atende até o Visual Studio desconectar ou deixar de existir. Nos dois casos, libera a página parada.</summary>
    public void Executar()
    {
        try
        {
            bool continua = true;
            while (continua)
            {
                JObject? pedido = _canal.Ler();
                continua = pedido != null && Atender(pedido);
            }
        }
        catch (IOException erro)
        {
            _registrar("O Visual Studio deixou de responder: " + erro.GetType().Name);
        }
        finally
        {
            Encerrar();
        }
    }

    public void AoCarregarDocumento(IDocumentoAsp documento)
    {
        _registrar("Documento carregado: " + documento.Nome);
        _breakpoints!.Incluir(documento);
    }

    public void AoDescarregarDocumento(IDocumentoAsp documento) => _breakpoints!.Remover(documento);

    public void AoParar(IParadaAsp parada)
    {
        lock (_trava)
        {
            if (_encerrando)
            {
                // Ninguém mais vai mandar esta parada seguir.
                _retomadasNoEncerramento.Add(Task.Run(() => TentarRetomar(parada, AcaoDeRetomada.Continuar)));
                return;
            }

            _paradasNaFila.Enqueue(parada);
        }

        // Quem avisa é o próprio ASP: ele precisa ser liberado antes de responder a perguntas sobre a parada.
        ThreadPool.QueueUserWorkItem(_ => ApresentarProximaParada());
    }

    private bool Atender(JObject pedido)
    {
        string comando = (string?)pedido["command"] ?? string.Empty;
        JObject argumentos = pedido["arguments"] as JObject ?? new JObject();
        _registrar("Pedido: " + comando);
        try
        {
            AtenderComando(pedido, comando, argumentos);
        }
        catch (DepuracaoException erro)
        {
            ResponderErro(pedido, erro.Message);
        }
        catch (Exception erro) when (!(erro is IOException))
        {
            // Um pedido que falha não pode encerrar a sessão com a página parada.
            _registrar($"Falha em {comando}: {erro.GetType().Name} 0x{erro.HResult:X8}");
            ResponderErro(pedido, Textos.FalhaNoPedido($"{erro.GetType().Name} 0x{erro.HResult:X8}"));
        }

        return comando != "disconnect";
    }

    private void AtenderComando(JObject pedido, string comando, JObject argumentos)
    {
        switch (comando)
        {
            case "initialize":
                Responder(pedido, new { supportsConfigurationDoneRequest = true, supportsEvaluateForHovers = true, supportsExceptionInfoRequest = true });
                break;
            case "launch":
            case "attach":
                Preparar(argumentos);
                Responder(pedido);
                EnviarEvento("initialized", new { });
                break;
            case "setBreakpoints":
                Responder(pedido, DefinirBreakpoints(argumentos));
                break;
            case "configurationDone":
                Responder(pedido);
                IniciarVigia();
                break;
            case "threads":
                Responder(pedido, new { threads = new[] { new { id = IdDaThread, name = Textos.PaginaAsp } } });
                break;
            case "stackTrace":
                Responder(pedido, MontarPilha(argumentos));
                break;
            case "scopes":
                Responder(pedido, MontarEscopos(argumentos));
                break;
            case "variables":
                Responder(pedido, MontarVariaveis(argumentos));
                break;
            case "evaluate":
                Avaliar(pedido, argumentos);
                break;
            case "continue":
                Responder(pedido, new { allThreadsContinued = true });
                Retomar(AcaoDeRetomada.Continuar);
                break;
            case "next":
                Responder(pedido);
                Retomar(AcaoDeRetomada.Avancar);
                break;
            case "stepIn":
                Responder(pedido);
                Retomar(AcaoDeRetomada.Entrar);
                break;
            case "stepOut":
                Responder(pedido);
                Retomar(AcaoDeRetomada.Sair);
                break;
            case "pause":
                Pausar();
                Responder(pedido);
                break;
            case "disconnect":
                Encerrar();
                Responder(pedido);
                break;
            case "exceptionInfo":
                Responder(pedido, MontarErro());
                break;
            case "setExceptionBreakpoints":
                Responder(pedido);
                break;
            default:
                ResponderErro(pedido, Textos.PedidoNaoSuportado(comando));
                break;
        }
    }

    private void Preparar(JObject argumentos)
    {
        string site = (string?)argumentos["site"] ?? throw new DepuracaoException(Textos.NenhumSite);
        _alvo = _fabrica.Preparar(site);
        _breakpoints = new QuadroDeBreakpoints(new ResolvedorDeCaminhos(_alvo.Pastas), InformarMudanca, Avisar);
        _registrar("Site: " + site);
    }

    // ---- breakpoints

    private object DefinirBreakpoints(JObject argumentos)
    {
        if (_breakpoints == null)
        {
            throw new DepuracaoException(Textos.NaoComecou);
        }

        string arquivo = (string?)argumentos["source"]?["path"] ?? throw new DepuracaoException(Textos.BreakpointSemArquivo);
        IEnumerable<int> linhas = (argumentos["breakpoints"] ?? new JArray()).Select(item => (int)item["line"]!);
        IReadOnlyList<BreakpointPedido> pedidos = _breakpoints.Definir(arquivo, linhas);
        _registrar($"Breakpoints em {arquivo}: {string.Join(", ", pedidos.Select(pedido => pedido.Linha))}");
        return new { breakpoints = pedidos.Select(Descrever).ToArray() };
    }

    private void InformarMudanca(BreakpointPedido pedido) => EnviarEvento("breakpoint", new { reason = "changed", breakpoint = Descrever(pedido) });

    private static object Descrever(BreakpointPedido pedido)
    {
        if (pedido.EstaAtivo)
        {
            return new { id = pedido.Id, verified = true, line = pedido.Linha };
        }

        return new { id = pedido.Id, verified = false, line = pedido.Linha, message = Textos.BreakpointPendente };
    }

    // ---- parada

    private void ApresentarProximaParada()
    {
        IParadaAsp parada;
        string motivo;
        lock (_trava)
        {
            if (_inspecao != null || _paradasNaFila.Count == 0)
            {
                return;
            }

            parada = _paradasNaFila.Dequeue();
            motivo = TraduzirMotivo(parada.Motivo);
            _pausaPedida = false;
            try
            {
                _inspecao = new InspecaoDaParada(parada, _proximoIdDeQuadro);
                _proximoIdDeQuadro = _inspecao.ProximoId;
            }
            catch (Exception erro)
            {
                _registrar($"Falha ao ler a pilha: {erro.GetType().Name} 0x{erro.HResult:X8}");
                _inspecao = null;
            }
        }

        if (_inspecao == null)
        {
            // Sem a pilha não há o que mostrar, e a página não pode ficar presa.
            TentarRetomar(parada, AcaoDeRetomada.Continuar);
            ApresentarProximaParada();
            return;
        }

        if (parada.Motivo == MotivoDaParada.Erro)
        {
            MostrarNaSaida(DescreverErro(parada));
            if (ObterPrimeiroQuadro()?.Documento == null)
            {
                // Sem um arquivo para mostrar, parar só prenderia o site.
                Retomar(AcaoDeRetomada.SeguirComErro);
                return;
            }
        }

        _registrar($"Parou ({motivo}) em {DescreverPrimeiroQuadro()}");
        InformarParada(motivo);
    }

    private void InformarParada(string motivo) => EnviarEvento("stopped", new { reason = motivo, threadId = IdDaThread, allThreadsStopped = true });

    private static string TraduzirMotivo(MotivoDaParada motivo)
    {
        switch (motivo)
        {
            case MotivoDaParada.Passo:
                return "step";
            case MotivoDaParada.Pausa:
                return "pause";
            case MotivoDaParada.Erro:
                return "exception";
            default:
                return "breakpoint";
        }
    }

    private IQuadroAsp? ObterPrimeiroQuadro() => _inspecao?.ListarQuadros().Select(par => par.Value).FirstOrDefault();

    /// <summary>A descrição vem da página e pode ter dados dela: vai para a tela, nunca para o log.</summary>
    private string DescreverErro(IParadaAsp parada)
    {
        IQuadroAsp? quadro = ObterPrimeiroQuadro();
        string local = Textos.ErroDeExecucao(quadro?.Documento?.Nome, quadro?.Linha);
        if (string.IsNullOrWhiteSpace(parada.DescricaoDoErro))
        {
            return local;
        }

        return local + ": " + parada.DescricaoDoErro;
    }

    private object MontarErro()
    {
        IParadaAsp parada = ObterInspecao().Parada;
        if (parada.Motivo != MotivoDaParada.Erro)
        {
            throw new DepuracaoException(Textos.ParadaSemErro);
        }

        return new { exceptionId = "VBScript", description = DescreverErro(parada), breakMode = "unhandled" };
    }

    private string DescreverPrimeiroQuadro()
    {
        IQuadroAsp? quadro = ObterPrimeiroQuadro();
        return $"{quadro?.Documento?.Nome}, linha {quadro?.Linha}";
    }

    private void Retomar(AcaoDeRetomada acao)
    {
        InspecaoDaParada? inspecao;
        lock (_trava)
        {
            // Sai antes de retomar: a próxima parada pode chegar em seguida.
            inspecao = _inspecao;
            _inspecao = null;
        }

        if (inspecao != null && !TentarRetomar(inspecao.Parada, acao))
        {
            ManterParada(inspecao);
            return;
        }

        ApresentarProximaParada();
    }

    /// <summary>O ASP recusou a retomada: a página continua parada, e o usuário pode tentar de novo.</summary>
    private void ManterParada(InspecaoDaParada inspecao)
    {
        lock (_trava)
        {
            if (_encerrando || _inspecao != null)
            {
                _paradasNaFila.Enqueue(inspecao.Parada);
                return;
            }

            _inspecao = inspecao;
        }

        Avisar(Textos.NaoRetomou);
        InformarParada(TraduzirMotivo(inspecao.Parada.Motivo));
    }

    private bool TentarRetomar(IParadaAsp parada, AcaoDeRetomada acao)
    {
        try
        {
            // Depois de um erro não há como andar passo a passo: a página termina mostrando o erro.
            if (parada.Motivo == MotivoDaParada.Erro)
            {
                acao = AcaoDeRetomada.SeguirComErro;
            }

            parada.Retomar(acao);
            return true;
        }
        catch (Exception erro)
        {
            _registrar($"Falha ao retomar: {erro.GetType().Name} 0x{erro.HResult:X8}");
            return false;
        }
    }

    private void Pausar()
    {
        IConexaoAsp conexao = _conexao ?? throw new DepuracaoException(Textos.NenhumaPaginaAberta);
        if (!_pausaPedida)
        {
            _pausaPedida = true;
            conexao.Pausar();
        }
    }

    private InspecaoDaParada ObterInspecao()
    {
        lock (_trava)
        {
            return _inspecao ?? throw new DepuracaoException(Textos.NenhumaPaginaParada);
        }
    }

    private object MontarPilha(JObject argumentos)
    {
        IReadOnlyList<KeyValuePair<int, IQuadroAsp>> quadros = ObterInspecao().ListarQuadros();
        int inicio = (int?)argumentos["startFrame"] ?? 0;
        int quantidade = (int?)argumentos["levels"] ?? 0;
        if (quantidade <= 0)
        {
            quantidade = quadros.Count;
        }

        return new
        {
            totalFrames = quadros.Count,
            stackFrames = quadros.Skip(inicio).Take(quantidade).Select(par => MontarQuadro(par.Key, par.Value)).ToArray(),
        };
    }

    private object MontarQuadro(int id, IQuadroAsp quadro)
    {
        string? arquivo = null;
        if (quadro.Documento != null)
        {
            arquivo = _breakpoints!.ObterArquivo(quadro.Documento);
        }

        if (arquivo == null)
        {
            return new { id, name = quadro.Descricao, line = quadro.Linha, column = 1 };
        }

        return new
        {
            id,
            name = quadro.Descricao,
            line = quadro.Linha,
            column = 1,
            endLine = quadro.Linha,
            endColumn = 1 + quadro.Tamanho,
            source = new { name = Path.GetFileName(arquivo), path = arquivo },
        };
    }

    private object MontarEscopos(JObject argumentos)
    {
        IReadOnlyList<EscopoDeVariaveis> escopos = ObterInspecao().ListarEscopos(ObterIdDoQuadro(argumentos));
        return new { scopes = escopos.Select(escopo => new { name = escopo.Nome, variablesReference = escopo.Referencia, expensive = escopo.EhCaro }).ToArray() };
    }

    private object MontarVariaveis(JObject argumentos)
    {
        InspecaoDaParada inspecao = ObterInspecao();
        IReadOnlyList<IVariavelAsp> variaveis = inspecao.ListarVariaveis((int?)argumentos["variablesReference"] ?? 0);
        return new
        {
            variables = variaveis.Select(variavel => new
            {
                name = variavel.Nome,
                value = variavel.Valor,
                type = variavel.Tipo,
                variablesReference = inspecao.ObterReferenciaDosMembros(variavel),
            }).ToArray(),
        };
    }

    private void Avaliar(JObject pedido, JObject argumentos)
    {
        InspecaoDaParada inspecao = ObterInspecao();
        string expressao = ((string?)argumentos["expression"] ?? string.Empty).Trim();
        int quadro = ObterIdDoQuadro(argumentos);
        IVariavelAsp? resultado;
        if ((string?)argumentos["context"] == "hover")
        {
            // Passar o mouse nunca pode executar código do site.
            resultado = inspecao.ProcurarVariavel(quadro, expressao);
        }
        else
        {
            int limite = (int?)argumentos["timeout"] ?? LimitePadraoDaExpressaoEmMs;
            resultado = inspecao.ObterQuadro(quadro).Avaliar(expressao, TimeSpan.FromMilliseconds(limite));
        }

        if (resultado == null)
        {
            ResponderErro(pedido, Textos.NaoEhVariavel);
            return;
        }

        if (resultado.EhErro)
        {
            ResponderErro(pedido, resultado.Valor);
            return;
        }

        Responder(pedido, new { result = resultado.Valor, type = resultado.Tipo, variablesReference = inspecao.ObterReferenciaDosMembros(resultado) });
    }

    private static int ObterIdDoQuadro(JObject argumentos) => (int?)argumentos["frameId"] ?? throw new DepuracaoException(Textos.PedidoSemQuadro);

    // ---- conexão

    private void IniciarVigia()
    {
        _vigia = new Thread(Vigiar) { IsBackground = true, Name = "Vigia da conexão" };
        _vigia.SetApartmentState(ApartmentState.MTA);
        _vigia.Start();
    }

    /// <summary>Conecta quando o site entra no ar e volta a esperar quando o pool é reciclado.</summary>
    private void Vigiar()
    {
        bool avisouEspera = false;
        try
        {
            do
            {
                IConexaoAsp? conexao = _conexao;
                if (conexao == null)
                {
                    conexao = _alvo!.TentarConectar(this);
                    _conexao = conexao;
                    if (conexao != null)
                    {
                        avisouEspera = false;
                        Avisar(Textos.Conectado);
                    }
                    else if (!avisouEspera)
                    {
                        avisouEspera = true;
                        Avisar(Textos.AguardandoSite);
                    }
                }
                else if (!conexao.EstaAtiva && !_encerrar.IsSet)
                {
                    PerderConexao();
                }
            }
            while (!_encerrar.Wait(IntervaloDoVigia));
        }
        catch (Exception erro)
        {
            string mensagem = Textos.FalhaEncerrou($"{erro.GetType().Name} 0x{erro.HResult:X8}");
            if (erro is DepuracaoException)
            {
                mensagem = erro.Message;
            }

            Avisar(mensagem);
            EnviarEvento("terminated", new { });
        }
    }

    private void PerderConexao()
    {
        Avisar(Textos.SiteSaiuDoAr);
        bool haviaParada;
        lock (_trava)
        {
            haviaParada = _inspecao != null;
            _pausaPedida = false;
        }

        // Na reciclagem, o processo antigo ainda pode ter páginas terminando.
        LimparAsp(_breakpoints!.DesmarcarTudo);
        _breakpoints.EsquecerDocumentos();
        if (haviaParada)
        {
            EnviarEvento("continued", new { threadId = IdDaThread, allThreadsContinued = true });
        }
    }

    private void Encerrar()
    {
        lock (_trava)
        {
            if (_encerrando)
            {
                return;
            }

            _encerrando = true;
        }

        _encerrar.Set();
        if (_breakpoints == null)
        {
            return;
        }

        // A página parada vem primeiro: o vigia pode estar esperando uma resposta do IIS.
        LimparAsp(_breakpoints.Encerrar);
        if (_vigia?.Join(LimiteDoVigia) == false)
        {
            _registrar("O vigia da conexão não terminou a tempo");
        }

        // O vigia pode ter se conectado durante a primeira limpeza.
        LimparAsp(_breakpoints.Encerrar);
        EsperarRetomadas();
        _registrar("Sessão encerrada");
    }

    private void LimparAsp(Action desmarcar)
    {
        try
        {
            desmarcar();
        }
        catch (Exception erro)
        {
            _registrar($"Falha ao remover breakpoints: {erro.GetType().Name} 0x{erro.HResult:X8}");
        }

        LiberarParadas();
        Desconectar();
    }

    private void EsperarRetomadas()
    {
        Task[] retomadas;
        lock (_trava)
        {
            retomadas = _retomadasNoEncerramento.ToArray();
        }

        Task.WaitAll(retomadas, LimiteDasRetomadas);
    }

    private void LiberarParadas()
    {
        var paradas = new List<IParadaAsp>();
        lock (_trava)
        {
            if (_inspecao != null)
            {
                paradas.Add(_inspecao.Parada);
                _inspecao = null;
            }

            paradas.AddRange(_paradasNaFila);
            _paradasNaFila.Clear();
        }

        foreach (IParadaAsp parada in paradas)
        {
            TentarRetomar(parada, AcaoDeRetomada.Continuar);
        }
    }

    private void Desconectar()
    {
        IConexaoAsp? conexao = Interlocked.Exchange(ref _conexao, null);
        try
        {
            conexao?.Dispose();
        }
        catch (Exception erro)
        {
            _registrar($"Falha ao desconectar: {erro.GetType().Name} 0x{erro.HResult:X8}");
        }
    }

    // ---- mensagens

    private void Avisar(string texto)
    {
        _registrar(texto);
        MostrarNaSaida(texto);
    }

    /// <summary>Mostra ao usuário sem gravar no log.</summary>
    private void MostrarNaSaida(string texto)
    {
        EnviarEvento("output", new { category = "console", output = texto + Environment.NewLine });
    }

    private void Responder(JObject pedido, object? corpo = null) => Enviar(new JObject
    {
        ["type"] = "response",
        ["request_seq"] = pedido["seq"],
        ["success"] = true,
        ["command"] = pedido["command"],
        ["body"] = JObject.FromObject(corpo ?? new object()),
    });

    private void ResponderErro(JObject pedido, string mensagem) => Enviar(new JObject
    {
        ["type"] = "response",
        ["request_seq"] = pedido["seq"],
        ["success"] = false,
        ["command"] = pedido["command"],
        ["message"] = mensagem,
        ["body"] = JObject.FromObject(new { error = new { id = 1, format = mensagem.Replace("{", "{{").Replace("}", "}}"), showUser = true } }),
    });

    private void EnviarEvento(string nome, object corpo) => Enviar(new JObject { ["type"] = "event", ["event"] = nome, ["body"] = JObject.FromObject(corpo) });

    private void Enviar(JObject mensagem)
    {
        try
        {
            _canal.Enviar(mensagem);
        }
        catch (IOException)
        {
            // O Visual Studio caiu. A leitura também termina, e o encerramento libera a página.
        }
        catch (ObjectDisposedException)
        {
            // Idem.
        }
    }
}
