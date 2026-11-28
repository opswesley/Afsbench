# Plano de ação do AfsBench (27/11/2026)

Tirado da QA geral (`2026-11-27-qa-geral.md`). Riscado = já corrigido. Sem risco = ainda falta.
"Falta conferir no PC" = corrigido no código e nos testes, mas ainda não testado no programa de verdade.

## Resumo
- Feito hoje: os 8 graves da proteção de temperatura, todos os médios e os baixos da Parte 3, e o ícone na barra de tarefas.
- Falta: quase tudo das Partes 1 e 2 (a primeira QA), mais testar no PC o que foi corrigido.

---

## 1. Proteção de temperatura (Parte 3, graves)
- ~~Estabilidade da memória (Benchmarks > Memória) sem proteção de temperatura~~
- ~~Teste da Memória RAM com proteção mais fraca (sensor sumindo, sem conferir antes de começar)~~
- ~~"Proteger a placa de vídeo" marcava sempre a primeira placa da lista~~
- ~~Com duas placas, a proteção podia ler a temperatura da placa errada~~
- ~~Um erro na leitura dos sensores matava a leitura para sempre~~
- ~~Intervalo de leitura longo deixava a proteção lenta (agora vai no máximo até 1 s)~~
- ~~Parar CPU e placa juntas era lento~~
- ~~Parada por temperatura num benchmark de GPU travava os sensores por até 3 s~~
- ~~TjMax absurdo do sensor (ex.: 200 °C) virava o limite (agora usa 85 °C)~~

## 2. Médios (Parte 3)
**Leitura e dados**
- ~~Intel lido como Ryzen no FPS esperado (i7-7700 virava Ryzen 7 7700)~~
- ~~Arquivo corrompido renomeado de novo a cada leitura~~
- ~~Pasta da Steam vazia apagava todos os jogos da Biblioteca~~
- ~~Minecraft Bedrock sumia com o launcher antigo~~
- ~~Aviso falso de monitor (59,94 Hz "aceita 60 Hz", "está em 1 Hz")~~
- ~~Dicas de canais de memória erradas~~
- ~~Saúde do disco: "Vida 100%" sem leitura, SSDs iguais trocando dados, limite de 20% diferente~~
- ~~Erros de hardware "corrigidos" (WHEA informativo) paravam o teste~~
- ~~Intel Arc e Radeon Vega tratadas como vídeo integrado~~
- ~~Jogo abaixo de 20 FPS nunca detectado~~
- ~~Minimizar o jogo por 10 s dividia a partida em duas~~
- ~~Jogo em segundo plano impedia detectar um jogo novo~~
- ~~Travadas de mais de 1 s e segundos muito baixos sumiam do mínimo e do 1% baixo~~
- ~~"LIMITADO PELA CPU" nunca aparecia em placas sem leitura de uso~~

**Telas presas ou erradas**
- ~~DNS: linhas presas em "testando..." e aplicar durante o teste sem aviso~~
- ~~Drivers: Game Ready e Studio misturados, "Lendo a placa-mãe..." para sempre, "Verificar" sem internet derrubava~~
- ~~Rede e Bateria derrubavam o programa sem internet ou com bateria com defeito~~
- ~~Programas: linha presa em "instalando..." depois de Parar~~
- ~~Biblioteca: jogo adicionado sem cartão, capa que falhou nunca mais buscada, overlay ligado se o jogo não abrisse~~
- ~~Placa de vídeo: "Lendo a placa..." para sempre e dados da NVIDIA "sem leitura" a sessão toda~~
- ~~Perfil da placa: erro parcial apagava a anotação de volta~~
- ~~Primeira abertura: aba Placa de vídeo e proteção vazias~~
- ~~Sensor parado: Início, Placa de vídeo e overlay mostravam o último valor como ao vivo~~
- ~~Fechar durante "Ligar modo jogo" deixava ajustes aplicados~~
- ~~Relatório e Biblioteca liam as configurações do disco fora da hora~~

