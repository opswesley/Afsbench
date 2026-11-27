# Ferramentas: o que falta e o que adicionar (27/11/2026)

Análise das 5 abas de Ferramentas (Otimização, Rede, Programas, Drivers, Overclock na BIOS).
- Feita por 4 agentes (3 Sonnet e 1 Haiku, para economizar) e revisada por mim. Os agentes leram o código de cada aba e compararam com as ferramentas conhecidas do mercado e com o ResetExplode.
- Nada foi mudado no código.

Como ler cada sugestão:
- **O quê:** o que a função faz.
- **Por quê:** que problema seu ela resolve.
- **Ganho:** o que melhora de verdade (sem exagero).
- **Esforço:** P (pequeno, horas), M (médio, um dia ou dois), G (grande).
- **Risco:** se mexe no sistema e como desfaz.

## Resumo: por que a aba parece "crua"

Hoje cada aba faz **uma ação e acaba**:
- testa a rede uma vez;
- liga o modo jogo;
- instala um programa;
- vê o driver.

Faltam três coisas que existem no resto do AfsBench:

1. **Histórico e comparação:** os Benchmarks mostram "+4% desde a última", mas a Rede não guarda nenhum teste e a Otimização não mostra se ajudou.
2. **Diagnóstico que aponta o problema:** a Rede não diz qual app come o upload, os Drivers não mostram aparelho com defeito e o Overclock é um texto fixo.
3. **Pensado para quem faz live:** quase nada leva em conta jogo e OBS juntos no mesmo PC, que é o seu caso (com um Xeon que já segura o FPS).

## Os 10 mais importantes (ordem sugerida)

| # | Sugestão | Aba | Esforço | Risco |
|---|---|---|---|---|
| 1 | Ping com upload cheio (OBS enchendo a internet) e nota de A a F | Rede | P | nenhum |
| 2 | Bitrate recomendado para o OBS pelo upload medido | Rede | P | nenhum |
| 3 | Histórico dos testes de rede ("pior que ontem à noite") | Rede | M | nenhum |
| 4 | Perfil "Live + Jogo": prioridade do jogo e do OBS | Otimização | M | baixo |
| 5 | Minha lista de programas: salvar e carregar depois de formatar | Programas | P | nenhum |
| 6 | Aparelhos com problema (ponto amarelo, Code 43, sem driver) | Drivers | M | nenhum |
| 7 | Instalar drivers da cópia de segurança (hoje só copia) | Drivers | P | baixo |
| 8 | Ping até os servidores dos jogos em São Paulo | Rede | M | nenhum |
| 9 | Botão único "Voltar tudo ao normal" e lista legível do que mudou | Otimização | P | nenhum |
| 10 | Não atualizar tal programa + resumo do que foi atualizado | Programas | M | baixo |

---

## 1. Otimização

**O que já tem:**
- **Modo jogo**, que é desfeito sozinho ao fechar o programa, e até se ele travar. Ele faz:
  - plano Alto desempenho;
  - Modo de Jogo do Windows;
  - desliga a gravação do Xbox;
  - otimização de janela;
  - aceleração do mouse;
  - fechar apps em segundo plano.
- Liberar memória em espera.
- Programas que abrem com o Windows.
- HAGS.

### Sugestões

**1.1 Perfil "Live + Jogo" (prioridade do jogo e do OBS)** - prioridade 1
- **O quê:** com o jogo e o OBS (ou TikTok LIVE Studio) abertos:
  - o jogo vai para prioridade Alta;
  - o OBS vai para Acima do normal;
  - opcionalmente, reserva 2 núcleos só para o OBS.
- **Por quê:** no seu Xeon o processador é o gargalo, e o jogo e o OBS brigam por ele. É isso que causa quadros perdidos na live e engasgos no jogo.
- **Ganho:** medível. Melhora o 1% baixo do jogo e diminui "quadros pulados" no OBS. Ganho de poucos por cento, mas justamente onde dói.
- **Esforço:** M.
- **Risco:** baixo. A prioridade some quando o programa fecha, e o modo jogo anota e volta. Nunca usar "Tempo real", que pode travar o PC.
- **Quem já faz:** Process Lasso.

**1.2 "Antes e depois" do modo jogo** - prioridade 1
- **O quê:** ao ligar, mostrar o que mudou de verdade:
  - quantos processos fecharam;
  - quanta RAM liberou;
  - uso de CPU parado antes e depois.
