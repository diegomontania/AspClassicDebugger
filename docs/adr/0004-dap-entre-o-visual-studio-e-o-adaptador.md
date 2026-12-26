# DAP entre o Visual Studio e o adaptador

O Visual Studio fala com o adaptador pelo Debug Adapter Protocol, por meio do Debug Adapter Host que já vem no VS 2026. O protótipo 2 mostrou que ele cobre todas as funções da primeira versão, inclusive em arquivos `.asp` e `.inc`. Evidências em [RESULTADO.md](../../prototipos/02-dap/RESULTADO.md).

## Considered Options

- **Motor nativo do Visual Studio (AD7):** mais controle sobre a interface, porém mais trabalho e preso ao VS. O DAP deixa a porta aberta para o VS Code.

## Consequences

Dependemos do Debug Adapter Host, cuja documentação pública é de 2017 a 2019. O que não estiver nela precisa ser confirmado por teste.
