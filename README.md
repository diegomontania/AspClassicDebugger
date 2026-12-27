# ASP Classic Debugger — Classic ASP debugging for Visual Studio 2026

Visual Studio 2026 cannot debug classic ASP. The Script debugger that shipped with Visual Studio 2022 is gone, so a breakpoint in an `.asp` page never stops, and the way out is `Response.Write` or keeping the old version installed. ASP Classic Debugger brings breakpoints, stepping and variables back to classic ASP, without changing a line of your code.

**[Install from the Visual Studio Marketplace](https://marketplace.visualstudio.com/items?itemName=diegomontania.ASPClassicDebugger)**

*[Versão em português](#português)*

**In action**: a breakpoint in the page, F5, the variables, a step into the include file and the result:

![Debugging a classic ASP page: breakpoint, variables and stepping into an include file](marketplace/images/debugging.gif)

**One button**: start debugging, choose the IIS site or turn ASP debugging off from the toolbar:

![ASP Classic toolbar button and its options](marketplace/images/options.png)

## The problem

Classic ASP still runs in production, but debugging it now takes a second Visual Studio. This is what changes in Visual Studio 2026:

| Task | Without the extension | With the extension |
|---|---|---|
| See a variable in the middle of a page | `Response.Write` and refresh | Locals and Watch windows |
| Follow a call into an `#include` | Read the files side by side | F11 |
| Find out who called a function | Search the code | Call Stack window |
| Find out why a script error happened | Read the error page | Stops on the line, with the error message and the variables |

## How to use

1. Open Visual Studio 2026 **as administrator** and open the folder of your site.
2. Open an `.asp` page and set a breakpoint.
3. Press **F5** and choose the IIS site. The choice is saved for that folder. If ASP debugging is off on the site, the extension offers to turn it on.
4. Wait for "Connected to the site" in the Output window.
5. Open the page in your browser.

If the Output window says that the site is not running yet, open any of its pages once to start it.

## What it does

| Feature | How | Where |
|---|---|---|
| Breakpoints | In `.asp` pages and `#include` files, active from the first request | `AspDepurador.Nucleo/QuadroDeBreakpoints.cs` |
| Stepping | Step Into (F11), Step Over (F10), Step Out (Shift+F11) and Continue (F5), crossing include files | `AspDepurador.Nucleo/SessaoDap.cs` |
| Call stack and variables | Locals of the current function and page globals | `AspDepurador.Nucleo/InspecaoDaParada.cs` |
| Watch | VBScript expressions evaluated in the stopped page, with a time limit | `AspDepurador.Windows/ParadaAsp.cs` |
| Script errors | Stops on the line that failed and shows the error message; when you continue, the page reports the error as usual. Errors handled by `On Error Resume Next` do not stop | `AspDepurador.Nucleo/SessaoDap.cs` |
| F5 | Starts ASP debugging only when an `.asp`, `.inc` or `.asa` file is open; other projects keep their own F5 | `AspDepurador.Plugin/AtalhoF5.cs` |
| IIS sites | Lists the local sites, remembers one per folder and turns ASP debugging on or off | `AspDepurador.Windows/IisLocal.cs` |
| Stuck page release | Frees a page left waiting by a debugger that no longer exists | `AspDepurador.Windows/SessaoOrfa.cs` |
| Five languages | English, Spanish, French, Simplified Chinese and Brazilian Portuguese, following the Windows display language | `AspDepurador.Nucleo/Textos.cs` |

## Requirements

- Visual Studio 2026 (18.x), 64-bit, running as administrator. Windows does not let a standard user access the IIS process.
- IIS with classic ASP on the same computer.
- A 64-bit application pool with a single worker process.
- Pages written in VBScript.

## Before you use it

- **Use it on development computers only.** While a page is stopped at a breakpoint, every other request to that site waits.
- **Turning ASP debugging on or off restarts the site's application**, and its open sessions are lost.
- **Turn ASP debugging off when you are done.** With it on and no debugger connected, a script error can open the Just-In-Time Debugger window and leave the page waiting.
- **Watch expressions really run in your page.** An expression that changes data changes it for real.

## Design goals

- **Never leave a page stuck.** A stopped page holds the whole site. Ending the session releases the page first and does everything else later.
- **Do not hide errors.** A script error behaves in the page exactly as it would without a debugger.
- **Keep the editor safe.** The debugger runs in its own process, so a failure in it does not take Visual Studio down.
- **Use public interfaces only.** It is built on the script debugging interfaces of the Windows SDK and the Debug Adapter Protocol. Nothing was copied from the Visual Studio 2022 debugger, and you do not need that version installed.
- **Logic that does not need IIS lives apart.** The session, breakpoints and path resolution are tested with `dotnet test`, without opening Visual Studio. A second set of tests runs against a real IIS site.

## What is deliberately out, and why

- **JScript and 32-bit application pools.** Not supported in this version.
- **Remote servers.** A breakpoint stops the site for everyone, so the extension only works with IIS on your own computer.
- **ASP.NET pages.** Visual Studio already debugs `.aspx`.
- **Coloring and IntelliSense.** That is the job of [ASP Classic Syntax Highlight](https://marketplace.visualstudio.com/items?itemName=diegomontania.ASPClassicSyntaxHighlight). The two extensions are independent.

## Building from source

The code, comments and scripts are in Portuguese. You need Visual Studio 2026 with the extension development workload.

```powershell
msbuild src\AspDepurador.Plugin\AspDepurador.Plugin.csproj -restore -t:Rebuild -p:Configuration=Release
dotnet test testes\AspDepurador.Nucleo.Testes
```

The IIS tests need administrator rights and a test site created by `scripts\criar-ambiente-teste.ps1`. After building `testes\AspDepurador.Integracao.Testes`, run `scripts\testar-integracao.ps1`.

| Folder | Contents |
|---|---|
| `src/AspDepurador.Nucleo` | Debug Adapter Protocol session, breakpoints and paths |
| `src/AspDepurador.Windows` | COM connection to classic ASP and IIS configuration |
| `src/AspDepurador.Adaptador` | Process started by Visual Studio |
| `src/AspDepurador.Plugin` | Visual Studio menus, windows and engine registration |

Design decisions are in `docs/adr`.

## Feedback

This is a preview version. Found a page that does not stop where it should? [Open an issue](https://github.com/diegomontania/AspClassicDebugger/issues) with a minimal sample, and leave out passwords and company data. The source code is on [GitHub](https://github.com/diegomontania/AspClassicDebugger), under the MIT license.

## License

[MIT](LICENSE.txt)

---

## Português

Depure páginas de ASP clássico (VBScript) do IIS local dentro do Visual Studio 2026.

**[Instalar pelo Visual Studio Marketplace](https://marketplace.visualstudio.com/items?itemName=diegomontania.ASPClassicDebugger)**

**Recursos:** breakpoints em páginas e includes, parada na linha do erro de script, F10, F11, Shift+F11, pilha, variáveis, Watch, F5 em arquivos ASP e botão na barra com as opções do plugin. Menus e mensagens seguem o idioma do Windows (português, inglês, espanhol, francês e chinês simplificado).

**Requisitos:** Visual Studio 2026 aberto como administrador, IIS com ASP clássico na mesma máquina e pool de 64 bits com um só processo.

**Como usar:** abra a pasta do site, marque um breakpoint, aperte F5, escolha o site, espere "Conectado ao site" na janela Output e abra a página no navegador.

**Cuidados**

- Use só em máquina de desenvolvimento: com uma página parada, as outras visitas ao site esperam.
- Ligar ou desligar a depuração reinicia a aplicação do site e derruba as sessões.
- Com a depuração ligada e nenhum depurador conectado, um erro de script pode abrir a janela do Just-In-Time Debugger. Desligue a depuração ao terminar.
- Expressões digitadas na Watch são executadas de verdade na página.
