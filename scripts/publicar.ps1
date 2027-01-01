# Gera a pasta portátil do AfsBench (não exige .NET instalado na máquina de destino).
# Sem single-file: nada é extraído para pastas temporárias.
# -Pasta gera em outra pasta dentro de publish (ex.: com o AfsBench aberto, que trava a pasta de sempre).
param([string]$Pasta = 'AfsBench')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root "publish\$Pasta"
# Compila numa pasta nova e só depois troca pela antiga: se a compilação falhar, a versão anterior continua lá.
$novo = "$out.novo"
if (Test-Path $novo) { Remove-Item $novo -Recurse -Force }
dotnet publish (Join-Path $root 'src\AfsBench.App\AfsBench.App.csproj') -c Release -r win-x64 --self-contained true `
    -p:PublishReadyToRun=true `
    -p:DebugType=none -p:DebugSymbols=false -o $novo
if ($LASTEXITCODE -ne 0) {
    if (Test-Path $novo) { Remove-Item $novo -Recurse -Force }
    throw "dotnet publish falhou ($LASTEXITCODE); a versão anterior em $out ficou como estava"
}
# Renomeia a antiga antes de apagar: com o AfsBench aberto, o renomear falha inteiro e ela não fica pela metade.
$antigo = "$out.antigo"
if (Test-Path $out) {
    if (Test-Path $antigo) { Remove-Item $antigo -Recurse -Force }
    Rename-Item $out (Split-Path $antigo -Leaf)
}
Move-Item $novo $out
if (Test-Path $antigo) {
    try { Remove-Item $antigo -Recurse -Force }
    catch { Write-Warning "Não deu para apagar a versão anterior em $antigo; pode apagar depois." }
}

# O instalador do PawnIO (GPL, sem licença de redistribuição) NÃO vai no pacote: o AfsBench oferece instalar
# pelo winget ou pelo site oficial (PawnIoInstaller). Veja TERCEIROS.md.

# Documentos de distribuição: licença do AfsBench, leia-me, créditos e textos das licenças de terceiros.
Copy-Item (Join-Path $root 'distribuicao\LICENCA.txt') $out -Force
Copy-Item (Join-Path $root 'distribuicao\LEIA-ME.txt') $out -Force
Copy-Item (Join-Path $root 'TERCEIROS.md') $out -Force
$lic = Join-Path $out 'licencas'
New-Item -ItemType Directory -Force $lic | Out-Null
Copy-Item (Join-Path $root 'licencas\*') $lic -Force
# Garante que nada do PawnIO ficou no pacote.
$drv = Join-Path $out 'drivers'
if (Test-Path $drv) { Remove-Item $drv -Recurse -Force }
"Pacote gerado em $out"
