# AfsBench: rework visual completo

Desenho combinado com o Lucas entre 19 e 22/11/2026, tela por tela, com modelos em tamanho real (1920x1040). Cada
tela aprovada tem um HTML em `docs/design-salvo/`, que é a referência visual. Este documento junta o porquê, as
regras e o que cada tela tem. O que está marcado *(decisão do construtor)* foi decidido por mim e o Lucas pode mudar.

## Por que
O Lucas acha o visual atual pouco agradável: coisas desalinhadas, falta de ícones, cara de "feito por IA" e layout
parecido demais com o do ResetExplode. O AfsBench aparece em live, então a tela precisa ficar bonita e se entender de
longe. Os gráficos e as funções de hoje ele gosta. O que muda é a cara e a organização.

## Objetivos
- Uma identidade própria: navegação por dock embaixo, abas em pílula, cartões arredondados, ícones de verdade
  (estilo Lucide) e fonte Onest.
- Cinco "ambientes" de cor, cada um em versão escura e clara, escolhidos num painel com prévia ao vivo.
- Cada tela redesenhada conforme o modelo aprovado (lista abaixo).
- Desenhos das peças (processador, memória, placa de vídeo, disco, placa-mãe, notebook) feitos a partir do hardware
  de verdade.
- Funciona em 1920, 1600 e 1366 de largura sem cortar nada.

## Não objetivos
- Os 31 overlays de jogo não mudam (só a tela que escolhe o overlay ganha o visual novo).
- Nenhuma função nova de sistema além das listadas em "Coisas novas".
- Linux, RGB e Arduino ficam para depois.

## Antiobjetivos (estraga mesmo funcionando)
- Voltar a ter cara de painel genérico: ícone feito com caractere unicode, rótulo em CAIXA ALTA em tudo, espaço
  vazio sem motivo, cartões todos iguais sem hierarquia.
- Quebrar alguma função que existe hoje (relatórios, overlay, gravação F9, perfis de jogo, modo jogo, testes).
- Baixar qualquer coisa da internet para montar a tela (fontes, ícones, capas). Tudo fica dentro do AfsBench ou
  vem do PC (cache da Steam, ícone do .exe).
- Usar travessão "—" em qualquer texto da interface.

## Restrições
- C# .NET 10 + Avalonia 12, Windows, roda como administrador.
- Textos em PT-BR simples; sem travessão.
- Nada de testar no PC do Lucas o que muda o sistema (modo jogo, DNS, drivers, winget, HAGS, perfis de GPU, purge de
  memória, perfil de abertura de jogo). Leitura pode.
- Sem push; publicar só com o AfsBench fechado (`scripts/publicar.ps1`).
- Segurança: nada de executável temporário, caminhos absolutos de DLL e validação de toda entrada externa.

## Caminhos considerados
1. **Retocar as telas atuais** (trocar cores, fontes e espaçamento no lugar). É rápido, mas mantém a organização que
   o Lucas não gosta (menu lateral, seções empilhadas) e não chega nos modelos aprovados.
2. **Sistema de design novo no Avalonia e reconstrução tela por tela** (escolhido). Primeiro entram os tokens de
   cor por ambiente, os estilos e os controles comuns (quadro, cartão, abas em pílula, dock, chave, etiqueta, gaveta,
   desenho de peça). Depois cada View é refeita em cima disso, uma área por vez, mantendo os ViewModels e a lógica.
3. **Interface em HTML dentro de um WebView**, reaproveitando os modelos. Os modelos virariam a tela de verdade, mas
   isso traz um navegador embutido, outra pilha, ponte de dados ao vivo e mais superfície de ataque. Também foge do
   que o projeto já usa.

O caminho 2 é *(decisão do construtor)*: o Lucas falou do resultado e deixou o "como" comigo. Os ViewModels e o
núcleo (`AfsBench.Core`, `AfsBench.Windows`) ficam como estão, exceto onde uma tela precisa de dado novo.

