# Validação das estimativas de FPS para hardware antigo (21/12/2026)

Resultado: **nenhuma mudança no `FpsEstimator.cs`**. A regra era só mexer com 2 fontes independentes concordando em ~15%; só achei uma fonte com FPS medido de verdade (iXBT) e o resto são calculadoras/estimativas ou relatos sem método. Nada foi inventado.

## Como as contas foram feitas à mão

FPS = GpuRef x índice da placa / 100 x fator de resolução x fator do preset. GTX 1060 = índice 33; presets: Baixo 1,6 / Médio 1,3 / Alto 1,0. Processador não limita nesses casos (índice alto o bastante).

## Placas antigas (GTX 1060 6 GB, 1080p, sem upscaling)

Fonte medida: iXBT, teste de 2026 (um só site): https://www.ixbt.com/3dv/geforce-gtx-1060-3gb-6gb-test-2026.html . Os nomes dos presets do jogo não são idênticos aos nossos; mapeei Low = Baixo, Medium = Médio, High = Alto.

| Item | O estimador dá | Fontes dizem | Fonte | Decisão | Mudou? |
|---|---|---|---|---|---|
| Battlefield 6, GTX 1060 | Baixo 63 / Médio 51 / Alto 40 | Low 54 / Medium 49 / High 41 | iXBT; CheckFPS (estimativa por modelo, não medida): Low 54, Medium 41, High 32 | Bate com iXBT (dentro de 15% em Médio/Alto); CheckFPS não é medição independente | Não |
| Forza Horizon 6 | Baixo 41 / Médio 33 / Alto 25 | Low 60 / Medium 45 / High 37 | iXBT | Estimador ~35% abaixo; só 1 fonte | Não |
| Halo: Campaign Evolved | Baixo 26 / Médio 21 / Alto 16 | Low 32 / Medium 20 | iXBT | Bate no Médio, 20% abaixo no Baixo; só 1 fonte | Não |
| Resident Evil Requiem | Baixo 35 / Alto 22 | Low 36 | iXBT | Bate | Não |
| Call of Duty: Modern Warfare 4 | Médio 58 / Alto 45 | Basic 48 / Balanced 37 | iXBT | Presets do jogo não mapeiam bem; inconclusivo | Não |
| Assassin's Creed Shadows | Baixo 34 / Médio 28 | Low 26 / Medium 24 | iXBT | Estimador ~20% acima; só 1 fonte | Não |
| Control Resonant | Baixo 41 / Médio 33 | Low 25 / Medium 23 | iXBT | Estimador ~45% acima; só 1 fonte | Não |
| 007 First Light | Baixo 41 / Médio 33 | Low 23 / Medium 20 | iXBT | Estimador ~65% acima; só 1 fonte | Não |
| AC Black Flag Resynced | Baixo 53 / Médio 43 | Low 28 / Medium 26 | iXBT | Estimador ~70-90% acima; só 1 fonte | Não |
| Crimson Desert | Baixo 40 | Low 20 | iXBT | Estimador ~2x acima; só 1 fonte | Não |
| Índice da GTX 1060 (33) | - | Sem erro sistemático: o estimador erra para cima em uns jogos e para baixo em outros | iXBT | O índice em si parece razoável; o erro é por jogo (GpuRef), e jogo a jogo falta segunda fonte | Não |
| GTX 960/970/980, 1050 Ti, RX 480/580, GTX 1650/1660 | índices 20/31/38, 20, 30/32, 28, 38 | Não achei testes de 2026 com FPS por jogo (iXBT cita que a RX 480 nem abre vários jogos) | - | Sem evidência | Não |

Observação: Doom: The Dark Ages não abre na GTX 1060 (exige ray tracing por hardware, segundo a iXBT). O estimador devolve um número mesmo assim; vale um aviso na tela no futuro (não implementado, fora do meu escopo).

