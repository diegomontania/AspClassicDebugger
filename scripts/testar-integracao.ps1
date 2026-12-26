# Roda os testes de integração contra o site de teste. Exige administrador. Compile antes: dotnet build testes\AspDepurador.Integracao.Testes
param([string]$Filtro = '')
$raiz = Split-Path $PSScriptRoot
$projeto = Join-Path $raiz 'testes\AspDepurador.Integracao.Testes'
$appcmd = "$env:windir\System32\inetsrv\appcmd.exe"
$estavaParado = [bool](& $appcmd list site ASPDEBUG_TESTE /state:Stopped)
& $appcmd start apppool /apppool.name:ASPDEBUG_TESTE | Out-Null
& $appcmd start site ASPDEBUG_TESTE | Out-Null
# O primeiro teste falharia se o processo do site ainda estivesse subindo.
& curl.exe -s -m 95 http://127.0.0.1:8099/simples.asp | Out-Null
$argumentos = @('test', $projeto, '--no-build', '--logger', 'console;verbosity=minimal')
if ($Filtro) { $argumentos += @('--filter', $Filtro) }
& dotnet @argumentos 2>&1 | Out-File (Join-Path $projeto 'bin\resultado.txt') -Encoding utf8
if ($estavaParado) { & $appcmd stop site ASPDEBUG_TESTE | Out-Null }
