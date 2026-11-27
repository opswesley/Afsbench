# QA visual e de experiência do AfsBench (27/11/2026)

Como foi feito:
- Todas as telas foram desenhadas sem abrir o programa (teste ConferenciaFinalTests com AFSBENCH_SAVEART=1, imagens em `.superpowers/sdd/2026-11-22-rework-visual/art/final/`), com dados de teste, em 1920, 1600 e 1366.
- Comparei com a versão de antes do visual novo (commit e33a81f): o que cada tela mostrava antes e o que mostra agora.
- Nada foi mudado no código.
- Itens marcados **(conferir no PC)** podem ser só efeito dos dados de teste.

## 1. Teclas de gravar e de mostrar o overlay (o que você notou)

**Onde estavam antes:** em Jogos > Agora, embaixo do botão Gravar, aparecia "ou aperte Insert no jogo". Logo abaixo havia a linha **TECLAS** com dois botões:
- "Mostrar ou esconder o overlay: Scroll Lock"
- "Gravar benchmark: Insert"

Era só clicar e apertar a tecla nova.

**Onde estão agora:** em Configurações > aba Teclas. O botão de Configurações é o **pincel** no fim do dock, sem nome.

Problemas:
- **O pincel não parece "Configurações"** (quem procura, procura uma engrenagem), e o ícone de relatório ao lado também não tem nome. Só dá para saber passando o mouse.
- **Em Jogos > Agora só sobrou "ou Insert no jogo"**, em letra pequena e apagada, ao lado do Gravar. A tecla do overlay não aparece na tela Agora.
- O único aviso de onde trocar é uma frase pequena em Jogos > Overlay ("Troque em Configurações, no pincel do dock").
- Os botões de trocar tecla sumiram de Jogos (ChangeCaptureKey e ChangeOverlayKey só existem no painel de Configurações).

Sugestão:
- Voltar com um quadro **Teclas** em Jogos > Agora e em Jogos > Overlay, com as duas teclas como botões clicáveis (o painel de Configurações pode continuar tendo também).
- Na hora de gravar, mostrar a tecla grande ("Aperte Insert para parar").
- Trocar o pincel por uma engrenagem e mostrar o nome dos dois botões do fim do dock.

## 2. Navegação e lugares difíceis de achar

- **Em janela menor (1366), o dock perde todos os nomes:** só ficam ícones (casa, chip, termômetro, velocímetro, controle, chave, pincel, arquivo). Os nomes só aparecem com a janela larga.
- **Três chaves de overlay em lugares diferentes, sem explicar a diferença:**
  - Jogos > Agora: "Mostrar, modelo 3"
  - Jogos > Overlay: "Mostrar overlay na tela"
  - Jogos > Biblioteca: "Overlay ao jogar"
  - Dá para achar que estão quebradas, porque ligar uma não liga a outra.
- **Medir a velocidade da memória (antes era MEDIR em Memória RAM) foi para Benchmarks > Memória**, mas a tela Memória RAM não diz isso. O código antigo do botão ainda existe sem uso (MemoryViewModel).
- **Trocar tema claro/escuro saiu do menu lateral** e agora fica só dentro do pincel.
- **Relatórios** (completo e de jogos) só existem no ícone de arquivo do dock, sem nome. O botão RELATÓRIO da aba Jogos saiu.

## 3. Coisas que existiam e sumiram da tela

- **Jogos > Agora:**
  - A lista de momentos de gargalo da partida ("processador segurou de X a Y") saiu. Agora só aparece o aviso do momento.
  - A linha de resumo da última partida também saiu.
- **Início:** o quadro "Saúde do PC" com a lista de avisos virou só uma etiqueta "Vale dar uma olhada" no topo. Não fica claro onde clicar para ver o que é.
- **Atividade recente** e o resumo ao vivo de CPU/GPU no menu: saíram por decisão sua (anotado em rework-visual-conferir.md), então não é problema.

## 4. Problemas visuais por tela

**Início**
- Os quadros de processador e placa de vídeo têm uma área grande vazia onde fica o gráfico. Logo depois de abrir, sem histórico, fica um buraco escuro (no desenho aparecem só 2 ou 3 pontinhos).