Jogos em que o estimador parece otimista para placa velha (Control Resonant, 007, AC Black Flag, Crimson Desert) têm GpuRef calibrado em "recomendado da Steam"; o dado da iXBT sugere subir a exigência deles em cerca de 1,5x a 2x. **Recomendo repetir a conferência quando houver uma segunda fonte medida** (por exemplo, testes do Digital Foundry/TechPowerUp com GTX 1060 nesses jogos).

## GTA VI na GTX 1060 (não verificado)

| Item | Estimador | Fontes dizem | Fonte | Decisão | Mudou? |
|---|---|---|---|---|---|
| GTA VI em GTX 1060 (ports não oficiais) | "GTA VI" 55 x 0,33 = ~18 FPS; "ports da comunidade" 81 x 0,33 = ~27 FPS (1080p/Alto) | De 6-10 FPS (cena de prisão, cortes visuais grandes) a 22 FPS, até "50 FPS com FSR 3" (vídeo de um port LARP, relato de segunda mão) | https://dev.ua/en/news/neofitsiinyi-pk-port-gta-vi-zapustyly-na-10-richnii-geforce-gtx-1060-1797602979 ; https://en.gamegpu.com/news/igry/geforce-gtx-1060-spravilas-s-zapuskom-gta-6-v-22-fps-dazhe-s-medlennogo-hdd ; https://www.tweaktown.com/news/114996/gta-6-runs-on-a-decade-old-gtx-1060-and-looks-like-a-ps2-game/index.html | Rumores/vídeos sem método e com ajustes diferentes; a faixa (6 a 50) é larga demais. O valor ~18-27 está dentro dela. Não mexer | Não |

## Processadores antigos (Xeon E5 v3/v4) com placa nova

| Item | Estimador | Fontes dizem | Fonte | Decisão | Mudou? |
|---|---|---|---|---|---|
| E5-2680 v4 + RTX 5090D, Cyberpunk 4K RT Overdrive | CPU 150 x 0,38 = 57 FPS (teto); placa limita antes em 4K | 29 FPS médio contra 34 do 9800X3D (-17%), 1% baixo 19 vs 24 | https://www.tomshardware.com/pc-components/gpus/rtx-5090d-tested-with-nine-years-old-xeon-cpu-that-cost-usd7-it-does-surprisingly-well-in-some-games-if-you-enable-mfg (números via busca; a página não carregou inteira); https://www.pcgameshardware.de/Geforce-RTX-5090-Grafikkarte-281029/News/alter-Prozessor-gut-manchmal-1465550/ (403 ao abrir) | Teste em 4K: a placa é o limite, então não mede o teto do processador. Não serve para calibrar o CpuCap | Não |
| E5-2667 v4 + RTX 5060 (32 GB), 1080p | Ex.: Cyberpunk CPU 150 x 0,45 = 68 FPS; MW4 210 x 0,45 = 95 | Não achei medição real desse par; só calculadoras de gargalo (HowManyFPS) e uma estimativa de "gargalo de 24%" | https://howmanyfps.com/bottleneck-calculator/geforce-rtx-5060-vs-xeon-e5-2687w | Calculadora não é medição. O índice 45 já vem de benchmark do próprio AfsBench ("Processador em jogo": 142 FPS) | Não |
| Xeon DDR3 (E5 v2/v1) com placa nova | E5-2670 v2 = 31, E5-2670 = 26 | Nenhuma medição encontrada | - | Sem evidência | Não |
| "Xeon rodando bem com RTX 5060 e 32 GB" (relato do dono) | - | Nenhuma fonte achada | - | Não verificado | Não |

## Conclusão

- Nenhum número do catálogo ou das tabelas foi alterado; nenhum teste precisou mudar.
- Próximo passo útil (precisa de fonte medida, não calculadora): segunda fonte para Control Resonant, 007 First Light, AC Black Flag Resynced e Crimson Desert em GTX 1060/1650/1660; e medição de Xeon E5 v3/v4 em 1080p com placa de gama média.
