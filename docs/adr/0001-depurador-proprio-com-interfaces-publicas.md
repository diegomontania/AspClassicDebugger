# Depurador próprio com as interfaces públicas do Windows SDK

O VS 2026 não traz o depurador de Script que existia no VS 2022. Decidimos escrever um depurador próprio com as interfaces públicas do `activdbg.idl`, sem copiar nem descompilar o motor do VS 2022, e o plugin não pode exigir o VS 2022 instalado. Copiar o motor esbarraria na licença e o prenderia a uma versão do VS para a qual não foi feito.

## Considered Options

- **Reaproveitar ou descompilar o motor do VS 2022:** descartado pela licença e pela incompatibilidade.
- **Atalho no VS 2026 que depura no VS 2022:** continua como plano B, se o Visual Studio não aceitar o nosso adaptador.