- Opcional: um benchmark curto antes e depois.
- **Por quê:** responde "isso ajuda mesmo?". Se não mudou nada, o programa diz isso com honestidade, que combina com a ideia de comparar o PC com ele mesmo.
- **Esforço:** M. **Risco:** nenhum.

**1.3 Botão único "Voltar tudo ao normal" e lista do que mudou** - prioridade 1
- **O quê:**
  - Uma faixa no topo: "Modo jogo ligado há 12 min, 5 ajustes ativos", com um botão grande para voltar.
  - A lista em português do que foi mudado (hoje isso existe só num arquivo interno).
  - Criar um ponto de restauração do Windows na primeira vez.
- **Por quê:** hoje o estado está espalhado em vários quadros. Uma saída única dá segurança.
- **Esforço:** P. **Risco:** nenhum (é o próprio desfazer).

**1.4 Presets: Leve, Live, Máximo** - prioridade 2
- **O quê:** um clique marca um conjunto de ajustes. O "Live" já inclui o 1.1.
- **Por quê:** hoje você precisa entender cada chave. É o modelo do O&O ShutUp10, que mostra também o risco de cada item.
- **Esforço:** P. **Risco:** baixo.

**1.5 Modo jogo automático ao abrir o jogo ou o OBS** - prioridade 2
- **O quê:** liga sozinho quando um jogo escolhido ou o OBS abre e desliga quando fecha.
- **Por quê:** é fácil esquecer de ligar antes da live. A Biblioteca já tem "Modo jogo ao jogar", mas só vale abrindo o jogo pelo AfsBench.
- **Esforço:** M. **Risco:** baixo (usa o mesmo desfazer).

**1.6 Limpar memória em espera sozinho (estilo ISLC)** - prioridade 2
- **O quê:** limpa só quando a memória livre fica muito baixa (por exemplo, menos de 1 GB), com intervalo mínimo, e só com o modo jogo ligado.
- **Por quê:** com jogo, OBS e navegador nos 24 GB, a memória em espera pode causar engasgo em jogos grandes.
- **Ganho:** real em alguns jogos (mundo aberto), nenhum em outros. Nunca limpar por tempo fixo.
- **Esforço:** P (a função já existe). **Risco:** baixo.

**1.7 Remover da inicialização com cópia, e "Restaurar removidos"** - prioridade 3
- **O quê:** hoje só liga e desliga. O ResetExplode também remove, guarda uma cópia e restaura.
- **Por quê:** limpar programas que você já desinstalou e que ficaram na lista ("o programa não existe mais nesse lugar").
- **Esforço:** P. **Risco:** baixo (com cópia).

**1.8 Limpeza de arquivos temporários e cache de shader, com prévia** - prioridade 3
- **O quê:** mostra quanto espaço ocupa e só apaga depois que você confirma.
- **Por quê:** libera espaço no disco das gravações.
- **Esforço:** P. **Risco:** baixo. Não dá para desfazer, por isso a prévia e a confirmação.

### Não adicionar (placebo ou perigoso)
- **"Ajustes de internet" no registro** (Nagle, TcpAckFrequency, TCP Optimizer): no Windows 10/11 não ajudam e podem piorar.
- **Forçar resolução do timer ("0,5 ms"):** ganho mínimo ou nenhum, gasta mais energia e o Windows 11 muda o comportamento por programa.
- **Desligar serviços** (SysMain, Pesquisa, Defender, Windows Update) e **scripts de "debloat":** são a maior causa de PC quebrado. A regra atual de não mexer está certa.
- **Desligar proteções** (Spectre, isolamento de núcleo, VBS): custo real de segurança e ganho incerto. No máximo, informar.
- **"Limpar RAM" de tempo em tempo e "boosters" de RAM.**
- **Mexer em estacionamento de núcleos, HPET ou bcdedit:** placebo ou instável.
- **Prioridade Tempo real.**

### Melhorias de tela
- Separar por objetivo: **Para jogar**, **Para fazer live** e **Para limpar**, em vez de por tipo de ajuste.
- Uma etiqueta em cada ajuste: "seguro", "pede reiniciar", "ganho pequeno, teste e veja".
- Deixar claro que a lista "Fechar ao ligar" é o que o botão grande vai fechar. Hoje os dois ficam longe.