## Sistema de design

### Ambientes de cor
Referência: `docs/design-salvo/aparencia/ambientes.html` (objeto `AMB`, com as cores exatas de cada um).

| Ambiente | Escuro: fundo / cartão / destaque | Claro: fundo / cartão / destaque |
|---|---|---|
| Noite azul (padrão) | #0a1228 / #101b38 / #3ed6ff | #e8eef9 / #ffffff / #0a8fb8 |
| Grafite e cobre | #14110e / #1f1a16 / #e3874a | #efe8df / #fffcf8 / #b85d23 |
| Vidro (gradiente e cartões de vidro) | #0c0f1a / branco 4% / #b490ff | #eef0fb / branco 72% / #6b46e5 |
| Papel e tinta | #191917 / #22221f / #6d8cff | #e8e6df / #fbfaf6 / #2f5bff |
| Cor por peça | #0c0d11 / #15171d / #9b7bff | #eceef3 / #ffffff / #6a45f0 |

Cada ambiente define: fundo, cartão, campo, linha, texto apagado, texto, destaque A, B e C, e um extra opcional (o
gradiente do fundo, o vidro).

Ficam fixos em todos os ambientes:
- **Cores de estado:** verde é ok, laranja é aviso, vermelho é erro.
- **Cores das marcas:** NVIDIA verde, AMD vermelho, Intel azul.
- **Cores das peças:**
  - processador roxo #9b7bff;
  - memória #3fd6c6;
  - placa de vídeo #ff9a52;
  - disco #5c9dff;
  - jogos #ffd166.

Os desenhos de placa-mãe e notebook ficam escuros também no tema claro.

### Base
- **Fonte:** Onest (400 a 800), guardada dentro do app. Números com algarismos de largura fixa (tabular).
- **Ícones:** traço no estilo Lucide (licença ISC), guardados como Geometry. Nunca caracteres unicode no lugar de ícone.
- **Cantos:** 18 a 22 nos cartões grandes, 12 a 14 nos itens, pílula nos botões de aba.
- **Quadro** (o bloco mais usado):
  - ícone colorido e nome em cima;
  - número grande (40 a 60) com a unidade pequena;
  - uma linha de apoio embaixo;
  - opcionalmente, uma linha fina do último minuto com escala fixa.

### Navegação
Referência: `docs/design-salvo/navegacao/dock-modelo-C.html` (modelo C).

- **Dock** flutuante embaixo, no centro:
  - Início, Hardware, Testes, Benchmarks, Jogos e Ferramentas;
  - um separador;
  - o pincel (Configurações) e o ícone de relatório.
- O item ativo é uma pílula clara. Em tela estreita, os nomes somem e ficam só os ícones.
- Não tem mais menu lateral.
- Cada área tem **abas em pílula** no topo, ao lado do título:

| Área | Abas |
|---|---|
| Início | sem abas: é o Resumo (Modelo A) |
| Hardware | Peças, Sensores, Placa de vídeo, Bateria (só em notebook) |
| Testes | Ao vivo, Memória RAM |
| Benchmarks | Benchmarks, Resultados |
| Jogos | Agora, Overlay, Histórico, Biblioteca, FPS esperado |
| Ferramentas | Otimização, Rede, Programas, Drivers, Overclock na BIOS |

- **Relatório:** o ícone do dock abre um menu pequeno com Relatório completo e Relatório de jogos. Ele substitui os
  botões grandes de hoje.
- **Tema:** sai o botão "Tema claro" da tela. O modo vai para o painel de Configurações.

### Painel de Configurações
Referência: `docs/design-salvo/aparencia/painel-configuracoes.html`.

O pincel do dock abre uma gaveta pela direita, com fundo opaco ou desfocado. Ela tem as abas Aparência, Geral, Teclas
e Avisos.

