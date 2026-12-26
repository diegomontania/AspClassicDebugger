# Roda os testes de integração contra o site de teste. Exige administrador. Compile antes: dotnet build testes\AspDepurador.Integracao.Testes
param([string]$Filtro = '')
$raiz = Split-Path $PSScriptRoot
$projeto = Join-Path $raiz 'testes\AspDepurador.Integracao.Testes'
& "$env:windir\System32\inetsrv\appcmd.exe" start apppool /apppool.name:ASPDEBUG_TESTE | Out-Null
$argumentos = @('test', $projeto, '--no-build', '--logger', 'console;verbosity=minimal')
if ($Filtro) { $argumentos += @('--filter', $Filtro) }
& dotnet @argumentos 2>&1 | Out-File (Join-Path $projeto 'bin\resultado.txt') -Encoding utf8
