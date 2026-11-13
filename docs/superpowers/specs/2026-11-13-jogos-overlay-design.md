# AfsBench: Jogos, FPS, gargalo e overlay (design)

> Data: 13/11/2026 · Estado: rascunho para aprovação
> Complementa o design geral (`2026-11-13-afsbench-design.md`). Substitui o item 5 da ordem de entrega e traz o overlay (antes "futuro") para agora.
> Modelos visuais aprovados: `anexos/2026-11-13-overlay-modelos.html` (abrir no navegador; 30 modelos).

## 1. Intenção (o porquê)

O Lucas joga nas lives com as próprias peças e quer que o público veja, em tempo real e de forma bonita, como a máquina está se saindo: FPS agora, mínimo, médio, máximo, 1% low, temperaturas e uso de GPU e CPU. Ele usa placa de captura, então **o que aparece no monitor dele vai para a live**. O overlay é a "cara" do canal durante o jogo, por isso precisa ser grande, legível em vídeo e personalizado, no estilo do MSI Afterburner, porém mais bonito.

Além do que aparece na tela, ele quer um **registro** de cada jogo: um resumo da partida inteira salvo no histórico, e capturas de benchmark feitas por tecla (Insert) que viram uma tabela tipo "jogo X, minha config, mín 29, méd 30, máx 40".

## 2. Objetivos, não-objetivos e anti-objetivos

**Objetivos**
- Medir o FPS de qualquer jogo sem mexer no jogo (sem injeção).
- Overlay por cima do jogo, ligado e desligado por um clique no AfsBench.
- Seletor de overlay com 30 modelos, favoritos, cor de destaque, canto da tela e tamanho ajustáveis.
- Placa de vídeo desenhada com ventoinhas que giram de acordo com o RPM real (para quando a placa para, em modo 0 RPM, a animação também para aos poucos).
- Sessão automática em segundo plano sempre que um jogo está rodando, com o resumo salvo no histórico.
- Captura de benchmark pela tecla Insert, salva numa tabela de gravações.
- Cálculo de gargalo por regras (sem IA), com avisos no overlay.

**Não-objetivos (agora)**
- Controle das ventoinhas (fica para uma fase própria depois do overlay, com proteções).
- Estimativa de FPS por configurações de sites externos (fase posterior).
- Ler as configurações gráficas de dentro do jogo ou do app da NVIDIA (o Lucas monta as próprias; ele escreve uma anotação livre).
- Integração com OBS ou TikTok LIVE Studio.
- Funcionar em tela cheia exclusiva (ver Restrições).

**Anti-objetivos (fracasso mesmo que "funcione")**
- O overlay ou a medição tirarem FPS perceptível do jogo, ou fazerem o jogo engasgar.
- Mostrar número inventado: sensor ausente aparece como "sem leitura" ou o campo some; FPS só aparece quando há medição real.
- Qualquer coisa que pareça trapaça para anti-cheat (injeção, hook dentro do processo do jogo, leitura de memória do jogo).
- Engolir a tecla Insert do jogo ou de outros programas (ele usa outras teclas para geração de quadros e mods).
- Overlay que pisca, troca de layout quando um número muda de tamanho, ou some e volta sozinho.
- Gravação automática que enche o disco ou que salva partidas de 3 segundos (abrir e fechar o jogo).

## 3. Restrições

- Mesmas do design geral: Windows 10/11 64 bits, sempre administrador, tudo local, leve.
- **Tela cheia exclusiva:** uma janela por cima não aparece sobre jogos em tela cheia exclusiva. O jogo precisa estar em "janela sem bordas" (ou tela cheia com otimizações do Windows, que a maioria dos jogos DX11/DX12 usa hoje). O programa deve avisar isso de forma clara quando detectar o caso, sem tentar contornar.
- **Vulkan e OpenGL:** a medição por ETW pega DirectX 9 a 12 com certeza; Vulkan e OpenGL só em alguns casos. Quando não houver quadros, o overlay mostra "FPS sem leitura" e o resto continua funcionando.
- **Orçamento de desempenho** (medir na máquina do Lucas antes de declarar pronto):
  - medição + overlay ligados: diferença de FPS médio do jogo menor que 2% comparado a tudo desligado;
  - CPU do AfsBench com overlay ligado: menos de 2% (Xeon E5-2667 v4);
  - animações do overlay (ventoinhas, borda holográfica) limitadas a ~30 quadros por segundo e pausadas quando o overlay está escondido.