**Aparência:**
- Modo: Escuro, Claro ou Igual ao Windows.
- Cartões dos 5 ambientes, cada um com uma mini prévia.
- Clicar num cartão aplica na hora, como prévia. **Aplicar** mantém a escolha. **Cancelar**, o X ou clicar fora volta
  ao que era.

**Geral, Teclas e Avisos:** recebem as opções que já existem espalhadas pelo programa:
- as teclas do overlay e da gravação;
- os avisos de temperatura;
- a pasta dos relatórios.

*(decisão do construtor)*

## Telas (referência visual em `docs/design-salvo/`)

### Início
O programa abre aqui. Não tem abas nem atalhos (o Lucas achou que a organização já basta). O Início é o Resumo:

- **Resumo** (`inicio/modelo-A.html`): o "Modelo A".
  - **Processador:** soquete tracejado, temperatura, uso, clock, consumo e gráfico ao vivo.
  - **Memória:** um pente por slot, com o preenchimento igual à velocidade em uso dividida pela nominal (laranja
    quando roda abaixo) e o simulador de 2, 4 ou 8 slots.
  - **Placa de vídeo:** 6 quadros (uso, clock, consumo, VRAM, ventoinha, temperatura da memória).
  - **Placa-mãe desenhada:**
    - soquete com a marca e o modelo do processador;
    - slots DIMM acesos ou vazios;
    - placa de vídeo vista de cima no PCIe x16, com a etiqueta da largura real (x8);
    - placas x1 e x4 quando existem;
    - M.2 ocupado ou livre;
    - portas SATA acesas;
    - painel traseiro com USB 3.0 azul e 2.0 branca acesas quando em uso, e LED do RJ45;
    - conectores de 24 pinos e EPS 8 pinos com os cabos.
  - **Do lado da placa-mãe:**
    - a ficha;
    - "Conectado agora" (quantos USB, cabo ou Wi-Fi);
    - a dica dos canais de memória.
  - **Monitores:** tipo de conexão, Hz de agora e o máximo que o monitor aceita. Se a conexão informada não existe na
    placa de vídeo (adaptador), mostra a conexão da placa (ex.: DisplayPort), sem falar em adaptador.
  - **Discos:** barra de usado e livre.
  - **Sistema:**
    - versão e compilação do Windows, data de instalação e ligado desde;
    - UEFI, Secure Boot e TPM;
    - driver, plano de energia, HAGS e PawnIO;
    - número de processos e erros de hardware.
  - **Variante notebook:**
    - um desenho de notebook com a tela mostrando a resolução e os Hz;
    - adesivo do processador (AMD RYZEN ou intel CORE) e adesivo NVIDIA só se houver placa dedicada;
    - portas laterais e LED de carga;
    - SO-DIMM ou memória soldada;
    - a placa integrada mostra só uso, clock e "da RAM em uso";
    - saúde da bateria no Sistema.
- **Topo do Início:** saem os botões de atalho do modelo ("Teste rápido", "Benchmarks", "Biblioteca"). No lugar
  entram três ícones pequenos com as redes do Lucas, que abrem no navegador padrão de quem clicar:
  - Twitch: https://www.twitch.tv/afslucas
  - YouTube: https://www.youtube.com/c/@aflucas
  - TikTok: https://www.tiktok.com/@afslucas

  Os ícones são os oficiais de cada rede, em traço ou cheios, do tamanho dos outros ícones do topo, e mostram a dica
  com o nome. Os endereços ficam fixos no código. Abrir só aceita `https://`, sempre pelo navegador padrão, e nunca
  usa um endereço que veio de fora.

### Hardware
- **Peças** (`hardware/pecas-todas-fichas.html`): um cartão por peça, em 4 colunas, todas de uma vez:
  - processador, placa de vídeo, memória, discos;
  - rede, sistema, monitores, placa-mãe.

  Cada cartão tem desenho pequeno e ficha em partes. Os valores que merecem atenção ficam em laranja: memória abaixo
  do nominal, PCIe 3.0 x8, monitor a 60 de 75 Hz, disco quase cheio. Botões Copiar ficha e Ler de novo.
