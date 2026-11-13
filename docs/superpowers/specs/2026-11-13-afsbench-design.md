# AfsBench — Documento de design

> Nome provisório: **AfsBench** (segue a linha AfsClip / Afs-Edit do canal "afslucas"). Pode mudar.
> Data: 13/11/2026 · Estado: rascunho para aprovação

## 1. Intenção (o porquê)

Programa de Windows **só do Lucas**, usado principalmente em **lives testando as próprias peças** (Xeons/X99, Ryzens, GT 710, GTX 1050 Ti, RX 580, RX 5500 XT, RTX 5060...). O público gosta de ver a peça "torrando", mas **as peças são do Lucas e o canal é pequeno: nada pode queimar**. O programa precisa:

- reconhecer a máquina que está ligada (a configuração muda com frequência);
- rodar testes automáticos com um clique e cortar sozinho antes de qualquer risco;
- mostrar tudo numa tela grande e bonita, fácil de ler na live;
- ser **leve e fluido** — é uma ferramenta de desempenho, não pode ela mesma pesar ou engasgar;
- ter identidade própria (visual do canal, roxo/preto), escrito do zero.

O programa é independente: funciona sozinho, sem depender de nenhum programa de transmissão.

## 2. Objetivos, não-objetivos e anti-objetivos

**Objetivos**
- Análise completa do hardware sob demanda (botão "Analisar"), com detecção de troca de peça.
- Monitoramento em tempo real fluido e de baixo custo.
- Testes de estresse (CPU, GPU, RAM) em sequências automáticas com limites seguros que se adaptam ao hardware.
- Tela de live grande e dramática ("torrando com segurança").
- Benchmarks próprios com histórico e comparação entre peças.
- Perfis de otimização **temporários e reversíveis** (ex.: "GPU fraca" para a GT 710).
- Banco próprio de FPS medido nas lives + estimativas externas marcadas como estimativa.
- Toda a interface em português do Brasil (termos técnicos como FPS, GPU, VRAM, Clock ficam em inglês).

**Não-objetivos (não serão feitos agora)**
- Overlay por cima de jogos (fica para versão futura).
- **Nenhuma** integração com OBS ou TikTok LIVE Studio — não há interesse no momento.
- RGB, overclock, instalação de drivers, ferramentas Maker/COM.
- Windows 7 e Linux (Linux é possibilidade futura; a arquitetura não deve fechar essa porta).

**Anti-objetivos (fracasso mesmo que "funcione")**
- Danificar qualquer peça, ou um teste que continue rodando sem leitura de temperatura.
- Programa pesado, lento para abrir ou com interface engasgando (o problema visto no ResetExplode).
- Inventar leitura de sensor; apresentar estimativa como medição.
- Mudar o Windows de forma permanente ou difícil de desfazer; desligar Defender/UAC/Windows Update.
- Ficar parecido com ResetExplode ou IQON (visual ou organização). O código do ResetExplode **não** será usado nem consultado como base — só a lista de funções serve de inspiração.

## 3. Restrições

- Windows 10 e 11, 64 bits.
- Executa **sempre como administrador** (necessário para temperatura de CPU, sensores da placa-mãe etc.).
- Tudo local: nenhum dado sai da máquina, exceto consultas explícitas de estimativa de FPS feitas pelo usuário.
- Metas de desempenho (medidas antes de declarar pronto):
  - abrir em < 1 s mostrando a última configuração salva;
  - < 1% de CPU só monitorando (referência: Ryzen 5 5500);
  - ~150 MB de RAM em uso normal;
  - leitura de sensores fora da thread da interface; interface nunca trava durante testes;
  - o programa não pode tirar desempenho perceptível da peça sendo testada.

## 4. Abordagens consideradas

| Abordagem | Prós | Contras |
|---|---|---|
| **C# + Avalonia** ✅ | Renderização por GPU (Skia), animações lisas, fácil de estilizar, telas reaproveitáveis no Linux | Um pouco menos madura que WPF; testes DirectX em janela própria |
| C# + WPF | Madura, encaixe direto com DirectX | Só Windows; estilização avançada dá mais trabalho; animações pesadas engasgam se mal feitas |
| Rust (+ egui ou similar) | Muito leve | Não existe biblioteca de sensores equivalente à LibreHardwareMonitor; reescrever leitura por fabricante = meses e resultado pior |

**Escolha: C# (.NET 10 LTS) + Avalonia.** Decisão do Claude, com o Lucas delegando ("deixo 100% pra ti"). Leveza vem do desenho (frequência de leitura, atualizar só o que muda, nada bloqueando a interface), não da linguagem.

## 5. Decisões já tomadas