---

## 2. Rede

**O que já tem:**
- Teste de 25 s com veredito para live: ping, oscilação, perda, download, upload e ping com a internet cheia.
- Teste e troca de DNS com "voltar ao que era".
- Rota até a internet.

**Maior falha:**
- O "ping com a internet cheia" só é medido **durante o download**.
- Na live, quem enche a internet é o **upload** (o OBS mandando o vídeo), e é aí que o ping do jogo explode.
- O teste também nunca mede o ping até um servidor de jogo e não guarda nenhum resultado.

### Sugestões

**2.1 Ping com upload cheio e nota de A a F (bufferbloat)** - prioridade 1
- **O quê:** medir o ping também enquanto envia dados. Mostra três números (parado, baixando, enviando) e uma nota de A a F, como o teste da Waveform.
- **Por quê:** é a causa real de "o jogo fica lagado quando estou ao vivo".
- **Ganho:** é o teste mais importante para quem faz live. Se a nota for ruim, a solução é ligar o SQM/QoS no roteador ou baixar o bitrate.
- **Esforço:** P (a parte de medir com a internet cheia já existe, é só repetir no upload). **Risco:** nenhum.

**2.2 Bitrate recomendado para o OBS** - prioridade 1
- **O quê:** pelo upload medido, mostrar "Seu upload estável: X Mbps. Use até Y kbps no OBS", com uma margem segura (cerca de 70%). Sugere também resolução e FPS da live, e os valores de TikTok, Twitch e YouTube. Não mexe no OBS.
- **Por quê:** transforma um número solto numa ação que você faz.
- **Esforço:** P. **Risco:** nenhum.

**2.3 Histórico dos testes** - prioridade 1
- **O quê:** guardar cada teste (data, ping, oscilação, perda, download, upload, nota). Mostrar "vs última vez" e um gráfico pequeno.
- **Por quê:** é a ideia central do AfsBench (comparar com ele mesmo). Também pega a internet que piora à noite, que é uma prova para reclamar com o provedor.
- **Esforço:** M. **Risco:** nenhum.

**2.4 Ping até os servidores dos jogos (São Paulo)** - prioridade 1
- **O quê:** uma lista de servidores por jogo e região: Valve SP, Riot BR, AWS São Paulo, e Miami para comparar. Faz 20 a 30 pings em cada e mostra ms, oscilação e perda.
- **Por quê:** o ping até o Google não é o ping do jogo. Responde "minha internet é ruim só para esse jogo?".
- **Cuidado:** os endereços mudam com o tempo. Deixar a lista num arquivo fácil de atualizar e permitir adicionar um endereço próprio.
- **Esforço:** M. **Risco:** nenhum.

**2.5 Monitor contínuo (mini PingPlotter)** - prioridade 2
- **O quê:** fica de 5 a 30 min pingando o roteador, o provedor e o jogo. Faz um gráfico e marca a hora de cada queda.
- **Por quê:** o "lag a cada poucos minutos" não aparece num teste de 25 s.
- **Esforço:** M. **Risco:** nenhum.

**2.6 Quem está usando a internet** - prioridade 2
- **O quê:** uma tabela de upload e download por programa, destacando OBS, navegador e atualizadores.
- **Por quê:** "alguma coisa está comendo meu upload" (Windows Update, Steam baixando, OneDrive).
- **Esforço:** G. **Risco:** nenhum (só lê).
- **Quem já faz:** NetLimiter, GlassWire, Monitor de Recursos.

**2.7 Conferir a placa de rede** - prioridade 2
- **O quê:** ler se o cabo negociou 1 Gbps ou só 100 Mbps (cabo ruim é um clássico de upload baixo) e se a economia de energia da placa está ligada. Primeiro só avisar; um botão de corrigir, com volta ao original, fica para depois.
- **Esforço:** M. **Risco:** baixo.

**2.8 Diagnóstico de IPv6 e MTU** - prioridade 3
- **O quê:** só avisar se o IPv6 do provedor estiver quebrado ou se o MTU for baixo. Nunca mudar sozinho.
- **Esforço:** P a M.

**2.9 DNS melhor medido** - prioridade 3
- **O quê:** testar com vários sites, e não só um, e adicionar um botão "limpar cache de DNS".
- **Esforço:** P.

