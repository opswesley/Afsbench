# Desempenho — Fase 1

Medido em 13/11/2026 com `scripts/medir-desempenho.ps1 -SemAdmin` sobre o pacote de `scripts/publicar.ps1`
(autocontido, ReadyToRun). Máquina: Xeon E5-2667 v4 (8 núcleos / 16 threads), X99-H9S, 24 GB DDR4, RTX 5060, Windows 11.
Sem o driver PawnIO e sem administrador (menos sensores de CPU; o custo de leitura é dominado pela GPU).

| Meta | Resultado | Situação |
|---|---|---|
| Abrir em < 1 s | ~1,2 s (1159–1305 ms em 6 aberturas) | **Não atingida** |
| < 1% de CPU monitorando | 0,22% (60 s); entre 0,22% e 0,79% em execuções anteriores | Atingida |
| ~150 MB de RAM | 158–173 MB | Perto; um pouco acima |

## Para onde vai o tempo de abertura

Registrado no log a cada abertura (`Abertura: Main … Avalonia … serviços …` e `Janela aberta em …`):

- ~90 ms: o Windows cria o processo e o .NET carrega até o `Main`.
- ~560 ms: inicialização do Avalonia (plataforma Win32, Skia, motor de renderização).
- ~130 ms: serviços do AfsBench (configurações, log, view models). Inventário e sensores já carregam em segundo plano.
- ~420 ms: montar e desenhar a primeira janela.

Tentado: trocar a detecção automática de plataforma por Win32 + Skia direto e usar a fonte do Windows (Segoe UI)
em vez da Inter embutida. A RAM caiu ~10 MB; a abertura não mudou.

## Caminhos para chegar a < 1 s (não feitos — decisão do Lucas)

- Compilação nativa (NativeAOT): costuma derrubar a inicialização do .NET/Avalonia pela metade, mas a
  LibreHardwareMonitor e o WMI usam reflexão; exige validar ou isolar essas partes. Trabalho grande.
- Aceitar ~1,2 s (a janela já abre com a última análise salva, sem esperar sensores nem WMI).

## Tamanho do pacote

~283 MB (runtime .NET autocontido + ReadyToRun + dependências da LibreHardwareMonitor). Pode ser reduzido depois
(remover idiomas, trimming parcial) se importar.