- Código do ResetExplode pode ser copiado e adaptado (licença MIT, manter o aviso). Não trazer os problemas de segurança já conhecidos (DLL extraída na pasta temporária, NVML pelo PATH, configuração sem validação).

## 4. Abordagens consideradas

**Como o overlay aparece na tela**

| Abordagem | Prós | Contras |
|---|---|---|
| **Janela transparente, sempre no topo, que deixa o clique passar** ✅ | Nada entra no jogo; seguro com anti-cheat; dá para usar todo o visual do Avalonia; vai para a placa de captura como qualquer coisa na tela | Não aparece em tela cheia exclusiva |
| Injeção no jogo (como o RivaTuner/RTSS) | Aparece até em tela cheia exclusiva | Risco com anti-cheat, complexo, quebra com atualização de jogo, vai contra o anti-objetivo |
| Fonte de navegador no OBS | Fácil de desenhar | Não faz parte do programa; o Lucas não quer integração com OBS |

**Como o FPS é medido**

| Abordagem | Prós | Contras |
|---|---|---|
| **ETW, eventos de "quadro entregue" (igual ao PresentMon; adaptar `FrameMonitor.cs` do ResetExplode)** ✅ | Sem injeção; pega qualquer processo; já existe código pronto para adaptar | Vulkan/OpenGL parciais; precisa de administrador (já temos) |
| Rodar o PresentMon da Intel como processo separado | Muito testado | Mais um executável para distribuir e atualizar; menos controle |
| Hook da função Present dentro do jogo | Pega tudo | É injeção: descartado |

**Escolha:** janela transparente + ETW. Decidido na conversa (o Lucas confirmou que o que aparece na tela vai para a live pela placa de captura). As outras ficam fora pelos riscos acima.

## 5. Decisões já tomadas

### 5.1 Detecção do jogo
- Um "jogo ativo" é um processo que está entregando quadros pelo ETW de forma contínua (proposta: 20 FPS ou mais por 5 s seguidos) e é dono da janela em primeiro plano. Lista de exclusão para não confundir com jogo: o próprio AfsBench, dwm, explorer, navegadores, Discord, OBS, programas de captura e afins.
- **Nome do jogo:** sai do processo (nome do produto no executável; se não tiver, título da janela; por último, nome do .exe). O Lucas pode renomear, e o nome fica lembrado para aquele executável.
- **Resolução e taxa:** automáticas. Resolução = tamanho da área da janela do jogo (em janela sem bordas costuma ser a do monitor); taxa = taxa atual do monitor onde a janela está.

### 5.2 Sessão automática em segundo plano (o "resumo")
- Começa sozinha quando um jogo fica ativo e termina quando ele para de entregar quadros por 10 s ou fecha. Roda com o overlay ligado ou desligado.
- **Ignora os primeiros 15 s** (tela de carregamento) para o cálculo de FPS.
- Sessões com menos de 60 s de jogo medido são descartadas (abrir e fechar não suja o histórico).
- O resumo vai para o histórico: jogo, resolução, taxa do monitor, hardware da sessão (GPU, CPU, RAM pela impressão digital da fase 1), duração, FPS mín/méd/máx, 1% low e 0,1% low, mín/méd/máx de cada sensor relevante (como o resumo dos testes de estresse) e as conclusões de gargalo com a evidência.

