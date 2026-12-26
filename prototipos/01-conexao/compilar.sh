#!/bin/bash
# Compila tudo e atualiza a sonda do site de teste, se ele existir.
cd "$(dirname "$0")" && mkdir -p bin; C=/c/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe
$C -nologo -platform:x64 -out:bin/Prototipo.exe Prototipo.cs && $C -nologo -platform:x64 -out:bin/Publicador.exe Publicador.cs && $C -nologo -platform:x64 -out:bin/Variantes.exe Variantes.cs \
 && $C -nologo -target:library -out:bin/Agente.dll Agente.cs && $C -nologo -target:library -out:bin/Sonda.dll Sonda.cs || exit 1
D=/c/ProgramData/AspClassicDebugger/agente; [ -d $D ] && cp bin/Sonda.dll $D/; echo compilou
