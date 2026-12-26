# Adaptador em processo separado, em C# com .NET Framework 4.8

O adaptador roda fora do Visual Studio, para que uma falha dele não derrube o editor. É escrito em C# com .NET Framework 4.8: o protótipo 1 provou que a linguagem dá conta das interfaces COM necessárias.

## Considered Options

- **C++:** mais próximo do COM, mas exige outra carga de ferramentas e é mais difícil de manter.
- **Dentro do VS:** elimina um processo, mas uma falha de COM derrubaria o editor.

## Consequences

O adaptador pode cair com uma página em parada. Por isso a recuperação existe ao iniciar a sessão e em um botão próprio; não há vigia permanente em segundo plano.