- **Sensores** (`hardware/sensores-por-peca.html`): um cartão por peça em 3 colunas, com todas as leituras (agora,
  mínimo, máximo), separadas por tipo (temperaturas, clocks, uso, energia, ventoinhas, tensões). "Sem leitura" quando
  o hardware não informa. Busca e botão Zerar mínimo e máximo.
- **Placa de vídeo** (`placa-video/placa-video-deslizante.html`):
  - desenho e ficha à esquerda;
  - 6 quadros ao vivo;
  - perfis num **seletor deslizante** com 4 paradas (Econômico, Equilibrado, Padrão, Parrudo apagado quando a placa
    não passa do padrão);
  - quadros do efeito, gráfico de consumo dos últimos 2 minutos com a linha do limite, e os botões Aplicar e Voltar
    ao padrão.

  Mexe só no limite de energia e no teto de clock, e volta ao fechar ou reiniciar.
- **Bateria:** só em notebook. Não foi desenhada; segue o estilo de Sensores *(decisão do construtor)*.

### Testes
- **Ao vivo** (`testes/testes-ao-vivo-quadros.html`):
  - lista de testes à esquerda, por nível (Rápido, Padrão, Longo, Extremo);
  - topo com o teste, as etapas, o tempo que falta e Parar;
  - faixa verde "dentro do limite";
  - 9 quadros com número grande e uma linha fina e lisa só do último minuto, com escala fixa.
- **Memória RAM** (`testes/memoria-quadros.html`):
  - à esquerda, os pentes slot por slot (desenho, marca, quanto aceita, rodando a, canal), o total, o livre para o
    teste e o último resultado;
  - à direita, o topo com progresso, erros e Parar, e 6 quadros: erros, conferido, falta, passada, padrão e
    velocidade.

  Banda e latência saem desta tela e vão para Benchmarks.

### Benchmarks
- **Benchmarks** (`benchmarks/benchmarks-C.html`, modelo C):
  - **Desenho grande da peça** com a ficha e 4 miniaturas para trocar: Processador, Memória, Placa de vídeo, Disco.
    - Xeon todo em alumínio;
    - memória preta com dissipador grafite;
    - RTX com ventoinhas de 9 pás que giram, sem a risca laranja;
    - disco: HD aberto e SSD SATA com os conectores na borda curta.
  - **Linhas de teste:** nome, nota grande, histórico, variação e Rodar, mais o botão "Rodar os N testes de nota".
  - **Testes por peça:**
    - processador: vários núcleos, um núcleo, jogo e Estabilidade;
    - memória: Banda e Latência (novos) e Estabilidade (12 min, procura erros);
    - placa: Cena de jogo, Ray tracing e Estabilidade;
    - disco: Leitura e escrita e Carregamento de jogo, com os seletores de unidade e tamanho.
  - **Estabilidade do processador e da placa sem limite de tempo:**
    - "Iniciar" roda até a pessoa parar;
    - marcos de 10, 30 e 60 minutos;
    - a nota "30 minutos sem nenhum problema = peça estável. Para peça usada, vale deixar 1 hora.";
    - o último resultado aparece como "42 min sem problema", com a máxima e os erros.
- **Resultados** (`resultados/resultados-destaque.html`):
  - as duas situações (A e B) em cima, com as peças, e a peça que mudou em amarelo;
  - o botão de inverter;
  - a tabela lado a lado em duas colunas, por peça e jogos;
  - linha que mudou com fundo verde ou vermelho, e linhas iguais (menos de 3%) apagadas;
  - os jogos com FPS médio e 1% mais baixo em linhas separadas.

### Jogos
- **Agora** (`jogos/agora-quadros.html`):
  - faixa com a capa pequena, o nome, o tempo jogando e Gravar (F9);
  - aviso de gargalo;
  - quadros: FPS agora com a linha do último minuto, médio, 1% mais baixo, mínimo, máximo, thread mais usada, uso da
    placa e temperaturas;
  - coluna "Ajustes deste jogo" (configuração gráfica, overlay, custo do overlay, nome, não é jogo).
