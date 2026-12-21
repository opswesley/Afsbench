# Plano das próximas versões (0.0.4 em diante)

Anotado em 21/12/2026. **Nada disto foi feito ainda.** É o que combinamos de fazer depois de publicar a 0.0.3 beta.

Regras que valem para tudo abaixo:
- Nada pode quebrar o PC do Lucas nem o de quem usa. Tudo que mexe no Windows é testado com os "falsos" nos testes, nunca no PC principal.
- Tudo que o programa muda precisa **voltar sozinho** ao desligar o modo, e o que não puder voltar precisa **avisar antes**.
- A IA ajuda a explicar e a validar, **mas quem decide o que fecha ou para são as regras do programa**. A IA nunca fecha nada.

---

## 1. Reorganizar as Configurações (Ajustes)

> **Feito no código em 21/12/2026 (commit local, ainda não enviado nem testado pelo Lucas).**

Hoje a aba **Geral** virou depósito e a **IA** ficou grande demais dentro dela.

| Aba nova | O que vai nela |
|---|---|
| **Aparência** | Modo, Ambiente, Suas cores, Skin e o **Modo leve** (que hoje está em Geral) |
| **IA** (nova) | Liga/desliga, provedor, chave, "Como pegar a chave", luz de conectado, barrinha de limite, contador, Avançado (modelo e limite por dia) |
| **Testes** | Proteção de temperatura, Componentes protegidos (que hoje está na aba "Avisos") e Leitura dos sensores |
| **Teclas** | Como está |
| **Geral** | Atualizações e avisos de pendrive e HD externo |

Também: tirar o seletor de **Tema** repetido da aba Geral, e acabar com a aba "Avisos" (ela só tinha uma opção, com nome enganoso).
É mudança só de lugar, sem mexer na lógica. Depois: refazer os prints do README e ajustar os testes da tela.

---

## 2. Modo RAM: mostrar que está carregando

> **Feito no código em 21/12/2026 (commit local, ainda não enviado ao GitHub nem testado pelo Lucas):** barra de carregamento e texto da etapa ao ligar e desligar ("Fechando programas (3 de 8): chrome", "Parando serviços...", "Devolvendo serviços...").

**Problema:** ao ligar ou desligar o Modo RAM a tela parece travar, e só resta esperar. Os botões ficam desligados, mas não aparece nada dizendo o que está acontecendo.

**Como fazer:**
- Barra de carregamento (a mesma usada na IA) enquanto liga ou desliga.
- Texto com a etapa de verdade, por exemplo: "Fechando os programas (3 de 8)...", "Fechando o Explorer...", "Parando serviços (2 de 6)...", "Devolvendo os serviços...", "Conferindo se voltou tudo...".
- Ao terminar, um resumo do que foi feito: quantos programas fechou, quantos serviços parou, **quanta memória liberou**, e avisos (o que não quis fechar).
- O progresso vem da própria rotina do Modo RAM, que já trabalha por etapas, e não de um relógio inventado.

---

## 2b. Bug no Modo RAM: o programa continua na lista depois de "Deixar aberto"

> **Consertado no código em 21/12/2026 (commit local, ainda não enviado nem testado pelo Lucas):** a caixa se atualiza ao adicionar e ao remover.

**O que acontece (relato do Lucas):** ele faz a análise (Prévia), escolhe na caixa "Escolher da prévia" um programa que não quer que feche (exemplo: Spotify) e confirma. O programa aparece corretamente na lista "Deixar aberto". Mas, ao abrir a caixa de novo, **o mesmo programa continua lá** para adicionar. Acontece com qualquer programa, não só o Spotify.

**Causa provável (lida no código, ainda não consertada):** a caixa usa a lista `RunningNames`, montada na hora da prévia. Quando se adiciona uma exceção, o programa entra em `Exceptions`, mas a caixa **não é refeita**, e nem na refeita há filtro que tire o que já está em `Exceptions`.

**Correção prevista:**
- A caixa nunca mostra o que já está na lista "Deixar aberto".
- Ao adicionar (ou remover) uma exceção, a caixa se atualiza na hora; ao remover, o programa volta a aparecer nela.
- Teste: adicionar um programa, abrir a caixa e conferir que ele não aparece; remover e conferir que volta.
- É uma correção pequena e independente: pode ir já numa 0.0.3 corrigida, sem esperar o resto do Modo RAM.

---

## 3. Modo RAM e "Liberar agora": ganhar mais memória, com segurança

> **Feito em parte em 21/12/2026 (local):** análise item por item com a memória de cada um, limpeza da memória em espera ao ligar, mostrador "RAM livre: de X para Y" e aviso vermelho dos serviços que não voltaram. **Falta:** pesquisar e classificar mais serviços (o grupo "só volta reiniciando" hoje só aparece quando um serviço realmente falha ao religar; nenhum serviço da lista atual foi marcado como "não volta", porque não achei nenhum que não volte) e mais itens a parar, conferidos um por um.

**Problema:** muitas vezes libera só 1 GB, às vezes menos, às vezes 3 GB, sem ajudar muito.

