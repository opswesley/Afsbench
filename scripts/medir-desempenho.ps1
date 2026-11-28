# Mede as metas da fase 1: abrir em < 1 s, < 1% de CPU e ~150 MB de RAM monitorando.
# Uso: .\scripts\medir-desempenho.ps1 [-Segundos 60] [-SemAdmin]
param([int]$Segundos = 60, [switch]$SemAdmin)
$ErrorActionPreference = 'Stop'
$exe = Join-Path (Split-Path $PSScriptRoot -Parent) 'publish\AfsBench\AfsBench.exe'
if ($SemAdmin) { $env:__COMPAT_LAYER = 'RunAsInvoker' }
# O AfsBench abre como administrador: sem o PowerShell também ser administrador, não dá para ler a CPU e a RAM dele
# (antes o script falhava no meio com "acesso negado"). Com -SemAdmin o AfsBench abre como usuário comum.
$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
    [Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $admin -and -not $SemAdmin) {
    throw 'Abra o PowerShell como administrador para medir, ou use -SemAdmin (mede sem sensores de CPU e placa-mãe).'
}

$sw = [Diagnostics.Stopwatch]::StartNew()
$p = Start-Process $exe -PassThru
while ($p.MainWindowHandle -eq 0 -and $sw.ElapsedMilliseconds -lt 15000) { Start-Sleep -Milliseconds 10; $p.Refresh() }
$abertura = $sw.ElapsedMilliseconds

Start-Sleep -Seconds 5   # deixa sensores e verificação de hardware assentarem
$p.Refresh()
$cpu0 = $p.TotalProcessorTime; $t0 = Get-Date
$ramMax = 0
for ($i = 0; $i -lt $Segundos; $i++) {
    Start-Sleep -Seconds 1; $p.Refresh()
    $ramMax = [Math]::Max($ramMax, $p.WorkingSet64)
}
$cpuPct = ($p.TotalProcessorTime - $cpu0).TotalMilliseconds / ((Get-Date) - $t0).TotalMilliseconds / [Environment]::ProcessorCount * 100
Stop-Process -Id $p.Id -Force

[pscustomobject]@{
    'Abertura (ms)'      = $abertura
    'CPU média (%)'      = [Math]::Round($cpuPct, 2)
    'RAM máxima (MB)'    = [Math]::Round($ramMax / 1MB)
    'Núcleos lógicos'    = [Environment]::ProcessorCount
    'Segundos medidos'   = $Segundos
}