## 3. Baixos (Parte 3)
- ~~Comparar: "igual" ao lado de "+2%"~~
- ~~Configurações: mensagem de erro presa e segundo Esc engolido~~
- ~~Hardware: "Ler de novo" atropelando e pendrive fora da lista~~
- ~~Dois monitores com Hz e nome trocados; tipo "outro" virando "Tela do notebook"~~
- ~~FPS esperado sem internet baixando capas a cada filtro~~
- ~~"-vulkan" não adicionado quando já existia "-force-vulkan"~~
- Hz escolhidos ignorados em jogos Unity e Unreal (não tem jeito confiável, ficou de fora)
- ~~"FIFA_23" virando "Fifa 23"; nome do .exe no lugar do nome da loja~~
- ~~Velocidade de disco em MiB/s mostrada como MB/s (agora igual aos fabricantes)~~
- ~~Memória LPDDR não reconhecida~~
- ~~Disco USB rápido (UASP) aparecendo como "Interno"~~ (falta conferir com um disco de verdade)
- ~~RX 7900 GRE com a ficha da 7900 XTX; Ryzen HX3D de notebook como AM5~~
- ~~Steam: formato antigo do libraryfolders.vdf e chave do registro aberta~~
- ~~Captura de FPS: quadros fora de ordem descartados e lista que nunca limpava~~
- ~~Canceladores nunca fechados; datas no formato regional na cópia de drivers~~

## 4. Outros feitos
- ~~Sem ícone do AfsBench na barra de tarefas~~
- ~~Pasta `publish\AfsBench` gerada de novo com tudo isso~~
- ~~TERCEIROS.md com a lista completa de créditos (28/11)~~

## Decisões (28/11)
- Não fazer as licenças agora: só quando for distribuir.
- Manter o crédito do ResetExplode (reescrever os 33 arquivos não compensa).
- Não refazer o PawnIO nem o LibreHardwareMonitor do zero: o driver precisaria de assinatura paga da Microsoft, e as leituras de sensor levaram anos de testes em centenas de PCs.
- Ordem: corrigir todos os problemas (seções 5 a 9) antes de otimizar o código (seção 10).
- Nova QA de desempenho em PC modesto e de estrutura do código: ver `2026-11-28-qa-desempenho-estrutura.md` e a seção 10 abaixo.

---

## 5. Ainda falta: graves da primeira QA (Parte 1)
- ~~Desligar o "modo jogo" estraga a configuração do mouse (valores devolvidos na ordem errada)~~ (28/11)
- ~~O programa pode fechar sozinho sem registro: falta uma proteção geral contra erros~~ (28/11: erro inesperado vai para o log, aparece um aviso no canto da tela e o programa continua aberto)
  - ~~Ainda falta: os botões que só tratam um tipo de erro (Testes, Programas, Biblioteca, Otimização) mostrarem a mensagem certa na própria tela~~ (28/11)
- ~~Ao fechar, um erro no meio pula o resto da limpeza (e a leitura dos sensores não tem tempo limite)~~ (28/11: cada passo roda sozinho, os que podem travar têm tempo limite, e a DLL da NVIDIA só é liberada depois dos sensores)
- ~~Brecha de segurança: winget e instaladores rodados como administrador de pastas que qualquer programa pode trocar~~ (28/11: winget pela pasta protegida do Windows; drivers e PawnIO numa pasta só de administrador, conferidos lá e apagados ao terminar; certificado cancelado é recusado)
- ~~Limites de temperatura abaixo de 50 °C são subidos para 50 °C sem avisar~~ (28/11: conferido que hoje não acontece, porque não existe tela para escolher o limite. Se um dia ela for criada, ela precisa avisar "o mínimo é 50 °C")

## 6. Ainda falta: médios da primeira QA (Parte 1)
**Rede (DNS)**
(Corrigidos em 28/11; falta conferir no programa de verdade)
- ~~Troca de DNS que falha no meio deixa placas com DNS diferentes~~ (as já trocadas voltam como estavam)
- ~~"Voltar ao original" para na primeira placa com erro~~ (tenta todas; a anotação fica se alguma falhar)
- ~~Backup do DNS pode corromper se faltar energia~~
- ~~netsh travado congela a tela para sempre~~ (desiste em 15 s)
- ~~"Ruim, perde pacotes" quando só um servidor bloqueia ping~~