- **Overlay** (`jogos/overlay-decisao.md`): a galeria de hoje, igual, só com o visual novo.
- **Histórico** (`jogos/historico-tabelas.html`): as duas tabelas de hoje, Gravações e Partidas, com o visual novo:
  - capa pequena;
  - anotação editável;
  - gargalo em etiqueta laranja.
- **Biblioteca** (`jogos/biblioteca-capas.html`):
  - capas grandes em pé, com o FPS médio no canto e a etiqueta "perfil";
  - passando o mouse aparecem Jogar e Perfil;
  - filtros por loja e busca;
  - chaves "Overlay ao jogar" e "Modo jogo ao jogar";
  - "Adicionar jogo" como a última capa (arrastar o .exe);
  - o **perfil abre como gaveta pela direita**, igual ao painel de Configurações.
- **FPS esperado** (`jogos/fps-esperado-capas-e-tabela.html`):
  - **capas com o FPS como visão principal**, e um botão **Capas / Tabela** que troca para a tabela com barras (com o
    risco nos Hz do monitor);
  - coluna "Simular com": processador e placa com desenho, régua de quem segura o FPS e os ajustes;
  - etiquetas de origem: medido em verde, simulado em azul, tabela em cinza.

### Ferramentas
- **Otimização** (`ferramentas/otimizacao-quadros.html`):
  - quadro grande do modo jogo com o botão de ligar;
  - embaixo, quadros de Ajustes (chaves), Fechar ao ligar (e o que nunca fecha), Placa de vídeo (HAGS), Memória (em
    espera) e Abrem com o Windows.
- **Rede** (`ferramentas/rede-veredito.html`):
  - veredito grande "aguenta jogo e live juntos" com uma frase;
  - os 6 números do teste;
  - DNS (testar todos, voltar ao que era, automático, aplicar);
  - rota com o salto do pulo em laranja e a explicação.
- **Programas** (`ferramentas/programas-abas.html` e `programas-decisao.md`):
  - abas **Instalar / Atualizar** (com o número de atualizações);
  - a lista completa em colunas por categoria, com ícones reais (do .exe se instalado, pacote embutido se não);
  - categorias novas **Dev** e **Antes e depois de formatar**, com a lista no `programas-decisao.md`.
- **Drivers** (`ferramentas/drivers-video-destaque.html`):
  - driver de vídeo grande no topo, com o desenho da placa, instalado e mais novo, Game Ready / Studio, Instalar,
    Verificar e Site oficial;
  - quadros Placa-mãe, Windows Update e Cópia de segurança;
  - lista dos drivers instalados com assinatura.
- **Overclock na BIOS** (`ferramentas/overclock-quadros.html`):
  - em cima, quadros com o veredito (com a barra de quanto dá), o processador e a placa-mãe;
  - embaixo, à esquerda, "O que dá e o que não dá" (verde, laranja, vermelho) com o **aviso discreto de conta e
    risco** no fim;
  - à direita, o passo a passo com o caminho no menu da BIOS.

## Coisas novas que as telas precisam (dados e funções)
1. **Leitores novos** (só leitura):
   - número de slots de memória (`Win32_PhysicalMemoryArray.MemoryDevices`);
   - largura PCIe atual e máxima (`DEVPKEY_PciDevice_CurrentLinkWidth` / `MaxLinkWidth`);
   - USB em uso por porta;
   - M.2 e NVMe ocupados;
   - conexão do monitor (`WmiMonitorConnectionParams.VideoOutputTechnology`);
   - data de instalação e ligado desde (`Win32_OperatingSystem`);
   - Secure Boot e TPM;
   - tipo de gabinete (`Win32_SystemEnclosure.ChassisTypes`, para notebook);
   - rede física (ignorando VPNs).
