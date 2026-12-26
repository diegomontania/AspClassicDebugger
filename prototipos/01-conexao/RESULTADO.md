# Protótipo 1: resultado

Data: 26/12/2026. Pergunta: **um programa nosso, sem DLL do depurador do VS 2022, consegue parar um `.asp` em uma linha e ler uma variável?**

Resposta: **sim.** Testado em `simples.asp`, no site `ASPDEBUG_TESTE` (`127.0.0.1:8099`, pool próprio de 64 bits).

| Etapa | Resultado |
|---|---|
| Achar a aplicação ASP no `w3wp.exe` | Sim, com o nome `Microsoft Active Server Pages` |
| `ConnectDebugger` | `0x00000000` |
| Breakpoint na linha 5 | Marcado; `onHandleBreakPoint` chegou com motivo 1 (breakpoint) |
| Pilha | `simples.asp`, linha 5, `VBScript global code` |
| Variável | `contador = 41`, o valor certo antes da soma |
| Continuar | A página terminou com `contador=42` |
| Depurador morto com a página parada | **O site trava e não volta sozinho** (ver abaixo) |
| Reconectar depois disso | Sim, com a sequência de recuperação |
| Sem nenhum registro COM nosso para o depurador | Sim, repetido com o pool reciclado |

## A rota que funcionou (E)

1. Criar `MsProgramProvider` (`{170EC3FC-4E80-40AB-A85A-55900C7C70DE}`), já registrado pelo `pdm.dll` do VS.
2. Chamar `IDebugProgramProvider2.GetProviderProcessData` com o PID do `w3wp.exe` e opções `0x12` (`PFLAG_GET_PROGRAM_NODES | PFLAG_DEBUGGEE`).
3. Em cada nó, `IDebugProviderProgramNode2.UnmarshalDebuggeeInterface` pedindo `IRemoteDebugApplication`.
4. Escolher a aplicação `Microsoft Active Server Pages`. A outra, com o caminho do `w3wp.exe`, é a padrão do processo.
5. `ConnectDebugger` com o nosso `IApplicationDebugger`. Daí em diante, só interfaces do `activdbg.idl`.

Sem `PFLAG_DEBUGGEE` o passo 3 devolve `E_FAIL`, sem explicação. Foi achado testando combinações, não na documentação.

## O que foi descartado

| Rota | O que aconteceu |
|---|---|
| A: ocupar o CLSID do Machine Debug Manager | O componente podia ser criado de dentro do ASP, mas nenhum dos dois `pdm.dll` o chamou ao publicar uma aplicação |
| B: `IDebugSessionProvider` | `StartDebugSession` abriu o `vsjitdebugger.exe` em vez do nosso provedor |
| D: `CreateObject` na página e `IObjectWithSite` | O contexto que o VBScript entrega não leva à aplicação em depuração |

A rota C (módulo nativo no IIS) não foi testada nem é mais necessária.

## Consequências para o projeto

1. **Administrador.** Sem elevação, listar o `w3wp.exe` do pool falha com `0x80040035`. O VS precisa rodar como administrador, ou o adaptador precisa pedir elevação.
2. **Recuperação obrigatória.** Se o adaptador morrer com a página parada, o site fica preso. Ao conectar, o adaptador deve procurar uma thread com pilha e, se achar: `DisconnectDebugger`, `ResumeFromBreakPoint`, `ConnectDebugger`, `ResumeFromBreakPoint`. A sequência funcionou nas duas vezes em que havia página presa. Não foi isolado qual dos dois `ResumeFromBreakPoint` resolve.
3. **Documento só depois da primeira visita.** `simples.asp` já tinha sido aberta quando o breakpoint foi marcado. Breakpoint em página ainda não carregada não foi testado.
4. **Dependência do `pdm.dll`.** Vem com o Visual Studio; o VS 2026 ainda o instala. Se uma versão futura parar, o plugin para também.
5. **Achar o PID.** No teste ele vem de `anexar.asp`. O produto precisa de outro meio, por exemplo a lista de processos do IIS.

## Não testado

- Pool de 32 bits, `#include`, funções, laços, passo a passo, `global.asa`, erro de execução.
- Várias páginas ao mesmo tempo.
- Convivência com o VS 2022 depurando o mesmo processo.
- `scripts/remover-ambiente-teste.ps1`.

## Como repetir

1. `prototipos/01-conexao/compilar.sh` (a pasta `bin` não vai para o git).
2. Como administrador: `scripts/criar-ambiente-teste.ps1`, e rodar o `compilar.sh` de novo para copiar a `Sonda.dll`.
3. Como administrador: `scripts/testar-conexao.ps1`. A saída fica em `bin/conexao.txt`.