**Testes > Ao vivo**
- As descrições da lista de testes ficam cortadas com "..." ("Grava e confere padrões na RA...", "Placa de vídeo no máximo, inte...").
- A diferença entre Rápido, Padrão, Longo e Extremo só se entende lendo os nomes cortados.

**Testes > Memória RAM**
- Antes de começar, "Falta" e "Velocidade da conferência" mostram **"sem leitura"** em itálico, que parece erro de sensor. Melhor "ainda não começou" ou "-".
- A grade de 5 padrões x passadas repete "ainda vai rodar" 15 vezes. Fica pesado de ler.

**Benchmarks**
- Há dois botões parecidos: **"Rodar todos"** no topo e **"Rodar os 3 testes de nota"** no quadro da peça. Não fica claro o que cada um roda.
- Embaixo do desenho do processador aparece uma barra cinza com uma bolinha, que parece um controle solto **(conferir no PC)**.
- No histórico, o X de apagar fica colado ao lado da nota. É fácil clicar sem querer (pelo menos existe Desfazer).

**Jogos > Agora**
- Em 1366 a tela precisa de rolagem: os quadros de FPS e o painel "Ajustes deste jogo" ficam cortados embaixo ("a partir da próxima vez que o jogo abri..." cortado).
- "Gravação salva" aparece ao lado do botão Gravar mesmo sem ter gravado agora (no desenho de teste) **(conferir no PC)**.

**Jogos > Overlay**
- O controle "Velocidade manual" das ventoinhas aparece e pode ser mexido mesmo com "Automático" escolhido. Deveria ficar apagado.
- A galeria de 30 modelos ocupa a página toda e empurra o resto. Um filtro de "Só favoritos" existe, mas fica no canto.

**Jogos > Histórico**
- O campo de anotação ocupa quase a linha inteira com o mesmo exemplo repetido em todas ("ex.: meu preset ultra"). Fica visualmente muito pesado.
- O X de apagar gravação fica colado no número do 1% baixo.

**Jogos > Biblioteca**
- Jogos sem capa mostram um quadradinho vermelho no meio do cartão (Fortnite, Minecraft, Valorant) ou uma letra grande ("H"). Parece imagem quebrada **(conferir no PC)**.
- "Overlay ao jogar" e "Modo jogo ao jogar" ficam no topo e valem para todos os jogos, mas parecem ser do jogo selecionado.

**Ferramentas > Otimização**
- Em "Abrem com o Windows", **todos** os programas aparecem como "O programa não existe mais nesse lugar". Se acontecer no seu PC também, é bug e assusta **(conferir no PC)**.
- "Ligar modo jogo" e a lista "Fechar ao ligar" com Atualizar ficam longe um do outro. Não fica claro que a lista é o que vai fechar quando clicar no botão grande.

## 5. Pendentes já anotados antes e ainda abertos
(de docs/rework-visual-conferir.md)
- Busca da Biblioteca e do FPS esperado: ao focar, aparece um anel fino e o texto desce um pouco.
- Texto de exemplo fraco nos campos no tema claro (Outro DNS, Extras).
- Campo "De onde veio" na Biblioteca com a borda antiga.
- Na impressão do relatório, o destaque ainda é o azul antigo.

## 6. O que está bom
- Visual consistente entre as telas, com números grandes e fáceis de ler em live.
- O aviso de gargalo em Jogos > Agora explica o que fazer, não só o problema.
- Testes > Ao vivo mostra o limite de temperatura e a barra de distância até ele. Muito claro.
- Benchmarks com a evolução da nota ("+4% desde a última") e "confiável", bom para comparar o PC com ele mesmo.
- Histórico de partidas com o gargalo de cada uma.
- Nenhum texto cortado sem reticências nem controle fora da área (o próprio teste confere isso).

## 7. Prioridade sugerida
1. Voltar com as teclas em Jogos (Agora e Overlay) e dar nome aos botões do fim do dock (engrenagem no lugar do pincel).
2. Explicar ou juntar as três chaves de overlay.
3. Conferir no PC os itens marcados (programas da inicialização "não existe mais", capas quebradas, barra solta no Benchmarks).
4. Ajustes de texto: "sem leitura" antes de começar, descrições cortadas dos testes, os dois botões de rodar tudo.
5. Layout em 1366: Agora sem cortes e nomes no dock.
