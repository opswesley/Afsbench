# QA completa do AfsBench (27/11/2026)

Feita só lendo o código, sem mudar nada. A compilação e os 1143 testes passam (nenhuma falha; 1 ficou de fora porque precisa de administrador).
Os dois problemas mais graves foram confirmados abrindo o arquivo.

O que ninguém leu a fundo: as telas Estimativa, Comparar, Configurações, Rede e Placa de vídeo; as fórmulas de nota dos benchmarks; o guia de overclock; e a conferência das telas visuais (.axaml).

## Graves (corrigir primeiro)

1. **A proteção de temperatura da CPU aceita um limite absurdo** ([ThermalLimits.cs:20](../../src/AfsBench.Core/Testing/ThermalLimits.cs))
   - A temperatura máxima da CPU é calculada assim: temperatura do núcleo mais "quanto falta para o máximo".
   - Se esse sensor falhar e disser, por exemplo, 200 °C, o limite vira 185 °C e o teste nunca para por calor.
   - Falta recusar valores fora de uma faixa normal (uns 70 a 115 °C) e usar o padrão de 85 °C nesse caso.
   - O mesmo cálculo é usado na aba Jogos (GameTracker.cs:382).
   - Os limites que você escolhe abaixo de 50 °C são subidos para 50 °C sem aviso.
2. **Desligar o "modo jogo" estraga a configuração do mouse** ([MoreTweaks.cs:100](../../src/AfsBench.Windows/Optimization/MoreTweaks.cs))
   - Quando você desmarca a aceleração do mouse e depois desliga o modo jogo, o programa devolve os 3 valores do mouse ao Windows na ordem errada.
   - O Windows aceita {limite1, limite2, aceleração}, mas o programa manda {velocidade, limite1, limite2}.
   - O Windows grava essa ordem errada como a configuração de verdade, então o "desfazer" deixa o mouse pior do que estava.
3. **O programa pode fechar sozinho sem deixar nenhum registro**
   - Não existe uma proteção geral contra erros inesperados.
   - Vários botões só tratam um tipo de erro:
     - Iniciar teste de estresse (TestsViewModel.cs:366)
     - Instalar programa pelo winget (AppsViewModel.cs:483, 517, 533, 556, 582)
     - Atualizar a Biblioteca (LibraryViewModel.cs:183)
     - Otimização (OptimizationViewModel.cs:177, 201)
4. **Ao fechar o programa, um erro no meio pula o resto da limpeza** (App.axaml.cs:703-741)
   - Os passos são: desfazer a otimização, voltar o perfil da placa, voltar o plano de energia, parar as cargas e os sensores. Se um der erro, os seguintes não rodam.
   - A leitura dos sensores não tem tempo limite (App.axaml.cs:737). Se ela travar, o programa não fecha e você não consegue abrir de novo.
   - A DLL da NVIDIA é liberada antes de os sensores pararem.
5. **Brecha de segurança: o programa roda como administrador um arquivo que qualquer programa pode trocar**
   - O winget é chamado de uma pasta do usuário que qualquer programa sem administrador consegue alterar (Winget.cs:111, PawnIoInstaller.cs:66).
   - O instalador de driver baixado fica numa pasta assim (DriverUpdates.cs:355-382). A assinatura é conferida, mas o arquivo ainda pode ser trocado entre a conferência e a execução.
   - A conferência da assinatura não checa se o certificado foi revogado (AuthenticodeVerifier.cs:15).
   - O instalador do PawnIO incluído no pacote tem o mesmo problema (PawnIoInstaller.cs:32-44).

## Médios

### Rede (DNS)
- Se a troca de DNS falhar no meio, algumas placas de rede ficam com o DNS novo e outras com o antigo (DnsSwitcher.cs:71-83).
- O "voltar ao original" para na primeira placa que der erro e não restaura as outras (DnsSwitcher.cs:104-133).
- O arquivo de backup do DNS original pode ficar corrompido se faltar energia na gravação, e aí o DNS original se perde (DnsSwitcher.cs:155-165).
- Se o comando do Windows (netsh) travar, a tela fica congelada para sempre, porque o tempo limite nunca chega a contar (DnsSwitcher.cs:181-187).
- O veredito "Ruim, perde pacotes" aparece se só um dos dois servidores de teste bloquear o ping, mesmo com a internet perfeita (NetworkTest.cs:197, 208).