**Otimização**
(Corrigidos em 28/11; falta conferir no programa de verdade)
- ~~Item que não desfaz apaga a anotação mesmo assim~~ (o que não voltou continua anotado; desligar de novo tenta outra vez)
- ~~"Fechar apps em segundo plano" fecha programas de outra pasta ou de outro usuário~~
- ~~"Atualizar" durante o modo jogo libera os outros botões~~
- ~~HAGS ausente aparece como "desligado"~~ (agora "Padrão do Windows"; anotação danificada não é apagada)
- ~~Valor do registro que não é número é apagado ao desfazer~~ (volta com o tipo original)

**Jogos**
(Corrigidos em 28/11; falta conferir no programa de verdade)
- ~~Desmarcar todas as opções do perfil deixa mudanças antigas no Windows~~
- ~~Com dois jogos abertos, fechar o primeiro volta o plano de energia~~ (volta só quando o último fecha)
- ~~Programas auxiliares (OBS) fechados mesmo se já estavam abertos antes~~ (só fecha o que o AfsBench abriu)
- ~~Partidas longas deixam o programa cada vez mais pesado~~ (a tela recalcula de tempos em tempos; o salvo é exato)
- ~~Leitura da NVIDIA atrasa a contagem de quadros~~ (conferido: o FPS não saía errado, cada quadro tem a hora certa; mesmo assim a leitura saiu da trava)
- ~~Cada tecla apertada lê o arquivo de configurações do disco~~
- ~~Captura de FPS do Windows pode ficar ligada depois de um travamento~~ (fecha em erro e ao sair; fechado à força, a próxima abertura derruba a que sobrou)
- ~~Erro na captura de FPS desliga a captura sem avisar~~ (tenta voltar 3 vezes; senão avisa na tela de Jogos)
- ~~Clique duplo em JOGAR abre o jogo duas vezes~~
- ~~Busca do processo pode pegar um auxiliar do launcher~~

**Testes e Benchmarks**
(Corrigidos em 28/11; falta conferir no programa de verdade)
- ~~Com pouca RAM livre, o teste de memória dá "0 erros" sem testar nada~~ (agora sai como erro, com o aviso de fechar programas)
- ~~Benchmarks não conferem a temperatura antes de começar~~ (agora conferem, como o estresse; e a parada por calor no fim da última passada não sai mais como "Concluído")
- ~~Driver de vídeo reiniciando no meio do teste de GPU: 100% de um núcleo ou nota 0~~ (agora para com a explicação)
- ~~Parar num benchmark de GPU congela a janela por até 3 s~~
- ~~Acentos quebrados nas mensagens de erro do teste de GPU~~
- ~~Notebook com duas placas: o benchmark ignora a placa escolhida~~ (usa a mesma placa que a proteção vigia)
- ~~Fechar o programa pode travar 5 s esperando o benchmark~~ (a janela some na hora; a gravação continua por trás)
- ~~Testes de estabilidade de GPU longos enchem a memória~~ (tempos de quadro em memória fixa)

**Dados e arquivos**
(Corrigidos em 28/11; falta conferir no programa de verdade)
- ~~Antivírus segurando as configurações faz o programa apagar as suas configurações~~ (espera até ~1 s; se continuar preso, não salva por cima)
- ~~Salvamento seguro pode deixar o arquivo vazio se faltar energia~~ (grava no disco antes de trocar o arquivo)
- ~~.afsbench importado mantém os números de série~~
- ~~Textos de .afsbench importado não são limpos; campo vazio pode travar~~

**USB e Drivers**
(Corrigidos em 28/11; falta conferir no programa de verdade)
- ~~Alguns erros ao ler USB derrubam o programa~~ (qualquer erro só pula aquele aviso)
- ~~"Ponto de restauração criado" mesmo quando o Windows não criou~~ (confere o número do ponto antes e depois)
- ~~Cancelar no winget mata o instalador no meio; winget sem tempo limite~~ (Parar encerra só o winget, o instalador termina; 3 min nas consultas, 30 min nas instalações)
- ~~Busca de driver NVIDIA/AMD pode esperar 30 minutos~~ (desiste em 30 s)
- ~~Windows Update sem conferir download e sem cancelar~~ (só instala o que baixou; Parar vale até o fim do download, a instalação nunca é cortada)
- ~~Cancelar a cópia de drivers não para o pnputil~~ (para e apaga a cópia pela metade)