### 5.3 Captura de benchmark (tecla Insert)
- Insert inicia; Insert de novo para. Enquanto grava, o overlay mostra "● GRAVANDO 00:42".
- Só funciona com um jogo ativo; sem jogo, ignora (e o AfsBench mostra um aviso discreto na própria janela, não no overlay).
- A captura não ignora os 15 s iniciais (é o Lucas que escolhe a hora de começar). Capturas com menos de 10 s são descartadas com aviso.
- A tecla **não pode ser engolida**: o jogo e outros programas continuam recebendo o Insert. Escolha do Claude: ler o teclado por Raw Input em modo passivo (não é gancho dentro de outros programas e não bloqueia a tecla). A tecla é configurável, com Insert como padrão.
- **Tabela de gravações** (nova aba "Jogos" do AfsBench), uma linha por captura:
  - data, jogo, resolução (automática), anotação livre (ex.: "meu preset ultra");
  - FPS mínimo, médio e máximo em destaque; 1% low numa coluna menor;
  - placa e processador usados na captura.
- A anotação é opcional e o último texto usado fica lembrado por jogo (já vem preenchido na próxima captura do mesmo jogo). Pode editar ou apagar uma linha depois.

### 5.4 Como os números são calculados
- **FPS agora:** média dos quadros do último meio segundo, atualizada 2 vezes por segundo (não pisca).
- **Mínimo:** a pior média de 1 s da sessão/captura (não um quadro solto).
- **Máximo:** a melhor média de 1 s.
- **Médio:** total de quadros dividido pelo tempo.
- **1% low e 0,1% low:** pelo tempo de quadro (média dos 1% e 0,1% quadros mais lentos convertida em FPS), mesma fórmula já usada no teste de GPU da fase 2.
- **Frametime** (modelos que mostram): tempo de quadro atual em ms.

### 5.5 Overlay
- **Liga e desliga por um botão** no AfsBench. Ligado, ele só aparece de fato quando um jogo está ativo; sem jogo, fica escondido.
- **Janela:** sem bordas, transparente, sempre no topo, deixa o mouse passar, fora da barra de tarefas e do Alt+Tab. Fica no monitor do jogo.
- **Posição e tamanho:** canto escolhido (os 4 cantos, topo centro e base centro) e escala (proposta: 50% a 200%). O tamanho padrão é pensado para ser legível em 1080p na live e no vídeo depois.
- **Seletor de overlay:** os 30 modelos do anexo, com prévia, estrela de favorito e filtro "só favoritos". Cor de destaque escolhida pelo usuário (roxo, verde, azul, laranja, rosa e personalizada); modelos com cores próprias (ex.: Colorido por peça, Holográfico) mantêm as suas.
- **Nomes das peças:** automáticos pelo inventário da fase 1 (ex.: "RTX 5060", "XEON E5-2667 V4").
- **Sensor ausente:** o campo some ou mostra "sem leitura"; nunca um valor inventado. Consumo da CPU marcado "não confiável" (regra da fase 2) aparece assim também no overlay.
- **Layout estável:** números com largura fixa (algarismos tabulares e espaço reservado), para nada pular quando o valor muda.
- **Placa desenhada e ventoinhas:** desenho genérico de placa compacta (sem logos), ventoinhas animadas e opcionais:
  - **Automático:** gira conforme o RPM do sensor; se a placa só informa %, usa a %; em 0 RPM mostra "PARADA" e a animação freia aos poucos (uns 2 a 3 s), acelerando aos poucos quando volta.
  - **Manual:** para placa sem sensor; o Lucas escolhe a velocidade do desenho, e o texto mostra "GIRANDO".
  - **Desligado:** placa parada.
  - O programa escolhe Automático quando há sensor e Manual quando não há; o Lucas pode trocar.
- **Avisos no overlay:** gargalo e alertas aparecem nos modelos que têm espaço de aviso (ex.: 2 Painel com aviso, 4 Faixa de transmissão). Exemplos: "LIMITADO PELA GPU", "GPU ESQUENTANDO · CONFIRA O COOLER". Um aviso só aparece depois de valer por alguns segundos seguidos e some do mesmo jeito (sem piscar).

