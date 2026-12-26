// PROTÓTIPO DESCARTÁVEL. Perguntas: dá para parar na primeira visita, na linha certa de um include, e andar passo a passo?
// Compilado junto com ../01-conexao/Prototipo.cs, de onde vêm as interfaces. Uso: Cenarios.exe <pid> [parte2]
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Threading;

[ComImport, Guid("51973C35-CB0C-11d0-B5C9-00A0244A0E7A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDebugApplicationNodeEvents {
    [PreserveSig] int onAddChild(IDebugApplicationNode filho);
    [PreserveSig] int onRemoveChild(IDebugApplicationNode filho);
    [PreserveSig] int onDetach();
    [PreserveSig] int onAttach(IDebugApplicationNode pai);
}

[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
public class OuvinteDeNos : IDebugApplicationNodeEvents {
    public int onAddChild(IDebugApplicationNode filho) { try { Cenarios.NoNovo(filho, "evento"); } catch (Exception e) { Saida.Escrever("onAddChild: {0}", e.Message); } return 0; }
    public int onRemoveChild(IDebugApplicationNode filho) { return 0; }
    public int onDetach() { return 0; }
    public int onAttach(IDebugApplicationNode pai) { return 0; }
}

static class Cenarios {
    const string Site = "http://127.0.0.1:8099/", Pasta = @"C:\ProgramData\AspClassicDebugger\site\";
    static readonly Dictionary<string, int[]> Pendentes = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase);
    static readonly List<IDebugCodeContext> Ativos = new List<IDebugCodeContext>();
    static readonly OuvinteDeNos Ouvinte = new OuvinteDeNos();
    static readonly Depurador Dep = new Depurador();
    static IRemoteDebugApplication app; static bool usarEventos = true; static int falhas;

    [MTAThread] static int Main(string[] args) {
        Console.OutputEncoding = new UTF8Encoding(false);
        Programa.CoInitializeSecurity(IntPtr.Zero, -1, IntPtr.Zero, IntPtr.Zero, 1, 3, IntPtr.Zero, 0, IntPtr.Zero);
        app = Programa.ObterAplicacao(uint.Parse(args[0]), "Active");
        if (app == null || !Saida.Ok("ConnectDebugger", app.ConnectDebugger(Dep))) return 2;
        try {
            IDebugApplicationNode raiz; app.GetRootNode(out raiz); Ouvir(raiz, 0);
            if (args.Length > 1) { ParteDois(); return falhas; }
            string marca = DateTime.Now.ToString("HHmmss");
            Cenario("1. primeira visita, pelo aviso de documento novo", () => PrimeiraVisita("visita" + marca + "a.asp"));
            Cenario("2. primeira visita, por CauseBreak", () => { usarEventos = false; PrimeiraVisitaComPausa("visita" + marca + "b.asp"); });
            usarEventos = true;
            Cenario("3. include e passo a passo", Include);
            Cenario("4. mesmo include em outra página", OutraPagina);
            Cenario("5. página editada durante a sessão", () => Edicao("visita" + marca + "c.asp"));
        }
        finally { Limpar(); Saida.Ok("DisconnectDebugger", app.DisconnectDebugger()); foreach (string f in Directory.GetFiles(Pasta, "visita*.asp")) File.Delete(f); }
        Saida.Escrever("RESULTADO: {0} cenário(s) com falha", falhas);
        return falhas;
    }
    static void Cenario(string nome, Action acao) {
        Saida.Escrever("===== {0}", nome);
        try { acao(); Saida.Escrever("PASSOU: {0}", nome); }
        catch (Exception e) { falhas++; Saida.Escrever("FALHOU: {0}: {1}", nome, e.Message); while (Dep.Parou.WaitOne(500)) Continuar(1); }
        Limpar(); Thread.Sleep(200);
    }
    static void Limpar() { lock (Ativos) { foreach (var c in Ativos) try { c.SetBreakPoint(0); } catch { } Ativos.Clear(); } lock (Pendentes) Pendentes.Clear(); }

    static void PrimeiraVisita(string pagina) {
        Criar(pagina, 0); lock (Pendentes) Pendentes[pagina] = new[] { 4 };
        Programa.Pedir(pagina, Site + pagina); Esperar(pagina, 4); Continuar(1); Livre();
    }
    static void PrimeiraVisitaComPausa(string pagina) {
        Criar(pagina, 0); lock (Pendentes) Pendentes[pagina] = new[] { 4 };
        Saida.Ok("CauseBreak", app.CauseBreak()); Programa.Pedir(pagina, Site + pagina);
        string onde = Parada(); IDebugApplicationNode raiz; app.GetRootNode(out raiz); Aplicar(raiz);
        if (onde != pagina + ":4") { Continuar(1); Esperar(pagina, 4); }
        Continuar(1); Livre();
    }
    static void Include() {
        lock (Pendentes) Pendentes["incluir.asp"] = new[] { 7 };
        Programa.Pedir("incluir.asp", Site + "incluir.asp"); Esperar("incluir.asp", 7); MostrarArvore(); Variaveis();
        Continuar(2); Esperar("comum.inc", 5, "F11"); Variaveis();
        Continuar(3); Esperar("comum.inc", 6, "F10");
        Continuar(4); string volta = Parada("Shift+F11"); if (!volta.StartsWith("incluir.asp:")) throw new Exception("Shift+F11 foi para " + volta);
        if (volta == "incluir.asp:7") { Continuar(3); Esperar("incluir.asp", 8, "F10"); }
        Continuar(1); Livre();
        Limpar(); lock (Pendentes) Pendentes["comum.inc"] = new[] { 5 };
        IDebugApplicationNode raiz; app.GetRootNode(out raiz); Aplicar(raiz);
        Programa.Pedir("incluir.asp", Site + "incluir.asp"); Esperar("comum.inc", 5, "breakpoint no include"); Continuar(1); Livre();
    }
    static void OutraPagina() {
        File.SetLastWriteTime(Pasta + "incluir2.asp", DateTime.Now);
        lock (Pendentes) Pendentes["comum.inc"] = new[] { 5 };
        IDebugApplicationNode raiz; app.GetRootNode(out raiz); Aplicar(raiz);
        Programa.Pedir("incluir2.asp", Site + "incluir2.asp"); Esperar("comum.inc", 5); Continuar(1); Livre();
    }
    static void Edicao(string pagina) {
        Criar(pagina, 0); lock (Pendentes) Pendentes[pagina] = new[] { 4 };
        Programa.Pedir(pagina, Site + pagina); Esperar(pagina, 4); Continuar(1); Livre();
        Criar(pagina, 1); File.SetLastWriteTime(Pasta + pagina, DateTime.Now.AddSeconds(3));
        lock (Pendentes) Pendentes[pagina] = new[] { 5 }; // o VS desloca o breakpoint junto com a linha
        Thread.Sleep(1200); Programa.Pedir(pagina + " editada", Site + pagina); Esperar(pagina, 5, "depois de editar"); Continuar(1); Livre();
    }
    // ---- parte 2: identifica os arquivos pelo caminho na URL, porque os nomes se repetem
    static bool porUrl;
    static void ParteDois() {
        porUrl = true;
        Cenario("6. includes por ../ e virtual, nomes repetidos e include dentro de include", () => {
            Marcar("/lib/comum.inc", 5); Tocar("sub\\pagina.asp");
            Programa.Pedir("sub/pagina.asp", Site + "sub/pagina.asp"); Esperar("/lib/comum.inc", 5); MostrarArvore(); Continuar(1);
            Esperar("/lib/comum.inc", 5, "segunda chamada"); Continuar(1); Livre(); // não pode ter parado no /comum.inc
            Limpar(); Marcar("/comum.inc", 5); Programa.Pedir("sub/pagina.asp", Site + "sub/pagina.asp"); Esperar("/comum.inc", 5, "include por ../"); Continuar(1); Livre();
        });
        Cenario("6b. dois includes por ../ com o mesmo nome", () => {
            Marcar("/comum.inc", 5); Tocar("sub\\dupla.asp"); Programa.Pedir("sub/dupla.asp", Site + "sub/dupla.asp"); Esperar("/comum.inc", 5); Continuar(1); Livre();
            Limpar(); Marcar("/lib/comum.inc", 5); Programa.Pedir("sub/dupla.asp", Site + "sub/dupla.asp"); Esperar("/lib/comum.inc", 5); Continuar(1); Livre();
        });
        Cenario("6c. include em subpasta, sem ../", () => { Marcar("/lib/comum.inc", 5); Tocar("raiz.asp"); Programa.Pedir("raiz.asp", Site + "raiz.asp"); Esperar("/lib/comum.inc", 5); Continuar(1); Livre(); });
        Cenario("7. HTML misturado com script", () => {
            Marcar("/mista.asp", 5); Tocar("mista.asp"); Programa.Pedir("mista.asp", Site + "mista.asp"); Esperar("/mista.asp", 5);
            string ultimo = ""; for (int i = 0; i < 14; i++) { Continuar(3); if (!Dep.Parou.WaitOne(1500)) { ultimo = "terminou"; break; } Saida.Escrever("  F10: {0}", Descrever()); }
            if (ultimo != "terminou") { Continuar(1); Livre(); }
        });
        Cenario("8. breakpoint em linha só de HTML", () => {
            Marcar("/mista.asp", 10); Programa.Pedir("mista.asp", Site + "mista.asp");
            if (Dep.Parou.WaitOne(2500)) { Saida.Escrever("  parou em {0}", Descrever()); Continuar(1); while (Dep.Parou.WaitOne(1200)) Continuar(1); } else Saida.Escrever("  não parou");
        });
        Cenario("9. expressões digitadas", () => {
            Marcar("/mista.asp", 16); Marcar("/incluir.asp", 8);
            Programa.Pedir("mista.asp", Site + "mista.asp"); Esperar("/mista.asp", 16);
            Avaliar("Session(\"usuario\")", "\"ana\""); Avaliar("i + 1", "4"); Avaliar("Request.ServerVariables(\"SCRIPT_NAME\")", null); Avaliar("naoExiste.Metodo()", null); Avaliar("1 +", null);
            Continuar(1); Livre();
            Programa.Pedir("incluir.asp", Site + "incluir.asp"); Esperar("/incluir.asp", 8); Avaliar("Somar(contador)", "43"); Avaliar("contador", "42"); Continuar(1); Livre();
        });
        Cenario("10. página chamada por Server.Execute", () => {
            Marcar("/simples.asp", 5); Tocar("simples.asp"); Programa.Pedir("mista.asp", Site + "mista.asp"); Esperar("/simples.asp", 5); Continuar(1); Livre();
        });
    }
    // O ASP não informa a URL de include com "../": o caminho sai da diretiva #include do arquivo que o inclui.
    static readonly Dictionary<object, string> Caminhos = new Dictionary<object, string>();
    static string Caminho(IDebugApplicationNode no) {
        string url = Nome(no, 3); if (!url.StartsWith("(0x")) return CaminhoUrl(url);
        IDebugApplicationNode pai; if (no.GetParent(out pai) < 0 || pai == null) return url;
        string doPai = Caminho(pai), arquivoPai = Pasta + doPai.TrimStart('/').Replace('/', '\\'), nome = Nome(no, 1);
        if (!File.Exists(arquivoPai)) return url;
        var candidatos = new List<string>();
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(arquivoPai, Encoding.GetEncoding(1252)), "#include\\s+file\\s*=\\s*[\"']([^\"']+)[\"']", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) {
            string completo = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(arquivoPai), m.Groups[1].Value.Trim().Replace('/', '\\')));
            if (Path.GetFileName(completo).Equals(Arquivo(nome), StringComparison.OrdinalIgnoreCase) && !candidatos.Contains(completo)) candidatos.Add(completo);
        }
        if (candidatos.Count > 1) { string conteudo = Conteudo(no); candidatos.RemoveAll(c => Limpo(File.ReadAllText(c, Encoding.GetEncoding(1252))) != Limpo(conteudo)); }
        if (candidatos.Count != 1) { Saida.Escrever("    {0}: {1} candidatos", nome, candidatos.Count); return url; }
        return "/" + candidatos[0].Substring(Pasta.Length).Replace('\\', '/');
    }
    static string Limpo(string texto) { return texto.Replace("\r", "").TrimEnd(); }
    static string Conteudo(IDebugApplicationNode no) {
        object documento; no.GetDocument(out documento); var texto = documento as IDebugDocumentText; if (texto == null) return "";
        uint linhas, total; texto.GetSize(out linhas, out total);
        foreach (bool comAtributos in new[] { true, false }) foreach (bool cheio in new[] { false, true }) {
            uint lidos = cheio ? total : 0; IntPtr memoria = Marshal.AllocCoTaskMem((int)total * 2 + 2), atributos = comAtributos ? Marshal.AllocCoTaskMem((int)total * 2 + 2) : IntPtr.Zero;
            for (int b = 0; b < total * 2 + 2; b++) { Marshal.WriteByte(memoria, b, 0); if (comAtributos) Marshal.WriteByte(atributos, b, 0); }
            try {
                int hr = texto.GetText(0, memoria, atributos, ref lidos, total);
                Saida.Escrever("    GetText {0} (atributos {1}, contagem inicial {2}): 0x{3:X8}, {4} de {5}", Nome(no, 1), comAtributos, cheio ? "cheia" : "zero", hr, lidos, total);
                if (hr >= 0 && lidos > 0) return Marshal.PtrToStringUni(memoria, (int)lidos);
            }
            finally { Marshal.FreeCoTaskMem(memoria); if (comAtributos) Marshal.FreeCoTaskMem(atributos); }
        }
        return "";
    }
    static void Tocar(string arquivo) { File.SetLastWriteTime(Pasta + arquivo, DateTime.Now); }
    static void Marcar(string url, params int[] linhas) { lock (Pendentes) Pendentes[url] = linhas; IDebugApplicationNode raiz; app.GetRootNode(out raiz); Aplicar(raiz); }
    static void Avaliar(string codigo, string esperado) {
        IEnumDebugStackFrames quadros; QuadroPilha q; uint n; IDebugExpression expressao; Dep.Parada.EnumStackFrames(out quadros); quadros.Next(1, out q, out n);
        int hr = ((IDebugExpressionContext)q.quadro).ParseLanguageText(codigo, 10, "", 1, out expressao); // 1 = é uma expressão
        if (hr < 0) { Saida.Escrever("  {0} => erro ao interpretar 0x{1:X8}", codigo, hr); if (esperado != null) throw new Exception("não avaliou " + codigo); return; }
        hr = expressao.Start(IntPtr.Zero); for (int i = 0; i < 60 && expressao.QueryIsComplete() != 0; i++) Thread.Sleep(20);
        int resultado; string valor; int obter = expressao.GetResultAsString(out resultado, out valor);
        Saida.Escrever("  {0} => {1} (início 0x{2:X8}, obter 0x{3:X8}, resultado 0x{4:X8})", codigo, valor, hr, obter, resultado);
        if (esperado != null && valor != esperado) throw new Exception(codigo + ": esperava " + esperado + ", veio " + valor);
    }

    static void Criar(string pagina, int linhasExtras) {
        var texto = new StringBuilder("<%@ Language=\"VBScript\" %>\r\n<%\r\n"); for (int i = 0; i < linhasExtras; i++) texto.Append("' linha nova\r\n");
        File.WriteAllText(Pasta + pagina, texto + "x = 1\r\nx = x + 1\r\nResponse.Write \"x=\" & x\r\n%>\r\n", Encoding.GetEncoding(1252));
    }

    // ---- documentos e breakpoints
    static void Ouvir(IDebugApplicationNode no, int nivel) {
        var pontos = no as IConnectionPointContainer; int hr = 0;
        if (pontos == null) { Saida.Escrever("nó sem IConnectionPointContainer"); return; }
        try { Guid iid = typeof(IDebugApplicationNodeEvents).GUID; IConnectionPoint ponto; int cookie; pontos.FindConnectionPoint(ref iid, out ponto); ponto.Advise(Ouvinte, out cookie); }
        catch (Exception e) { hr = Marshal.GetHRForException(e); }
        if (hr != 0) Saida.Escrever("inscrição no nó {0}: 0x{1:X8}", Nome(no, 1), hr);
        foreach (var filho in Filhos(no)) Ouvir(filho, nivel + 1);
    }
    public static void NoNovo(IDebugApplicationNode no, string origem) {
        if (!usarEventos) return;
        Saida.Escrever(">>> documento novo ({0}): {1}", origem, Nome(no, 1)); Ouvir(no, 0); Aplicar(no);
    }
    static string Nome(IDebugApplicationNode no, int tipo) { string nome; int hr = no.GetName(tipo, out nome); return hr >= 0 ? nome : string.Format("(0x{0:X8})", hr); }
    static List<IDebugApplicationNode> Filhos(IDebugApplicationNode no) {
        var lista = new List<IDebugApplicationNode>(); IEnumDebugApplicationNodes filhos; IDebugApplicationNode filho; uint n;
        if (no.EnumChildren(out filhos) >= 0 && filhos != null) while (filhos.Next(1, out filho, out n) == 0 && n == 1) lista.Add(filho);
        return lista;
    }
    static string CaminhoUrl(string url) { Uri uri; return Uri.TryCreate(url, UriKind.Absolute, out uri) ? uri.AbsolutePath : url; }
    static string Arquivo(string nome) { return nome == null ? "" : nome.Substring(nome.LastIndexOfAny(new[] { '/', '\\' }) + 1); }
    static void Aplicar(IDebugApplicationNode no) {
        int[] linhas; bool ha; lock (Pendentes) ha = Pendentes.TryGetValue(porUrl ? Caminho(no) : Arquivo(Nome(no, 1)), out linhas);
        object registrado; if (porUrl && no.GetDocument(out registrado) >= 0 && registrado != null) Caminhos[registrado] = Caminho(no);
        object documento; IDebugDocumentText texto;
        if (ha && no.GetDocument(out documento) >= 0 && (texto = documento as IDebugDocumentText) != null)
            foreach (int linha in linhas) {
                uint posicao, n; IDebugDocumentContext contexto; IEnumDebugCodeContexts codigos; IDebugCodeContext codigo; int marcados = 0;
                int a = texto.GetPositionOfLine((uint)linha - 1, out posicao), b = texto.GetContextOfPosition(posicao, 1, out contexto), c = contexto == null ? -1 : contexto.EnumCodeContexts(out codigos);
                codigos = null; if (contexto != null) contexto.EnumCodeContexts(out codigos);
                if (codigos != null) while (codigos.Next(1, out codigo, out n) == 0 && n == 1) if (codigo.SetBreakPoint(2) >= 0) { marcados++; lock (Ativos) Ativos.Add(codigo); }
                Saida.Escrever("    breakpoint {0}:{1}: posição 0x{2:X8}, contexto 0x{3:X8}, código 0x{4:X8}, marcados {5}", Arquivo(Nome(no, 1)), linha, a, b, c, marcados);
            }
        foreach (var filho in Filhos(no)) Aplicar(filho);
    }
    static void MostrarArvore() { IDebugApplicationNode raiz; app.GetRootNode(out raiz); MostrarNo(raiz, 0); }
    static void MostrarNo(IDebugApplicationNode no, int nivel) {
        string nome = Nome(no, 1);
        if (porUrl || nivel < 3 || nome.IndexOf("inclui", StringComparison.OrdinalIgnoreCase) >= 0 || nome.IndexOf("comum", StringComparison.OrdinalIgnoreCase) >= 0)
            Saida.Escrever("    nó {0}título '{1}', nó '{2}', final '{3}', url '{4}'", new string(' ', nivel * 2), nome, Nome(no, 0), Nome(no, 2), Nome(no, 3));
        foreach (var filho in Filhos(no)) MostrarNo(filho, nivel + 1);
    }

    // ---- paradas
    static void Livre() { if (Dep.Parou.WaitOne(1200)) throw new Exception("parou de novo em " + Descrever()); }
    static void Continuar(int acao) { int hr = app.ResumeFromBreakPoint(Dep.Parada, acao, 0); if (hr < 0) throw new Exception(string.Format("ResumeFromBreakPoint 0x{0:X8}", hr)); }
    static string Parada(string rotulo = "parada") {
        if (!Dep.Parou.WaitOne(6000)) throw new Exception(rotulo + ": não parou");
        string onde = Descrever(); Saida.Escrever("  {0}: {1}", rotulo, onde); return onde.Split(' ')[0];
    }
    static void Esperar(string arquivo, int linha, string rotulo = "parada") { string onde = Parada(rotulo); if (!onde.Equals(arquivo + ":" + linha, StringComparison.OrdinalIgnoreCase)) throw new Exception(rotulo + ": esperava " + arquivo + ":" + linha + ", foi " + onde); }
    static string Descrever() {
        IEnumDebugStackFrames quadros; QuadroPilha q; uint n; var pilha = new List<string>(); string trecho = "";
        Dep.Parada.EnumStackFrames(out quadros);
        while (quadros.Next(1, out q, out n) == 0 && n == 1) {
            IDebugCodeContext codigo; IDebugDocumentContext contexto; object documento; string nome = "?"; uint posicao, tamanho, linha = 0, coluna = 0;
            if (q.quadro.GetCodeContext(out codigo) >= 0 && codigo.GetDocumentContext(out contexto) >= 0 && contexto != null && contexto.GetDocument(out documento) >= 0) {
                var texto = documento as IDebugDocumentText;
                if (texto != null) { texto.GetName(porUrl ? 3 : 1, out nome); string conhecido; if (porUrl) nome = Caminhos.TryGetValue(documento, out conhecido) ? conhecido : nome == null ? "?" : CaminhoUrl(nome); if (texto.GetPositionOfContext(contexto, out posicao, out tamanho) >= 0) { texto.GetLineOfPosition(posicao, out linha, out coluna); if (pilha.Count == 0) trecho = string.Format(" [coluna {0}, {1} caracteres] no disco: {2}", coluna + 1, tamanho, LinhaNoDisco(porUrl ? nome.TrimStart('/').Replace('/', '\\') : Arquivo(nome), (int)linha)); } }
            }
            string descricao; q.quadro.GetDescriptionString(1, out descricao); pilha.Add((porUrl ? nome : Arquivo(nome)) + ":" + (linha + 1) + " (" + descricao + ")");
        }
        return string.Join(" < ", pilha.ToArray()) + trecho;
    }
    static string LinhaNoDisco(string arquivo, int linha) { string[] linhas = File.Exists(Pasta + arquivo) ? File.ReadAllLines(Pasta + arquivo, Encoding.GetEncoding(1252)) : new string[0]; return linha < linhas.Length ? linhas[linha].Trim() : "?"; }
    static void Variaveis() {
        IEnumDebugStackFrames quadros; QuadroPilha q; uint n; Dep.Parada.EnumStackFrames(out quadros);
        if (quadros.Next(1, out q, out n) != 0) return;
        IDebugProperty propriedade; int hr = q.quadro.GetDebugProperty(out propriedade);
        if (hr < 0) { Saida.Escrever("    GetDebugProperty: 0x{0:X8}", hr); return; }
        foreach (var filtro in new[] { new[] { "todas", "51973C55-CB0C-11d0-B5C9-00A0244A0E7A" }, new[] { "locais", "51973C56-CB0C-11d0-B5C9-00A0244A0E7A" }, new[] { "argumentos", "51973C57-CB0C-11d0-B5C9-00A0244A0E7A" } }) {
            Guid iid = new Guid(filtro[1]); IEnumDebugPropertyInfo membros; hr = propriedade.EnumMembers(0x1F, 10, ref iid, out membros); var nomes = new List<string>(); var item = new InfoPropriedade[1];
            if (hr == 0 && membros != null) while (membros.Next(1, item, out n) == 0 && n == 1 && nomes.Count < 25) nomes.Add(item[0].nome + "=" + item[0].valor + " (" + item[0].tipo + ")");
            Saida.Escrever("    variáveis, {0}: 0x{1:X8} {2}", filtro[0], hr, string.Join(", ", nomes.ToArray()));
        }
    }
}
