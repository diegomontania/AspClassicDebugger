# ASP Classic Debugger

Debug classic ASP (VBScript) pages running on your local IIS, inside Visual Studio 2026.

*Versão em português logo abaixo.*

![Debugging a classic ASP page: breakpoint, variables and stepping into an include file](marketplace/images/debugging.gif)

## Features

- Breakpoints in `.asp` pages and `#include` files, active from the first request
- Step Into, Step Over, Step Out and Continue
- Call stack, local and global variables
- Watch window with VBScript expressions
- **F5** starts debugging when an `.asp`, `.inc` or `.asa` file is open
- Toolbar button to choose the IIS site, turn ASP debugging on or off and release a page that got stuck
- Menus and messages in English, Spanish, French, Simplified Chinese and Brazilian Portuguese, following your Windows display language

![ASP Classic toolbar button and its options](marketplace/images/options.png)

## Requirements

- Visual Studio 2026 (18.x), 64-bit, **running as administrator**
- IIS with classic ASP on the same computer
- 64-bit application pool with a single worker process
- VBScript pages

## How to use

1. Open Visual Studio as administrator and open the folder of your site.
2. Open an `.asp` page and set a breakpoint.
3. Press **F5** and choose the IIS site. The choice is saved for that folder.
4. Wait for the "Connected to the site" message in the Output window.
5. Open the page in your browser.

If the site has no worker process yet, open any page once and wait for the connection.

## Before you use it

- **Use it on development computers only.** While a page is stopped at a breakpoint, every other request to that site waits.
- Turning ASP debugging on or off restarts the site's application, and sessions are lost.
- With ASP debugging on and no debugger connected, a script error can open the Just-In-Time Debugger window and leave the page waiting. Turn debugging off when you are done.
- Expressions typed in the Watch window really run in your page.

This is a preview version. JScript, 32-bit application pools and remote servers are not supported.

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

## License

[MIT](LICENSE.txt)

---

## Português

Depure páginas de ASP clássico (VBScript) do IIS local dentro do Visual Studio 2026.

**Recursos:** breakpoints em páginas e includes, F10, F11, Shift+F11, pilha, variáveis, Watch, F5 em arquivos ASP e botão na barra com as opções do plugin. Menus e mensagens seguem o idioma do Windows (português, inglês, espanhol, francês e chinês simplificado).

**Requisitos:** Visual Studio 2026 aberto como administrador, IIS com ASP clássico na mesma máquina e pool de 64 bits com um só processo.

**Como usar:** abra a pasta do site, marque um breakpoint, aperte F5, escolha o site, espere "Conectado ao site" na janela Output e abra a página no navegador.

**Cuidados**

- Use só em máquina de desenvolvimento: com uma página parada, as outras visitas ao site esperam.
- Ligar ou desligar a depuração reinicia a aplicação do site e derruba as sessões.
- Com a depuração ligada e nenhum depurador conectado, um erro de script pode abrir a janela do Just-In-Time Debugger. Desligue a depuração ao terminar.
- Expressões digitadas na Watch são executadas de verdade na página.