### Otimização
- Se um item não conseguir ser desfeito, a anotação do que foi mudado é apagada mesmo assim, e o programa nunca tenta de novo (Optimization.cs:165).
- "Fechar apps em segundo plano" fecha qualquer programa com o mesmo nome, até de outra pasta ou de outro usuário do PC (BackgroundApps.cs:87-97).
- Clicar em "Atualizar" enquanto o modo jogo está sendo ligado libera os outros botões, e dá para rodar duas coisas ao mesmo tempo (OptimizationViewModel.cs:139-159).
- O HAGS ausente aparece como "desligado", mas no Windows 11 ele pode estar ligado por padrão (HagsSetting.cs:23). O backup do HAGS é apagado mesmo se não der para ler.
- Um valor do registro que não é do tipo número é tratado como "não existia" e é apagado ao desfazer (Tweaks.cs:70-98).

### Jogos
- Se você desmarcar todas as opções do perfil de abertura de um jogo, as mudanças gravadas antes no Windows ficam para sempre (GameLauncher.cs:51).
- Com dois jogos abertos, fechar o primeiro volta o plano de energia enquanto o segundo ainda roda (GameLauncher.cs:112-146).
- Programas auxiliares marcados para fechar junto com o jogo (o OBS, por exemplo) são fechados mesmo se você já tinha aberto antes (GameLauncher.cs:204-214).
- Em partidas longas o programa fica cada vez mais pesado (FpsAccumulator.cs:93-125):
  - A cada segundo ele recalcula o FPS da partida inteira desde o começo.
  - Em 5 horas a 144 FPS são milhões de quadros por segundo de conta.
  - Isso pode fazer perder quadros e mostrar FPS mais baixo do que o real.
- As leituras da NVIDIA acontecem dentro da mesma trava da contagem de quadros, então uma leitura lenta atrasa a contagem (GameTracker.cs:171-177, 375-384).
- Cada tecla que você aperta no PC, até jogando, faz o AfsBench ler o arquivo de configurações do disco (GamesViewModel.cs:303-310).
- Se o programa travar, a captura de FPS do Windows pode continuar ligada ocupando memória até você abrir o AfsBench de novo (EtwFrameSource.cs:16, 55).
- Um erro na captura de FPS desliga a captura de vez e não avisa nada (EtwFrameSource.cs:64-68).
- Clique duplo em JOGAR abre o jogo duas vezes (LibraryViewModel.cs:215-236).
- A busca do processo do jogo pode pegar um programa auxiliar do launcher, que fecha logo e encerra a observação antes da hora (GameLauncher.cs:226).

### Testes e Benchmarks
- Com pouca RAM livre (uns 4 GB ou menos), o teste de memória termina como "Concluído, 0 erros" sem ter testado nada (CpuRamStress.cs:222-235).
- Os benchmarks não conferem a temperatura antes de começar, como os testes de estresse conferem (BenchmarkRunner.cs:70-93). Uma parada por calor depois da última passada é ignorada.
- Se o driver de vídeo reiniciar no meio de um teste de GPU (aquela tela que pisca), o programa fica rodando sem parar usando 100% de um núcleo, ou dá nota 0 sem explicar (GpuScene.cs:492, GpuBurn.cs:279, GpuRaytrace.cs:441-446).
- Apertar Parar num benchmark de GPU congela a janela por até 3 segundos (GpuChild.cs:117-146).
- Mensagens de erro do teste de GPU podem aparecer com acentos quebrados (GpuChild.cs:108-111).
- Num notebook com duas placas, a placa escolhida é ignorada no benchmark: ele sempre usa a de mais memória (GpuChild.cs:35).
- Ao fechar o programa, a janela pode ficar até 5 s travada esperando o benchmark (BenchmarksViewModel.cs:1050-1074).
- Os quadros de testes de estabilidade de GPU muito longos vão enchendo a memória sem limite (SessionStats.cs:41, 54).

### Dados e arquivos
- Se o antivírus estiver segurando o arquivo de configurações bem na hora de abrir, o programa usa o padrão e, ao salvar, apaga suas configurações de verdade: nomes de jogos, lista de ignorados etc. (SettingsStore.cs:7-9, JsonFileStore.cs:37-40).
- O salvamento seguro usa sempre o mesmo nome de arquivo temporário e não força a gravação no disco antes de trocar, então faltar energia pode deixar o arquivo vazio (JsonFileStore.cs:48-55).
- Arquivos .afsbench importados mantêm os números de série; eles só são removidos na exportação (ResultBundle.cs:94-101, 186-216).
- Vários textos de um .afsbench importado não são limpos, e um campo vazio pode travar a importação ou a tela de comparar (ResultBundle.cs:137-171).

### Avisos de USB
- Alguns erros do Windows ao ler os dispositivos USB derrubam o programa inteiro (DeviceWatcher.cs:46, 52-89).

