#!/bin/bash
# Compila os cenários e publica as páginas no site de teste.
cd "$(dirname "$0")" && mkdir -p bin; C=/c/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe
$C -nologo -nowarn:0168,0649 -platform:x64 -main:Cenarios '-out:bin\Cenarios.exe' Cenarios.cs '..\01-conexao\Prototipo.cs' && bash ../01-conexao/compilar.sh && cp -r ../../testes/site/* /c/ProgramData/AspClassicDebugger/site/
