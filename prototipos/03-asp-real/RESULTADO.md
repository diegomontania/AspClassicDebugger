# Protótipo 3: resultado

Data: 26/12/2026. Pergunta: **o ASP real atende aos três requisitos ainda não provados?**

Resposta: **sim.** A parte 1 teve cinco cenários no site `ASPDEBUG_TESTE`, todos aprovados na primeira execução. A parte 2, mais abaixo, cobriu os casos difíceis.

| # | Cenário | Resultado |
|---|---|---|
| 1 | Parar já na primeira visita a uma página nunca aberta | Sim, por aviso de documento novo |
| 2 | O mesmo, por `CauseBreak` | Sim; fica como alternativa |
| 3 | Include e passo a passo | F11 entrou em `comum.inc:5`, F10 foi para a 6, Shift+F11 voltou para `incluir.asp:8` |
| 3 | Breakpoint marcado no include | Parou em `comum.inc:5` |
| 4 | O mesmo breakpoint, em outra página que usa o include | Parou, também na primeira visita |
| 5 | Página editada durante a sessão | O breakpoint foi reaplicado e parou na linha nova |

Em todas as paradas, a linha informada foi comparada com a do arquivo em disco e bateu, inclusive em arquivo com acentos em Windows-1252.

## Como funciona

1. **Primeira visita:** cada nó da árvore de documentos aceita inscrição em `IDebugApplicationNodeEvents` (`IConnectionPoint`). Quando o ASP carrega uma página, chama `onAddChild` e espera a resposta. O breakpoint é marcado dentro dessa chamada, antes de o script rodar.
2. **Include:** é um documento próprio, filho do nó da página, com as linhas do arquivo original. O receio de receber linhas do arquivo expandido não se confirmou. O mesmo include aparece uma vez para cada página, e o breakpoint precisa ser marcado em todas.
3. **Edição:** o ASP publica um documento novo para a página alterada. O tratamento é o mesmo da primeira visita. O VS precisa mandar a linha já deslocada; o teste simulou isso.
4. **Passo a passo:** `ResumeFromBreakPoint` com `STEP_INTO` (2), `STEP_OVER` (3) e `STEP_OUT` (4).
5. **Variáveis:** `IDebugStackFrame.GetDebugProperty` e `EnumMembers`, com nome, valor e tipo.

## Para a construção

- **Locais e Globais:** o quadro da função traz só as variáveis dela; o quadro da página traz as globais. "Globais" deve sair do último quadro da pilha.
- **Objetos do ASP** (`Response`, `Request`, `Server`, `Session`, `Application`, `ObjectContext`, `ScriptingNamespace`) vêm misturados às globais. O adaptador precisa filtrá-los, conforme a decisão da Q17.
- **O filtro por tipo não serve:** pedir "todas", "locais" ou "argumentos" devolve a mesma lista.
- **Caminho:** ver a parte 2.

## Parte 2: includes difíceis, HTML e expressões

Na primeira execução, um dos cinco cenários falhou (include por `../`). Depois da correção e com dois casos novos, os sete passaram.

| # | Cenário | Resultado |
|---|---|---|
| 6 | `../`, `virtual=`, nomes repetidos e include dentro de include | Passou; parou só no arquivo certo |
| 6b | Dois includes por `../` com o mesmo nome | Passou, com o conteúdo como desempate |
| 6c | `file="lib/comum.inc"`, a forma mais comum | Passou |
| 7 | HTML misturado com script | F10 anda por todas as linhas certas, inclusive as de HTML |
| 8 | Breakpoint em linha só de HTML | Para |
| 9 | Expressões digitadas | `Session("usuario")`, `i + 1` e `Somar(contador)` deram o valor certo |
| 10 | Página chamada por `Server.Execute` | Para, com as duas páginas na pilha |

### Como descobrir o caminho do arquivo

1. `GetName(3)` devolve a URL do documento. Resolve quase tudo.
2. **Em include com `../`, essa chamada falha com `0x80004005`.** O ASP informa só o nome. O caminho sai da diretiva `#include` do arquivo que o inclui.
3. Se o mesmo arquivo tiver dois includes com o mesmo nome, comparar o conteúdo do documento com o dos candidatos no disco. Se ainda sobrar dúvida, o breakpoint deve ficar pendente com aviso, nunca no arquivo errado.
4. `GetText` entre processos exige passar também a memória dos atributos. Com atributos nulos falha com `0x800706F7`.

Em sistemas reais, a maioria dos includes não usa `../` nem `virtual=`.

### Outros cuidados

- **Expressão com erro volta como texto** (`Syntax error`, `Variable is undefined`), com todos os códigos de retorno em sucesso. O adaptador não consegue distinguir por código.
- **Objetos aparecem como `{...}`.** Para `Request.ServerVariables("X")`, é preciso abrir o objeto ou digitar algo que devolva texto.
- **Função digitada executa de verdade**, como previsto na Q18.

## Não testado

- Diretório virtual e aplicação dentro do site, `global.asa` e `Server.Transfer`.
- Include cujo arquivo foi alterado durante a sessão.
- Página de um sistema real, com muitos includes e globais.
- Máquina sem o VS 2022.
- A parte 1 não foi repetida depois das mudanças feitas no código para a parte 2.

## Como repetir

1. `prototipos/03-asp-real/compilar.sh`
2. Como administrador: `scripts/testar-cenarios.ps1` (parte 1) ou `scripts/testar-cenarios.ps1 parte2`. A saída fica em `bin/cenarios.txt`.
