# AfsBench - Fase 5C (Gargalo por regras, avisos no overlay e gráfico de frametime) - Plano

**Objetivo:** explicar o que limita o FPS durante o jogo (avisos no overlay e na aba Jogos) e no resumo da partida, sem IA, e completar o modelo 1 com o gráfico de frametime e o uso por núcleo.

**Spec:** `docs/superpowers/specs/2026-11-13-jogos-overlay-design.md`, itens 5.5 (avisos) e 5.6 (regras). Usa o que as fases 5A e 5B montaram (`GameTracker`, `LiveGameState`, `OverlayData`, `OverlayViewModel`).

## Regras (avaliadas a cada leitura de sensores, sobre os últimos 10 s; precisa de 5 leituras)

Na ordem, a primeira que valer:

| # | Condição (médias da janela) | Aviso no overlay |
|---|---|---|
| 1 | GPU a 5 °C ou menos do limite da guarda (83 °C) | GPU ESQUENTANDO · CONFIRA O COOLER |
| 2 | CPU a 5 °C ou menos do limite (TjMax - 15, ou 85) | CPU ESQUENTANDO · CONFIRA O COOLER |
| 3 | VRAM em uso ≥ 97% do total | VRAM CHEIA · BAIXE AS TEXTURAS |
| 4 | Uso da GPU ≥ 95% | LIMITADO PELA GPU · A PLACA ESTÁ NO MÁXIMO |
| 5 | GPU < 80% e o núcleo mais usado da CPU ≥ 95% | LIMITADO PELA CPU · UM NÚCLEO NO MÁXIMO |
| 6 | RAM em uso ≥ 92% | RAM CHEIA · FECHE PROGRAMAS |
| 7 | FPS parado (variação ≤ 3 na janela), GPU < 90% e núcleo < 90% | FPS TRAVADO EM N · IGUAL AO MONITOR (V-SYNC) ou LIMITE DE FPS / V-SYNC |
| 8 | FPS médio > 1,2 × Hz do monitor | MONITOR MOSTRA SÓ N · A TELA É DE N HZ |
| 9 | nada disso | sem aviso ("inconclusivo" no resumo) |

- O aviso muda só depois de 3 avaliações seguidas iguais (não pisca).
- Resumo da partida: cada regra que valeu em 30% do tempo ou mais vira uma linha com a evidência ("Limitado pela GPU em 72% do tempo"). Nenhuma: "Sem gargalo claro". Monitor configurado abaixo do máximo que aceita entra como dica ("Monitor em 60 Hz, aceita 75 Hz").

## Tarefas

1. `Core/Games/BottleneckAnalyzer.cs` + `SensorPicker.CpuMaxCoreLoad`, `CpuCoreLoads`, `VramTotalMb` (testes de cada regra, da ordem, da histerese e do resumo).
2. `GameTracker`: analisador por partida (alimentado no `OnSnapshot` com o FPS do último segundo), `LiveGameState.Warning`, `LiveGameState.FrameTimes` (últimos 120), `GameSessionRecord.Bottlenecks`; `GameInfo.MaxRefreshHz` lido do monitor do jogo.
3. Aba Jogos: linha "Gargalo agora" e conclusões no histórico de partidas.
4. Overlay: `OverlayData`/`OverlayViewModel` com aviso (vermelho para temperatura, amarelo para o resto), frametimes e uso por núcleo; modelo 2 troca o cabeçalho pelo aviso; modelo 4 ganha o bloco AVISO; modelo 1 ganha o gráfico de frametime e as barras por núcleo (controles `FrameTimeGraph` e `CoreBars`).
5. Conferir os modelos 1, 2 e 4 pelo render headless, `dotnet test`, publicar.