- **Análise de hardware** só ao clicar "Analisar". Ao abrir, mostra a última configuração salva e faz uma verificação rápida (impressão digital das peças); se algo mudou, avisa e oferece analisar.
- **O que a análise lê:** Windows (versão/build), placa-mãe (fabricante, modelo, chipset, BIOS), CPU (modelo, núcleos/threads, clocks, cache, instruções), cada pente de RAM (tamanho, velocidade, fabricante, part number, slot), todos os discos (modelo, tipo, interface, capacidade, SMART, temperatura, horas ligado), GPU(s) (modelo, VRAM, driver, clocks, PCIe), ventoinhas e voltagens quando a placa expõe, monitor(es) (fabricante, modelo, resolução, taxa de atualização atual e máxima suportada, em qual GPU/saída está ligado, HDR e faixa de VRR quando o monitor informa). Leitura ausente aparece como "sem leitura", nunca inventada.
- **Peças protegidas:** o usuário marca uma peça (ex.: a RTX 5060) como protegida; o programa a reconhece pelo identificador de hardware e bloqueia testes pesados nela (ou roda com limites bem baixos), mostrando "Modo protegido" na tela.
- **Limites seguros adaptativos:** o corte usa o limite que o próprio hardware informa (TjMax da CPU, temperatura de redução/desligamento da GPU) menos uma margem de folga; o usuário pode baixar, nunca subir acima do limite do hardware. Sem limite conhecido → padrão conservador + aviso. **Se o sensor de temperatura sumir durante um teste, o teste para.**
- **Tela de live:** números grandes, medidores cujas cores sobem em direção ao *corte do programa* (o "vermelho" é a zona de corte, não a zona de dano), etapa atual, tempo restante, avisos, controles iniciar/pausar/parar.
- **Estatísticas de cada sessão** (teste de estresse, benchmark ou jogo): FPS mínimo, médio e máximo, 1% low e 0,1% low; para cada sensor relevante (temperatura de CPU/GPU/hotspot, uso, clock, consumo, VRAM, RAM) o mínimo, médio e máximo registrados. Aparecem ao vivo na tela durante a sessão e completos no relatório final. FPS só aparece onde há FPS de verdade (teste de GPU e jogos); nunca é inventado.
- **Cálculo de gargalo — sem IA.** Regras fixas aplicadas sobre os dados medidos na sessão, cada conclusão mostrando a evidência que a sustenta:
  - GPU com uso alto e constante (~95%+) → limitado pela GPU;
  - GPU com folga enquanto um núcleo da CPU (a thread principal do jogo) está no talo → limitado pela CPU;
  - VRAM perto do total junto com quedas de 1% low → limitado pela VRAM;
  - RAM do sistema perto do total → limitado pela RAM;
  - temperatura no limite e clock caindo → limitação térmica;
  - FPS "grudado" num valor fixo (60, 144...) com CPU e GPU folgadas → limite de FPS / V-Sync; se o valor bate com a taxa do monitor, diz isso;
  - FPS bem acima da taxa do monitor (ex.: 140 FPS num monitor de 60 Hz) → aviso de que o monitor só mostra 60 quadros por segundo; a GPU tem sobra que o monitor não aproveita;
  - monitor rodando abaixo da taxa máxima que suporta (ex.: configurado em 60 Hz mas aceita 75) → aviso com a sugestão;
  - nada disso claro → "inconclusivo", sem chute.
- **Sequências automáticas:** preparação → verificação de temperatura inicial → aquecimento → execução → resfriamento → relatório. Perfis rápido / padrão / longo / personalizado.
- **Perfis de otimização:** prontos ("Live", "GPU fraca", "Máximo desempenho") e personalizados. Cada mudança grava o valor original antes de aplicar; botão "Restaurar tudo"; se o PC travar/reiniciar com perfil ativo, ao abrir o programa oferece restaurar. Nunca toca em proteções de segurança. Fica numa área separada dos testes, com confirmação.
- **FPS em jogos:** banco próprio local alimentado pelas medições das lives (hardware + jogo + configuração + FPS médio + 1% low) e um módulo separado de estimativas externas (consulta só quando pedido, cache local, respeita regras do site, sempre rotulado "estimativa"; se o site mudar, só esse módulo quebra).
- **Visual:** identidade do canal, roxo e preto, tema escuro e claro. Telas de exemplo serão mostradas para escolha antes de construir a interface.
- **Desenvolvimento local**, git local, nada publicado.

## 6. Ordem de entrega (proposta)

1. **Fundação:** janela, navegação, tema, configurações, logs, análise de hardware, monitoramento em tempo real.
2. **Testes de estresse + tela de live:** CPU, GPU, RAM, limites adaptativos, peças protegidas, sequências automáticas, estatísticas da sessão (FPS mín/méd/máx, 1% low no teste de GPU; temperaturas e sensores mín/méd/máx), relatório.
3. **Perfis de otimização** reversíveis.
4. **Benchmarks** próprios com histórico e comparação.
5. **Jogos:** medição de FPS (mín/méd/máx, 1% e 0,1% low) sem injeção, cálculo de gargalo por regras, banco próprio, estimativas externas.
6. **Futuro:** overlay em jogos, Linux.

## 7. Esboço de arquitetura

- **Núcleo** (sem interface): provedores de sensores atrás de uma abstração (LibreHardwareMonitor como principal; WMI/SMBIOS para inventário; NVML/APIs do fabricante quando acrescentam algo), motor de monitoramento com intervalo configurável e histórico em buffer limitado, motor de testes, guarda de segurança (independente do teste, tem poder de parar qualquer teste), perfis de otimização com diário de mudanças, relatórios.
- **Testes de GPU** em janela DirectX própria (processo/janela separada da interface).
- **Interface** Avalonia, MVVM, atualizando só os valores que mudam.
- **Dados:** SQLite local para histórico, benchmarks e banco de FPS; configurações em JSON validado.
- **Distribuição:** pasta portátil autocontida (sem exigir instalar .NET); bibliotecas nativas carregadas só da pasta do programa, nunca de pastas temporárias ou do PATH.
- **Testes automáticos** com sensores simulados para a lógica de segurança; validação real na máquina do Lucas.

## 8. Fica a critério do construtor

- Cargas exatas dos testes de estresse e benchmarks (desde que repetíveis e documentadas).
- Valores exatos das margens de segurança e padrões conservadores (documentar a escolha).
- Lista exata de ajustes de cada perfil de otimização pronto (cada ajuste explicado na tela).
- Biblioteca de gráficos/medidores e de DirectX.
- Formato do relatório (HTML para compartilhar + JSON).

## 9. Em aberto

- Nome final do programa.
- Visual: escolher entre telas de exemplo antes da fase de interface.