**O que já se sabe sobre isso (para a conversa ser honesta):**
- Os serviços que o modo para hoje (Busca do Windows, telemetria, Xbox, impressão e outros) quase não usam memória. O ganho de verdade vem de **programas pesados abertos** (navegadores, launchers, chat) e da **memória em espera**.
- Se o PC já está enxuto, 1 a 3 GB pode ser o que existe para liberar. O modo não consegue "criar" memória.
- Hoje, ao desligar, o modo **não reabre** os programas que fechou (isso já foi corrigido: reabrir tudo travava o PC e dava erro). Só o Explorer e os serviços voltam. Isso **não pode mudar**.

**O que o Lucas quer:**
1. Um botão **Analisar** que mostre **tudo** que pode ser fechado ou parado, cada item com **quanta memória usa**, e o total que dá para liberar.
2. Separar a lista em dois grupos:
   - **Verde:** fecha e volta sozinho ao desligar (serviços que o programa consegue religar).
   - **Vermelho (aviso):** serviços ou programas que **podem ser parados mas não voltam sozinhos**; só funcionam de novo **depois de reiniciar o PC**. Cada um citado pelo nome, com o motivo, **antes** de ligar, e só entra se a pessoa marcar de propósito.
3. **Só entra na lista o que dá para parar de verdade.** Nada de chutar: item que não dá para parar com segurança fica de fora ou aparece como "protegido".
4. Ao desligar o modo, voltar tudo que dá para voltar. O que não volta fica anotado e aparece na tela até reiniciar.

**Ideias técnicas (a validar antes de fazer):**
- Classificar cada serviço e programa da lista: "para e religa sem problema", "para e só volta reiniciando", "não mexer". Isso exige conferir um por um, com pesquisa na web e testes com os falsos.
- Mostrar a memória de cada item (já existe a leitura dos programas que mais pesam).
- Liberar a **memória em espera** no começo e no fim (já existe em "Liberar agora").
- Enxugar a memória dos programas em segundo plano (o Windows devolve o que for preciso depois). É seguro, mas o ganho é pequeno e dura pouco.
- A IA entra para **explicar** cada item em português e **validar** se a classificação faz sentido; a decisão final é sempre das regras.
- Guardar no diário do modo o que foi feito, para que, se o PC cair no meio, a próxima abertura do AfsBench desfaça o que for preciso.

**Cuidados:** testar só com os falsos e em PC de teste (nunca no PC principal). Nenhum serviço de segurança, de áudio da live, de acesso remoto ou de driver entra na lista.

---

## 4. Validar o catálogo de FPS esperado com a internet

> **Pesquisa feita em 21/12/2026:** veja `docs/notas/2026-12-21-validacao-fps.md`. Nada foi alterado no catálogo, porque só havia uma fonte medida (são necessárias duas que concordem).

- Jogos novos e pesados em placas antigas: o Lucas viu relatos de uma **GTX 1060 rodando o GTA 6** (porte não oficial) e de uma configuração **Xeon com memória DDR3 rodando bem**, até com RTX 5060 e 32 GB.
- Conferir se as estimativas do programa para placas antigas (1060 e parecidas) batem com **relatos reais** e com os requisitos oficiais, jogo por jogo, anotando a fonte de cada número.
- Isso é trabalho de manutenção do catálogo (pesquisa feita à parte e depois colocada na tabela), **não** uma consulta que o programa faz sozinho na internet.
- Sobre "outras coisas do faraó": era brincadeira do Lucas, para dizer "coisas muito antigas rodando". Ou seja, vale conferir também **hardware bem antigo** (placas e processadores de muitos anos atrás) com os jogos novos.

---

## 5. Outras pendências que já existem

- Publicar a **0.0.3 beta** no GitHub (zip e texto prontos em `publish`).
- Itens menores do `docs/QA.md` que ficaram de fora de propósito (decisões de produto).
- Botão/aviso do limite da IA: conferir a barrinha na tela do programa de verdade.
- 5 overlays escondidos que ainda precisam de ajuste (`geforcelarga`, `nascer`, `fumaca`, `polaroide`, `pilulas`) e 16 overlays técnicos ainda sem teste na janela real.
- Possível troca de nome do programa (o Lucas avisa quando decidir).
- Versão em inglês do README e do programa.

---

## Estimativa de trabalho (rascunho de 21/12/2026)

São estimativas do esforço de programar e conferir, **sem contar** o tempo do Lucas para testar no PC dele e a cota de uso do Claude (que costuma ser o limite de verdade). Servem só de guia.

| Item | Esforço estimado |
|---|---|
| 2b. Bug da caixa "Escolher da prévia" | pequeno: cerca de meia hora |
| 2. Aviso de "carregando" no Modo RAM | pequeno a médio: cerca de 1 hora |
| 1. Reorganizar as Configurações + prints | médio: 1 a 2 horas |
| 3. Lógica nova do Modo RAM (análise completa, lista vermelha) | **o maior**: de 1 a 2 dias de trabalho, por causa da pesquisa de cada serviço e programa, dos testes com os falsos e da conferência com o Lucas |
| 4. Conferir o catálogo de FPS na web | médio: depende de quantos jogos; cerca de 2 a 4 horas |

Ordem sugerida: 2b, 2, 3, 1, 4. O Modo RAM (itens 2b, 2 e 3) pode virar a **0.0.4**, e a reorganização e o catálogo a **0.0.5**.