### Não adicionar
- Ajustes de TCP no registro, "botão de reduzir ping" e o mito dos "20% de banda reservados".
- Desligar o IPv6 de vez.
- Mudar o MTU sem diagnóstico.
- Mexer no roteador ou em senhas.
- Prometer "X ms a menos" sem medir.

### Melhorias de tela
- Abaixo do veredito, três sinais: **Cabo/Wi-Fi**, **Upload para live** e **Jogos**, cada um OK, Atenção ou Ruim. Bate o olho e vê onde está o problema.
- Um quadro "orçamento da live" com o bitrate recomendado (2.2).
- Organizar em 3 blocos: **Teste**, **Jogos** e **DNS e rota**. Hoje o DNS e a rota parecem soltos.
- Os quadros mostram "sem leitura" antes do teste, o que parece erro. Trocar por "-" ou "ainda não testado".

---

## 3. Programas

**O que já tem:**
- Catálogo por categoria, marcar e instalar de uma vez.
- Busca no winget.
- Aba Atualizar com atualizar um ou todos.
- Aviso de que o driver de vídeo não vem pelo winget.

### Sugestões

**3.1 Minha lista de programas (salvar e carregar)** - prioridade 1
- **O quê:** salvar os programas instalados ou marcados num arquivo. Depois de formatar, carregar o arquivo marca tudo de novo. Usar o formato do `winget export`, para funcionar com outras ferramentas.
- **Por quê:** você formata PCs e testa peças usadas. É a maior economia de tempo no dia da formatação.
- **Esforço:** P. **Risco:** nenhum.
- **Quem já faz:** UniGetUI (pacotes), `winget export/import`.

**3.2 Não atualizar tal programa + resumo do que mudou** - prioridade 1
- **O quê:**
  - "Não atualizar" por programa, desfeito com um clique.
  - Depois de "atualizar todos", uma lista: atualizado (versão antiga para nova), falhou ou pulado.
  - Um histórico pequeno.
- **Por quê:** evita atualizar o que você mantém de propósito (OBS com plugins, ferramenta de jogo) e mostra o que mudou.
- **Esforço:** M. **Risco:** baixo.

**3.3 Progresso por programa** - prioridade 2
- **O quê:** no lugar de uma linha de status, uma lista: esperando, baixando, ok ou erro, com "tentar de novo" nos que falharam.
- **Esforço:** P.

**3.4 Desinstalar** - prioridade 3
- **O quê:** uma aba "Instalados" com botão de desinstalar e uma lista curta de "lixo de fábrica" que você marca.
- **Esforço:** M. **Risco:** médio. Pedir confirmação, criar ponto de restauração e nunca tocar em componentes do Windows.

### Não adicionar
- Ajustes estilo WinUtil (telemetria, serviços, registro).
- Chocolatey e Scoop: o winget basta.

### Melhorias de tela
- Uma barra fixa embaixo: "3 marcados | Instalar | Limpar".
- Uma descrição curta em português embaixo de cada nome. Hoje só tem o nome.
- No Atualizar, marcar quais atualizar em vez de "todos" às cegas.

---

## 4. Drivers

**O que já tem:**
- Driver de vídeo (instalado vs mais novo, Game Ready ou Studio, baixa conferindo a assinatura e tenta criar ponto de restauração).
- Placa-mãe e BIOS.
- Drivers do Windows Update.
- Cópia de segurança dos drivers.
- Tabela dos drivers principais.

### Sugestões

**4.1 Aparelhos com problema** - prioridade 1
- **O quê:** listar os aparelhos com ponto amarelo ou erro (Code 43, sem driver, não iniciou), com:
  - o motivo em português;
  - o código do aparelho (VEN/DEV) com botão de copiar;
  - "procurar no Windows Update" ou o link do fabricante.
- **Por quê:**
  - Depois de formatar numa placa X99 chinesa, sempre sobra "dispositivo desconhecido" e você não sabe o que falta.
  - Também pega o **Code 43 de placa de vídeo usada**, que tem tudo a ver com testar peças.
- **Esforço:** M. **Risco:** nenhum (só lê).

**4.2 Instalar da cópia de segurança** - prioridade 1
- **O quê:** um botão "Instalar da cópia", que reinstala os drivers que o AfsBench copiou, conferindo a assinatura. Guardar uma pasta por data, em vez de sobrescrever.
- **Por quê:** hoje a cópia é meia função: copia, mas não volta. Voltar é justamente o motivo de copiar.
- **Esforço:** P a M. **Risco:** baixo (ponto de restauração antes).