2. **Desenhos gerados pelo hardware:** placa-mãe, notebook, processador, pentes, placa de vídeo e disco.
3. **Benchmarks de memória** Banda e Latência: o teste já existe no AfsBench (hoje em Testes > Memória RAM, "Velocidade da RAM",
   adaptado do `MemoryBench.cs` do ResetExplode, C# gerenciado). Ele só muda de lugar: vira linha de nota em Benchmarks, com histórico.
4. **Estabilidade sem limite de tempo** no processador e na placa de vídeo, com os marcos e o último resultado.
5. **Painel de Configurações** com ambientes, modo e prévia ao vivo. A escolha é salva nas configurações.
6. **Dock e abas** no lugar do menu lateral.
7. **Gaveta de perfil** na Biblioteca.
8. **Capas / Tabela** no FPS esperado.
9. **Catálogo de programas** com as categorias novas e os ícones embutidos. Os IDs do winget são conferidos com
   `winget show`.
10. **Aviso de conta e risco** no Overclock na BIOS.

## Responsivo
Larguras de referência: 1920, 1600 e 1366.
- Os grids de quadros reduzem colunas.
- As colunas laterais ficam mais estreitas.
- O dock esconde os nomes.
- Nenhum texto é cortado sem reticências.

## Decisões do construtor tomadas na revisão
- **Fidelidade dos desenhos:** os desenhos são montados por parâmetros, não um desenho por modelo de peça. O Windows
  dá as quantidades e os tipos:
  - slots e pentes;
  - largura PCIe;
  - M.2 e SATA ocupados;
  - conexões do monitor;
  - marca do processador e da placa (Intel ou AMD, NVIDIA, AMD ou Intel);
  - desktop ou notebook.

  O desenho varia por marca e tipo:
  - cor e adesivo do processador, com Xeon em alumínio e Ryzen e Core com a cor da marca;
  - placa de vídeo com 1, 2 ou 3 ventoinhas pelo tamanho conhecido ou 2 por padrão;
  - memória DDR4 ou DDR5 e SO-DIMM.

  Posições, quantidade de portas SATA e USB e formato da placa são um modelo padrão ATX, igual ao dos mockups.
- **USB no painel traseiro:** mostra quantos dispositivos USB 3 e USB 2 estão em uso, acendendo as portas em ordem. O
  texto ao lado diz "N em uso" e não afirma qual porta física é. Se o Windows não separar 3.0 de 2.0, acende tudo numa
  cor só e mostra só o total.
- **Estabilidade em Benchmarks e em Testes:**
  - em Benchmarks, a Estabilidade do processador e da placa usa o mesmo motor dos testes de estresse de hoje, só que
    sem limite de tempo, e grava o resultado ("42 min sem problema") no histórico de benchmarks;
  - a Estabilidade de memória (12 min) é o mesmo teste completo de Testes > Memória RAM, chamado de lá, e grava no
    mesmo histórico;
  - os níveis com tempo fixo de Testes > Ao vivo continuam como estão.
- **Ícones dos programas:** juntados uma vez, na hora de montar, a partir do Simple Icons (licença CC0), e guardados
  no repositório como recurso embutido. Quem não tiver ícone fica com a letra e a cor do programa. Uso privado (o
  Lucas e 1 ou 2 amigos).
- **Layout "Faixas"** (`docs/design-salvo/faixas/`): guardado para uma futura tela de monitoramento; não é a tela
  Início.

## Fica para o construtor
- A estrutura dos controles e estilos no Avalonia (como implementar tokens por ambiente, quadro, gaveta e dock).
- A ordem das fases e quantas telas por fase.
- Mensagens de "sem dado" e estados vazios em cada tela, seguindo o tom dos modelos.

## Publicação
O Lucas pediu todas as mudanças. Por padrão, só publica quando o rework inteiro estiver pronto e testado. Os commits
continuam indo para a master, um por função *(decisão do construtor)*.
