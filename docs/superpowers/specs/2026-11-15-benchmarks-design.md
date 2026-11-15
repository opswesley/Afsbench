# AfsBench - Benchmarks (fase 4): desenho

Aprovado pelo Lucas em 15/11/2026 ("pode fazer"), a partir da proposta abaixo. Itens marcados *(decisão do construtor)*
foram decididos sem ele e podem ser revistos.

## Por que
O Lucas quer **comparar o próprio PC com ele mesmo ao longo do tempo**: ver se melhorou ou piorou depois de uma
mudança (pasta térmica, driver, XMP, peça nova, PC "ficando lento"). Não é para comparar com outros PCs nem com
notas da internet.

## Objetivos
- Cinco testes com nota repetível, sempre na mesma configuração: CPU estilo Cinebench (multi e single), "CPU de jogo",
  cena de jogo na GPU, ray tracing na GPU e disco.
- Cada nota sai de **aquecimento + 3 passadas**, vale a **mediana**, com a **variação** entre passadas; abaixo de 3%
  ganha o selo "confiável".
- **Comparação com a vez anterior** do mesmo teste na mesma configuração, em palavras simples: "+8% melhor que em 12/11"
  (verde), "-5% pior" (vermelho), ou "igual" quando a diferença está dentro do ruído (até 3%, ou até a variação
  medida, o que for maior).
- **Anotação** em cada resultado ("troquei a pasta térmica", "driver novo"), editável depois, como nas gravações.
- **Histórico** por teste com gráfico (pontos marcados pela anotação).
- Temperatura máxima da peça durante o teste aparece junto da nota (pasta térmica nova = mesma nota com menos grau).
- Benchmarks entram no relatório HTML.

## Não-objetivos
- Ranking contra outros PCs, notas de referência da internet, "estimativas".
- Testes longos de estresse (isso é a aba Testes ao vivo).
- Overclock, mudar clock ou energia.

## Anti-objetivos
- Benchmark sem guarda de temperatura (a mesma do estresse: para na hora se passar do limite ou se a leitura sumir).
- Nota que muda sozinha entre versões sem aviso (se o teste mudar, o id do teste muda e o histórico antigo fica separado).
- Arquivos temporários fora da pasta do AfsBench; DLL nativa carregada de fora da pasta do programa.

## Restrições
- RTX 5060 do Lucas: nada de "extremo" longo. Testes de GPU com passadas de 30 s, preset fixo. Se a placa estiver
  marcada como protegida nas configurações, os testes de GPU ficam bloqueados (igual ao estresse).
- Nenhum benchmark roda sem o Lucas na frente do PC (regra do projeto); o construtor só roda versões minúsculas de
  fumaça (1 s, resolução baixa) para ver se o código sobe.
- Interface em PT-BR simples, sem travessão.

## Abordagens consideradas
1. **Portar os motores do ResetExplode (MIT) e montar a base própria do AfsBench** (escolhida): os motores já existem e
   foram medidos em placas reais; o que falta é o que o Lucas pediu (mediana de 3, comparação, anotação, guarda).
2. Escrever motores do zero: muito mais trabalho, mesmo resultado para o objetivo dele.
3. Usar programas externos (Cinebench, 3DMark) e ler o resultado: dependência de terceiros, licença, e não roda dentro
   da guarda de segurança.

## Como fica
- **Núcleo** (`AfsBench.Core/Benchmarks`):
  - `BenchmarkRunner`: aquecimento, 3 passadas, mediana, variação, selo "confiável"; recebe as leituras dos sensores
    (`Feed`) e passa pelo `SafetyGuard` com os mesmos limites do estresse; parada por segurança cancela o motor e o
    resultado sai como "Parado por segurança", sem nota. Sem leitura de sensor por 4 s também para.
  - `BenchmarkStore`: um JSON por resultado em `%LocalAppData%\AfsBench\benchmarks`, anotação editável, apagar.
  - `BenchmarkComparison`: anterior do mesmo teste+configuração, % e veredito (melhor/pior/igual).
  - Motores de CPU (C# puro): render estilo Cinebench (path tracer, sementes fixas) e simulação de jogo (30 mil unidades).
- **Windows** (`AfsBench.Windows/Benchmarks`): disco (sem cache do Windows, arquivo de teste na pasta do AfsBench na
  unidade escolhida... *(decisão do construtor: na unidade do sistema, em %LocalAppData%\AfsBench\bench-disco, apagado no
  fim)*), cena de jogo em DirectX 11 e ray tracing em DirectX 12 (DXR 1.1). Janela própria para os testes de GPU.
- **Tela** (aba "Benchmarks" no grupo TESTES): lista dos testes com a última nota, a comparação e o botão RODAR;
  durante o teste, passada atual, progresso e temperatura; no fim, nota, selo, comparação e campo de anotação;
  histórico com gráfico.
- **Relatório**: seção de benchmarks com a última nota de cada teste e a comparação.

## Configurações fixas *(decisão do construtor)*
| Teste | Configuração | Nota |
|---|---|---|
| CPU render multi | todas as threads, 30 s por passada | amostras/s ÷ 10.000 |
| CPU render single | 1 thread, 30 s por passada | amostras/s ÷ 10.000 |
| CPU de jogo | 30 mil unidades, 30 s por passada | FPS da simulação |
| GPU cena de jogo | 1080p, 30 s por passada | FPS médio × 10 |
| GPU ray tracing | 1080p, preset Alto, 30 s por passada | FPS médio × 10 |
| Disco | arquivo de 1 GB, sequencial e 4K | MB/s e IOPS, nota combinada |

Aquecimento: 10 s (CPU e GPU), sem aquecimento no disco.

## Fica para o construtor
Nomes de arquivos e classes, layout fino da aba, textos de ajuda ("?"), número exato de pontos no gráfico.