**Licenças: adiado, só quando for distribuir** (decidido em 28/11)
- ~~Lista de créditos incompleta no TERCEIROS.md~~ (completada em 28/11: faltavam Vortice, HidSharp, DiskInfoToolkit, SkiaSharp, ANGLE e outros)
- Crédito do ResetExplode fica: 33 arquivos têm código adaptado dele, e a licença MIT pede o aviso
- PawnIO continua indo junto no pacote e instalando sozinho por enquanto
- Ao distribuir (ex.: GitHub):
  - tirar o instalador do PawnIO do pacote e baixar do site oficial na instalação (assim não há obrigação da GPL)
  - levar o TERCEIROS.md e os textos das licenças numa pasta `licencas/` no pacote
  - escolher a licença do AfsBench (sugestão: MIT) e escrever um README

## 7. Ainda falta: menores da primeira QA (Parte 1)
(Todos corrigidos em 28/11; falta conferir no programa de verdade)
- ~~Consultas ao Windows sem tempo limite~~ (15 s em todas; e de quebra: a correção do "disco USB rápido como Interno" nunca funcionou, a consulta tinha o endereço errado. Corrigida e conferida no PC: o disco 3 aparece como USB)
- ~~Capas aceitam qualquer arquivo como imagem~~ (só JPEG, PNG ou WebP)
- ~~Scripts: medir-desempenho.ps1 sem administrador falha; publicar.ps1 apaga a versão antiga antes de compilar~~ (avisa para abrir como administrador; compila numa pasta nova e só depois troca)
- ~~Log cresce sem limite e grava no disco a cada linha~~ (arquivo aberto, grava a cada 2 s, máximo 10 MB por dia)
- ~~Teste de velocidade da memória não para ao fechar~~
- ~~Sensores montam a tela mesmo com a aba escondida~~ (mínimo e máximo continuam anotados)
- ~~Duas exportações no mesmo minuto se sobrescrevem~~ (a segunda ganha " (2)")
- ~~Atalhos de jogos com nomes parecidos se sobrescrevem~~
- ~~Nomes como "CON" ou "NUL" quebram a importação do banco de FPS~~
- ~~PawnIO "instalado" mesmo parado~~ (mostra "instalado, mas parado")
- ~~Sensor que não abre na partida nunca tenta de novo~~ (tenta de novo em 30 s, até 3 vezes)
- ~~Datas nos nomes de arquivo no formato regional~~
- ~~Velocidade da memória pede 2 GB sem ver a RAM livre~~ (encolhe para caber; com pouca RAM, avisa)

## 8. Ainda falta: testes e organização
- ~~Testes que faltam: processo de GPU, captura de FPS, PawnIO, driver reiniciando, fechamento, sensor absurdo, RAM baixa, arquivo importado malfeito~~ (28/11; o de sensor absurdo achou um bug: NaN, 0 ou 255 enganavam a proteção de temperatura. Corrigido.)
- ~~Uns 15 testes que às vezes falham com o PC ocupado~~ (folgas de tempo maiores, sem perder o que conferem)
- Sem cópia do git fora do PC (se o disco morrer, perde tudo): Lucas decidiu ver depois (28/11)
- ~~Branches antigas e cópias de trabalho~~ (28/11: apagadas com a confirmação do Lucas; todas já estavam na master. Sobrou só a pasta vazia `D:\Afsbench-wt`, que pode ser apagada à mão)
- ~~Sem README; .gitignore não ignora logs~~ (README.md e CLAUDE.md criados)

## 9. Ainda falta: visual e experiência (Parte 2)
(Feitos em 28/11 e conferidos em prints de 1366 nos testes; falta conferir no programa de verdade. Não mexido: a "barra cinza com bolinha" em Benchmarks é a alavanca do soquete desenhada de propósito na arte da CPU. "Não existe mais nesse lugar" em Otimização: o caminho dos programas foi reforçado, mas no seu PC precisa conferir.)
**Navegação**
- ~~Dock sem nomes em janela 1366~~
- ~~Três chaves de overlay em lugares diferentes sem explicar a diferença~~
- ~~Memória RAM não diz que a medição de velocidade foi para Benchmarks~~
- ~~Tema claro/escuro só dentro do pincel~~
- ~~Relatórios só no ícone de arquivo sem nome~~
- ~~Lista de momentos de gargalo e resumo da última partida sumiram de Jogos > Agora~~
- ~~"Saúde do PC" virou só uma etiqueta sem dizer onde clicar~~