### 5.6 Gargalo por regras
- As regras do design geral (GPU, CPU pela thread principal, VRAM, RAM, térmico, FPS travado/V-Sync, FPS acima da taxa do monitor, monitor abaixo da taxa máxima, inconclusivo), adaptando `BottleneckAnalyzer.cs` do ResetExplode e acrescentando o monitor e o "inconclusivo".
- Avaliadas sobre uma janela móvel (proposta: últimos 10 s) para o resultado não ficar trocando.
- "GPU ESQUENTANDO" usa o mesmo limite da guarda de segurança da fase 2 (aviso antes do corte, nunca acima do limite do hardware).
- No resumo da sessão, cada conclusão vem com a evidência (ex.: "GPU 97% em 92% do tempo").

### 5.7 Escolhas do Claude (para o Lucas conferir)
- **Quais números o overlay mostra:** mín/méd/máx e 1% low da sessão automática (desde o começo do jogo, sem os 15 s iniciais). Enquanto uma captura por Insert está gravando, mostra os números da captura. A sessão automática continua rodando por baixo durante a captura.
- **Mais de uma placa de vídeo:** o overlay mostra a placa que está rodando o jogo (a de maior uso durante a sessão).
- **Canto e escala** valem para todos os modelos (trocar de modelo não muda a posição).
- **Aba Jogos** segue o visual atual do AfsBench (sem mockup próprio): tabela de gravações em cima, histórico de sessões embaixo, controles e seletor do overlay ao lado.
- **Outro programa de FPS aberto** (Afterburner/RTSS, PresentMon): a medição tem que continuar funcionando ao mesmo tempo; se o Windows recusar a sessão de ETW, o AfsBench avisa em vez de travar.

### 5.8 Configurações que ficam salvas
Overlay ligado/desligado, modelo escolhido, favoritos, cor, canto, escala, modo das ventoinhas e velocidade manual, tecla da captura, nomes renomeados de jogos, última anotação por jogo. Tudo no `AppSettings` (JSON validado), seguindo o padrão atual.

## 6. Ordem de entrega (proposta)

1. Medição de FPS por ETW + detecção do jogo + sessão automática + histórico (sem overlay ainda; aparece na aba Jogos).
2. Captura por Insert + tabela de gravações.
3. Overlay: motor (janela, posição, escala, dados ao vivo, ventoinhas) + os modelos favoritos do Lucas primeiro.
4. Gargalo por regras + avisos no overlay.
5. Os modelos restantes, até completar os 30.

## 7. Esboço de arquitetura

- **Núcleo (`AfsBench.Core`):** estatísticas de quadros (FPS agora, mín/méd/máx, 1% e 0,1% low), regras de gargalo, sessão de jogo e captura, registros salvos. Tudo testável com quadros e sensores simulados.
- **Windows (`AfsBench.Windows`):** leitor ETW de quadros (TraceEvent), detecção do jogo (processo em primeiro plano, nome, resolução, taxa do monitor), leitura passiva da tecla.
- **App (`AfsBench.App`):** aba "Jogos" (tabela de gravações, histórico de sessões, controles do overlay e seletor), janela do overlay com um visual por modelo.
- **Dados:** um JSON por sessão e por captura, no mesmo padrão do `ResultStore` atual (escolha do Claude: mantém o que já existe; o SQLite do design geral pode vir quando houver comparação entre muitas peças).

## 8. Fica a critério do construtor

- Valores exatos propostos acima (20 FPS por 5 s, 10 s, 60 s, janela de 10 s do gargalo), desde que documentados.
- Como cada um dos 30 modelos vira tela no Avalonia (pode compartilhar peças entre modelos), mantendo o visual do anexo.
- Lista de exclusão de processos.
- Como mostrar a prévia no seletor.

## 9. Em aberto

- Lista dos modelos favoritos do Lucas, para entrar primeiro (etapa 3).
