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
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
Move-Item $novo $out

# Instalador oficial do PawnIO (driver da temperatura da CPU), para o programa oferecer instalar em outro PC.
# Versão e hash fixos: o mesmo publicado no manifesto do winget (namazso.PawnIO 2.2.0).
$pawnUrl = 'https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe'
$pawnHash = '1F519A22E47187F70A1379A48CA604981C4FCF694F4E65B734AAA74A9FBA3032'
$drivers = Join-Path $out 'drivers'
New-Item -ItemType Directory -Force $drivers | Out-Null
$pawnFile = Join-Path $drivers 'PawnIO_setup.exe'
try {
    Invoke-WebRequest $pawnUrl -OutFile $pawnFile
    if ((Get-FileHash $pawnFile).Hash -ne $pawnHash) { Remove-Item $pawnFile; throw 'hash não confere' }
    @'
PawnIO_setup.exe é o instalador oficial do driver PawnIO (https://pawnio.eu), de namazso.
O AfsBench só executa este arquivo se a assinatura digital for a oficial (namazso.eu).
O driver é GPL-2.0; o instalador não tem licença publicada. Uso pessoal. Se for distribuir
o AfsBench para outras pessoas, remova este arquivo ou peça autorização ao autor.
'@ | Set-Content (Join-Path $drivers 'LEIA-ME.txt') -Encoding UTF8
    "Instalador do PawnIO incluído em $drivers"
} catch {
    Write-Warning "Não foi possível incluir o instalador do PawnIO ($_). O programa vai oferecer instalar pela internet."
}
"Pacote gerado em $out"