**4.3 Onde achar o driver certo para X99** - prioridade 2
- **O quê:** uma tabela pequena ligando o código do aparelho à fonte oficial:
  - chipset Intel C610/X99;
  - rede Intel I218/I211 ou Realtek;
  - áudio Realtek;
  - Intel ME;
  - USB 3 ASMedia.
- Aparece junto do 4.1 e só usa sites oficiais.
- **Por quê:** a sua placa não tem página do fabricante (o próprio AfsBench mostra isso).
- **Esforço:** M (montar a lista). **Risco:** baixo.

**4.4 Voltar ao driver de vídeo anterior** - prioridade 2
- **O quê:** antes de instalar um driver novo, guardar o atual. Depois, um botão "Voltar ao anterior".
- **Por quê:** driver novo com problema em jogo ou no OBS.
- **Esforço:** M. **Risco:** baixo.

**4.5 Instalação limpa do driver de vídeo, em passos** - prioridade 2
- **O quê:** um assistente:
  1. ponto de restauração e cópia;
  2. baixar a versão escolhida;
  3. instalar com a opção "instalação limpa" do próprio instalador da NVIDIA.
- Para casos graves, explicar como usar o DDU (que já está em Programas), sem tentar copiar o DDU.
- **Por quê:** trocar de placa usada ou arrumar driver bagunçado.
- **Esforço:** M. **Risco:** médio (tela preta se der errado; o ponto de restauração resolve).

### Não adicionar
- "Atualizar todos os drivers" com pacotes de terceiros (estilo Snappy): driver errado pode impedir o Windows de ligar.
- Driver da NVIDIA modificado ou "enxugado" (estilo NVCleanstall): perde a assinatura e pode quebrar recursos usados na live.
- Reiniciar em modo seguro pelo programa.
- Instalar driver do Windows Update sem mostrar a lista antes: ele pode trocar o seu driver NVIDIA.

### Melhorias de tela
- Uma faixa no topo: "Tudo certo" ou "2 aparelhos com problema" (do 4.1).
- Tabela com filtro: com problema, sem assinatura, mais antigos.
- Juntar cópia, restaurar e voltar driver num quadro **Segurança**.

---

## 5. Overclock na BIOS

**O que já tem:** detecta chipset, placa e processador, mostra o que dá (Sim, Parcial, Não) e os passos na BIOS. No seu PC a tela fica com metade vazia.

### Sugestões

**5.1 Memória: rever o "Não compatível"** - prioridade 1
- **O quê:** hoje mostra "Memória (XMP): Não" para qualquer Xeon. Em placas X99 chinesas, muitas deixam subir a memória além do oficial com as opções certas da BIOS. Mudar para "Parcial: tente 2400, depois 2666 se ficar estável", ligado ao teste de memória.
- **Cuidado:** depende da placa. A frase tem que deixar claro que é tentativa.
- **Esforço:** P.

**5.2 Canais de memória dentro do guia** - prioridade 1
- **O quê:** você tem 3 pentes em 3 canais, e o X99 tem 4. Um 4º pente igual sobe a banda da memória, um ganho real e barato. O Início já avisa isso; repetir dentro do Overclock, onde a pessoa procura "como deixar mais rápido".
- **Esforço:** P.

**5.3 "Meu estado atual" ao lado de cada passo** - prioridade 1
- **O quê:** mostrar o valor de agora: velocidade da memória, clock máximo atingido, temperatura no teste.
- **Por quê:** você vê se a mudança na BIOS pegou, sem ter que adivinhar.
- **Esforço:** P a M (os dados já existem no programa).

**5.4 Guia como checklist** - prioridade 2
- **O quê:**
  - caixinhas de "já fiz";
  - lembrete de salvar o perfil da BIOS;
  - botão "testar agora" depois de cada passo, que abre o teste certo;
  - "o que mudou desde o último teste".
- Ocupa o espaço vazio da tela com algo útil.
- **Esforço:** M.

**5.5 Turbo unlock do Xeon v3 e v4 (só informação)** - prioridade 3
- **O quê:** explicar com honestidade que existe a modificação de BIOS não oficial: funciona no v3, é bem mais limitada no v4 e pode estragar a placa. Só texto com aviso, nunca um botão.
- **Esforço:** P.

