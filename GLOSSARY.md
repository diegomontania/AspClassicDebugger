# AspClassicDebugger

Extensão do Visual Studio 2026 que depura páginas de ASP clássico rodando no IIS da própria máquina.

## Language

**Plugin**:
A extensão instalada no Visual Studio. É o ponto de partida da depuração e não contém lógica de depuração.
_Avoid_: Addon, ferramenta

**Adaptador**:
O programa que faz a ponte entre o Visual Studio e o ASP durante uma sessão.
_Avoid_: Intermediário, motor, engine

**Aplicação depurável**:
Uma aplicação ASP que aceita ser depurada e que o adaptador consegue encontrar no IIS local.
_Avoid_: Site, programa, processo

**Sessão**:
O período entre o adaptador se conectar a uma aplicação depurável e se desconectar dela.
_Avoid_: Attach, conexão

**Parada**:
A situação em que uma página está suspensa em uma linha, aguardando ordem para seguir.
_Avoid_: Pausa, travamento

**Página presa**:
Uma página em parada cuja sessão acabou sem liberá-la, porque o adaptador deixou de existir.
_Avoid_: Site travado, parada

**Recuperação**:
A liberação de uma página presa, para que ela siga até o fim.
_Avoid_: Reconexão, reset

**Site escolhido**:
O site do IIS local que o plugin depura para a pasta aberta no Visual Studio.
_Avoid_: Site padrão, alvo

**Breakpoint pendente**:
Um breakpoint marcado em uma página que o ASP ainda não carregou, e que por isso ainda não está ativo.
_Avoid_: Breakpoint inválido, breakpoint inativo
