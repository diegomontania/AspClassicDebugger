# Protótipo 2: resultado

Data: 26/12/2026. Pergunta: **o VS 2026 aceita um adaptador nosso e mostra a parada em um `.asp`?**

Resposta: **sim, nos quatro critérios.** VS Community 2026, versão 18.13.12514.329, sem administrador, com um adaptador falso que não usa IIS.

| # | Critério | Resultado |
|---|---|---|
| 1 | O VS inicia o adaptador | Sim, com `DebugAdapterHost.Launch` e um `launch.json` |
| 2 | O breakpoint chega com arquivo e linha | Sim, em `pagina.asp` e também em `comum.inc` |
| 3 | O VS destaca a linha e mostra pilha e variável | Sim; `contador=41` no grupo "Locais" |
| 4 | F5, F10, F11 e Shift+F11 chegam ao adaptador | Sim: `continue`, `next`, `stepIn` e `stepOut` |

## O que mais ficou provado

1. **Breakpoint pendente:** o adaptador respondeu "ainda não ativo" e o ativou depois, por evento. O VS aceitou.
2. **Include:** o F11 abriu `comum.inc` na linha certa, com a pilha `Somar < pagina.asp`.
3. **Grupos de variáveis:** "Locais" e "Globais" chegam ao VS como dois grupos.
4. **Watch:** `Session("usuario")` chegou inteira ao adaptador.
5. **Breakpoint marcado durante a sessão** chega na hora.

## Detalhes para a construção

- O VS manda o caminho com a letra do disco minúscula (`c:\`). A comparação de caminhos precisa ignorar maiúsculas.
- O VS consulta também o grupo "Globais" sem ser aberto quando a automação lê as variáveis. Falta ver se isso acontece no uso normal: com muitas globais, pode pesar.
- Ao encerrar, chega `disconnect` com `terminateDebuggee: true`. O adaptador deve soltar a página e desconectar, nunca encerrar o `w3wp.exe`.

## Diferenças em relação ao combinado

1. **Os dois grupos aparecem fechados.** A decisão era "Locais" aberto. A opção documentada `$localsScopeName` deve resolver, mas não foi testada.
2. **Em `.inc`, só a seta na margem marca a linha parada;** o texto não fica amarelo, como fica no `.asp`. O VS abre `.inc` como texto simples. Informar `endLine` e `endColumn` no quadro da pilha é a primeira tentativa.

## Não testado

- Botão próprio e `.vsix`: o teste usou o comando interno do VS.
- Clique e teclado reais: os comandos foram disparados pela automação do VS, com os mesmos nomes que as teclas usam.
- O adaptador ligado ao ASP de verdade.

## Como repetir

```powershell
powershell.exe -STA -NoProfile -ExecutionPolicy Bypass -File "prototipos\02-dap\testar-vs.ps1"
```

O adaptador é compilado com `csc.exe -r:System.Web.Extensions.dll -out:bin/AdaptadorFalso.exe AdaptadorFalso.cs`. O teste abre um VS próprio, fecha só esse e deixa log e imagens em `bin`.