### Não adicionar
- Gravar BIOS, aplicar turbo unlock, ou presets de voltagem e BCLK pelo programa. O AfsBench é para testar sem queimar.

---

## 6. Do ResetExplode, ainda não trazido

| Função | Vale trazer? |
|---|---|
| Remover da inicialização com cópia e "Restaurar removidos" | Sim (ver 1.7) |
| Pausar os sensores durante o benchmark de GPU (para não atrapalhar o 1% baixo) | Sim, melhora a precisão do benchmark |
| Gargalo da partida em 1, 3 ou 5 minutos (hoje é janela fixa de 10 s) | Talvez, ganho pequeno |
| Consulta ao site HowManyFPS para o FPS esperado | Baixa prioridade |
| RGB, Arduino e limpeza de USB | Fora, de propósito |

**Para você decidir:**
- As notas de 14/11 dizem para **não** copiar as funções da NVIDIA que mudam limite de energia e clock. Mas os perfis da placa (econômico, equilibrado, parrudo) usam exatamente essas funções, e elas voltam ao padrão ao fechar.
- Parece ter sido uma mudança de decisão depois, mas vale confirmar e atualizar a nota.

## 7. Ideias que juntam as abas

- **Checklist depois de formatar:** um quadro guiado que junta tudo: ponto de restauração, Windows Update, chipset e rede (4.3), driver de vídeo, minha lista de programas (3.1) e drivers da cópia (4.2). Você formata PCs com frequência, e isso amarra Programas e Drivers.
- **Saúde do PC para a live:** um resumo antes de ir ao vivo, com:
  - modo jogo ligado;
  - upload suficiente para o bitrate;
  - nenhum aparelho com problema;
  - espaço no disco das gravações;
  - temperatura parada normal.

## 8. Ideias extras (fora do ResetExplode e das Ferramentas)

Sugeridas em 27/11, ainda não escolhidas. Mais votadas para começar: 9 (barato, usa o que já existe), 5 (combina com a Rede para live) e 1 (vira conteúdo).

**Peças usadas (rende conteúdo para a live também)**
1. **Laudo de peça usada:** teste guiado para placa de vídeo, RAM ou SSD comprados usados. Junta estresse curto, erros, saúde do disco e a nota comparada com a média do modelo. No fim gera um laudo em imagem para mostrar na live ou mandar para quem vendeu.
2. **Teste da memória da placa de vídeo (VRAM):** hoje só a RAM é testada. VRAM com defeito dá artefato e travamento. O OCCT tem um teste assim.
3. **Teste de monitor:** pixel morto, rastro de imagem e confirmar se os Hz são reais (o Windows pode mostrar 75 Hz e o monitor pular quadros). Bom para monitor usado.
4. **Teste de periféricos:** taxa de atualização do mouse, teclas do teclado e drift do analógico do controle.

**Para a live**
5. **Ler o OBS de verdade:** pelo obs-websocket (já vem no OBS), mostrar no AfsBench e no overlay os quadros perdidos da live e o bitrate real, com aviso na hora se começar a perder quadros. Junta com a Rede para live.
6. **Overlay como fonte do OBS:** o overlay aparecer como fonte dentro do OBS, em vez de janela por cima do jogo (pendente desde antes).
7. **Card para postar:** imagem vertical 9:16 com o resultado do benchmark ou teste, pronta para o TikTok (pendente desde antes).
8. **Teste do microfone para live:** medidor de volume e de ruído de fundo antes de entrar ao vivo.

**Comparar o PC com ele mesmo**
9. **Aviso de "hora de limpar o PC":** comparar a temperatura do mesmo teste ao longo dos meses. Se hoje o processador esquenta 8 °C a mais que há 3 meses no mesmo teste, avisar: poeira ou pasta térmica. Usa dados que o programa já guarda.
10. **Lembrete de rodar os benchmarks:** uma vez por mês ou depois de trocar o driver, para o histórico não ter buracos.

**Organização**
11. **Versão nos arquivos exportados:** .afsbench e banco de FPS com a versão do programa, para um arquivo antigo não quebrar quando o formato mudar (pendente desde antes).
12. **Cópia do projeto fora do PC:** repositório privado no GitHub. Hoje, se o disco morrer, o código e o histórico vão junto.