### Drivers
- "Ponto de restauração criado" aparece mesmo quando o Windows não criou nenhum. Ele só cria um a cada 24 horas (DriverUpdates.cs:407-415).
- Cancelar uma instalação pelo winget mata também o instalador no meio, o que pode deixar o programa meio instalado (Winget.cs:282-287). O winget também não tem tempo limite.
- A busca de driver da NVIDIA ou da AMD pode ficar até 30 minutos esperando se o site não responder (DriverUpdates.cs:69).
- A instalação pelo Windows Update não confere se o download deu certo e não pode ser cancelada (DriverUpdates.cs:476-499).
- Cancelar a cópia de drivers não para o pnputil (DriverUpdates.cs:513-516).

### Licenças (importante se for distribuir)
- O pacote publicado leva o instalador do PawnIO (licença GPL) e usa o LibreHardwareMonitor (licença MPL), mas não leva os textos dessas licenças.
- O TERCEIROS.md com os créditos não vai junto no pacote (publicar.ps1).
- O AfsBench não tem licença própria nem um README.

## Menores
- O log cresce sem limite durante o dia e grava no disco a cada linha (FileLogger.cs:27-35).
- O teste de velocidade da memória não para quando você fecha o programa (MemoryViewModel.cs:370).
- Os sensores continuam montando a tela mesmo com a aba escondida (SensorsViewModel.cs:131-151).
- Duas exportações com o mesmo nome no mesmo minuto: uma sobrescreve a outra (ResultBundle.cs:62-72).
- Atalhos de jogos com nomes parecidos se sobrescrevem (GameLauncher.cs:255).
- Nomes como "CON" ou "NUL" num banco de FPS importado quebram a importação no meio (FpsDatabase.cs:37-52).
- Algumas consultas ao Windows não têm tempo limite e podem travar se o Windows estiver com problema (DeviceWatcher.cs:98, DriverUpdates.cs:96, 148, BatteryInfo.cs:22, ChipsetProbe.cs:13, DisplayCollector.cs:104, DriveMap.cs:52-73).
- A tela diz que o driver PawnIO está "instalado" mesmo quando ele está parado (LhmSensorProvider.cs:38-42).
- Se o sensor não abrir na partida, o programa fica sem sensores e não tenta de novo (LhmSensorProvider.cs:35).
- As capas de jogo aceitam qualquer arquivo baixado como imagem (GameCovers.cs:152-171).
- Datas nos nomes de arquivo usam o formato regional do Windows, o que pode quebrar a ordem em outros idiomas.
- O teste de velocidade da memória pede 2 GB sem ver se tem RAM livre (MemorySpeed.cs:74-77).
- Os scripts:
  - medir-desempenho.ps1 falha se não for aberto como administrador.
  - publicar.ps1 apaga a versão antiga antes de compilar a nova. Se a compilação falhar, fica sem nenhuma versão.

## Testes
- Os testes cobrem bem o geral, mas nenhum cobre:
  - o processo separado do teste de GPU;
  - a captura de FPS;
  - a instalação do PawnIO;
  - o driver de vídeo reiniciando;
  - o fechamento do programa;
  - sensor com valor absurdo;
  - RAM baixa;
  - arquivo importado malfeito.
- Uns 15 testes dependem do relógio ou da velocidade do PC e podem falhar às vezes se o PC estiver ocupado (ex.: LhmSensorProviderTests.cs:55-74, CpuEngineTests.cs:11-26, MonitoringEngineTests.cs:137).

## Organização do projeto
- **Sem cópia fora do PC:** o git só existe neste disco. Se o disco morrer, o histórico vai junto.
- **Branches antigas:** fase1-fundacao, fase3-otimizacao, fase4-benchmarks e fase6-extras já estão todas dentro da master e podem ser apagadas.
- **Arquivos faltando:** não há README explicando como compilar e publicar, e o .gitignore não ignora arquivos de log.

## O que está bem feito
- Os 1143 testes passando.
- O carregamento seguro da DLL da NVIDIA.
- Os sensores filtram valor inválido (NaN) antes de chegar na proteção.
- O processo separado de GPU morre se o programa principal cair.
- O overlay não rouba o foco do jogo.
- Não há nenhum "—" nas telas.
- Não há arquivos .exe nem .dll salvos no git.

## Melhorias recomendadas
1. **Proteção de temperatura mais esperta:** recusar valores absurdos e parar o teste se o sensor ficar "congelado" sem mudar sob carga.
2. **Proteção geral contra erros:** se algo der errado, o programa grava no log, mostra um aviso e desfaz o que mudou no sistema, em vez de sumir.
3. **Fechamento à prova de falha:** cada passo protegido sozinho e com tempo limite.
4. **Gravação segura de todos os arquivos de estado** (DNS, HAGS, otimização, configurações), para que faltar energia não apague nada.
5. **Pacote completo para distribuir:** licenças, TERCEIROS.md e um README.