**Por tela**
- ~~Início: buraco escuro no gráfico logo ao abrir~~
- ~~Testes > Ao vivo: descrições cortadas com "..."~~
- ~~Memória RAM: "sem leitura" antes de começar parece erro; "ainda vai rodar" repetido 15 vezes~~
- ~~Benchmarks: "Rodar todos" e "Rodar os 3 testes de nota" confusos; barra cinza solta; X de apagar colado na nota~~
- ~~Jogos > Agora: cortes em 1366; "Gravação salva" sem ter gravado~~
- ~~Jogos > Overlay: "Velocidade manual" ativa com "Automático"; galeria de 30 modelos empurra o resto~~
- ~~Jogos > Histórico: campo de anotação pesado; X colado no 1% baixo~~
- ~~Jogos > Biblioteca: capas quebradas; "Overlay ao jogar" parece ser do jogo selecionado~~
- ~~Otimização: todos os programas como "não existe mais nesse lugar"; "Ligar modo jogo" longe da lista~~

**Pendentes antigos**
- ~~Anel fino e texto descendo ao focar a busca~~
- ~~Texto de exemplo fraco no tema claro~~
- ~~Campo "De onde veio" com a borda antiga~~
- ~~Impressão do relatório com o azul antigo~~

## 10. Ainda falta: desempenho e estrutura (QA de 28/11)
Detalhes em `2026-11-28-qa-desempenho-estrutura.md`.

(28/11: feitos os itens riscados; pacote caiu de ~339 MB para ~181 MB. Modo leve: chave em Ajustes > Geral, desligado por padrão.)

**Rápido e sem risco**
- ~~Tirar os 105 MB de arquivos de depuração do pacote~~
- ~~Remover o histórico de 600 leituras guardado sem uso~~
- ~~Completar o .gitignore e limpar cópias de trabalho e branches (com confirmação)~~
- ~~Tirar a cópia do ResetExplode do git (deixar só link e crédito)~~ (28/11: conferido que não sobrou nada útil; crédito e licença MIT ficam no TERCEIROS.md)

**PC fraco**
- ~~Overlay redesenhando 30 vezes por segundo por causa da ventoinha animada~~
- ~~Brilho com desfoque nos números do overlay~~
- ~~"Modo leve" (sem efeitos) nas Configurações e no overlay~~
- ~~Aba Sensores trabalhando mesmo escondida~~
- ~~Biblioteca desenhando todas as capas com sombra; capas presas na memória~~
- ~~Sensores lidos a cada 1 s mesmo minimizado~~
- ~~Início e mapa da máquina fazendo leituras pesadas a cada 30 s~~
- ~~Captura de FPS com 64 MB reservados o tempo todo~~
- ~~Busca pesada de processos ao abrir um jogo~~
- ~~Overlay consultando a janela do jogo e pedindo "fique por cima" a cada atualização~~

**Abrir mais rápido**
- ~~Tudo começa ao mesmo tempo ao abrir~~
- ~~Histórico de jogos lido de 2 a 4 vezes na abertura~~

**Organização do código**
- ~~Peça única para rodar programas externos (resolve vários "sem tempo limite")~~
- ~~Peça única para operações nas telas (resolve telas presas e botões que derrubam)~~
- ~~JSON sempre pelo salvamento seguro~~
- ~~Dividir App.axaml.cs e BenchmarksViewModel~~
- Nomes do código em inglês, textos da tela num lugar só (não feito de propósito: mexeria em centenas de arquivos sem ganho que se sinta)
- ~~Regras de estilo (.editorconfig) e organização da pasta docs~~

## 11. Conferir no PC (só você consegue)
- Os testes de temperatura param certo (Memória RAM, estabilidade da memória, PC inteiro)
- A proteção marca a placa de vídeo certa
- As telas de Drivers, Rede, Bateria, Biblioteca e Placa de vídeo sem internet
- Detecção de jogo leve (abaixo de 20 FPS) e jogo minimizado
- Itens da Parte 2 marcados "conferir no PC": programas da inicialização, capas quebradas, barra solta no Benchmarks
