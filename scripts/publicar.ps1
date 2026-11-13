# Gera a pasta portátil do AfsBench (não exige .NET instalado na máquina de destino).
# Sem single-file: nada é extraído para pastas temporárias.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root 'publish\AfsBench'
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
dotnet publish (Join-Path $root 'src\AfsBench.App\AfsBench.App.csproj') -c Release -r win-x64 --self-contained true `
    -p:PublishReadyToRun=true -o $out
if ($LASTEXITCODE -ne 0) { throw "dotnet publish falhou ($LASTEXITCODE)" }
"Pacote gerado em $out"
