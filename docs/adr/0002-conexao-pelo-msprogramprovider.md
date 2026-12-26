# Conexão ao ASP pelo MsProgramProvider

O adaptador encontra a aplicação depurável pelo `MsProgramProvider`, componente que o `pdm.dll` do Visual Studio já registra, e a partir dele usa só as interfaces do `activdbg.idl`. Foi a única rota testada que chegou ao ASP, e não exige registrar componente nosso na máquina. Evidências em [RESULTADO.md](../../prototipos/01-conexao/RESULTADO.md).

## Considered Options

- **Ocupar o lugar do Machine Debug Manager:** o `pdm.dll` atual não o chama.
- **`IDebugSessionProvider`:** a chamada abre o `vsjitdebugger.exe` em vez do nosso provedor.
- **Módulo nativo dentro do IIS:** não testado; mais arriscado e desnecessário.

## Consequences

- O adaptador precisa de administrador, porque o processo do IIS roda com outro usuário. Na primeira versão, o próprio VS é aberto como administrador.
- Se um VS futuro deixar de instalar o `pdm.dll`, o plugin para de funcionar.
- Se o adaptador deixar de existir durante uma parada, a página fica presa e o site para de responder. A recuperação é obrigatória ao iniciar uma sessão.
