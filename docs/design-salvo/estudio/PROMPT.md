# Modelo visual "Estúdio"

Escolhido pelo Lucas em 21/11/2026 para usar em outro projeto (não no AfsBench).
Nesta pasta:
- `estudio.html`: a página de exemplo, abre em qualquer navegador e é a referência exata;
- `estudio.png`: a imagem dela (1200 x 640);
- este arquivo: o prompt para recriar.

Para usar: copie a pasta para o outro projeto e mande o prompt abaixo junto com o `estudio.html` e o `estudio.png`.

---

## Prompt

Recrie a interface no estilo "Estúdio" descrito abaixo, idêntico à referência `estudio.html` / `estudio.png` em anexo. Troque só o conteúdo (nomes, números e itens de menu) pelo do meu projeto; mantenha cores, fonte, medidas, cantos, ícones e espaçamentos.

**Sensação:** limpa e calma, com cara de app nativo do Windows 11. Muito espaço em branco, poucas bordas e cor só onde tem significado.

**Estrutura da janela**
- Fundo da janela cinza-azulado claro (`#eef1f6`).
- À esquerda, um menu de 196 px **sem fundo próprio** (usa o fundo da janela), com padding 18 px vertical e 12 px horizontal.
- O conteúdo fica num **cartão branco grande** (`#ffffff`) que ocupa o resto da janela, com margem de 10 px em cima, embaixo e à direita (0 à esquerda), cantos de 14 px e padding de 26 px por 30 px. Itens empilhados com 18 px de espaço.

**Menu lateral**
- Logo no topo: quadrado azul de 26 px, cantos de 8 px, com um ícone de "pulso" (linha de batimento) branco dentro, e o nome do app em 16 px, peso 700. Padding 4 px 10 px 18 px.
- Itens com ícone de 18 px + nome, 11 px entre eles. Padding 9 px por 12 px, cantos de 8 px, texto `#4a5468` peso 500, 3 px entre itens.
- Item ativo: fundo branco, texto `#141a26`, sombra bem leve (`0 1px 2px` com preto azulado a 8%) e o ícone em azul cobalto. Ao passar o mouse, fundo `#e6eaf1`.
- No pé do menu (empurrado para baixo), dois botões quadrados de 34 px, cantos de 8 px, fundo `#e3e8f0`, só com ícone: um sol para o tema claro ou escuro e um documento com seta para baixo para exportar ou baixar.

**Tipografia**
- Uma família só: **Onest** (Google Fonts, licença OFL), pesos 400, 500, 600 e 700.
- Base 13,5 px com altura de linha 1,45.
- Título da página: 26 px, peso 700, altura 1,15, com uma linha de apoio embaixo em `#6b7488`.
- Números grandes: 30 px, peso 600, algarismos tabulares.
- Rótulos de cartão: peso 500 em `#4a5468`, com ícone de 18 px antes.
- Sem caixa alta, sem rótulos em versalete, sem fonte monoespaçada.

**Cores (tokens)**
| Nome | Hex | Uso |
|---|---|---|
| fundo | `#eef1f6` | janela, botão secundário |
| superficie | `#ffffff` | cartão de conteúdo |
| tinta | `#141a26` | texto principal |
| tinta-2 | `#4a5468` | menu, títulos de bloco |
| tinta-3 | `#6b7488` | texto de apoio |
| linha | `#e3e8f0` | bordas dos blocos |
| destaque | `#2f5bff` | azul cobalto: botão principal, ícone do item ativo, série 1 do gráfico |
| quente | `#e8590c` | laranja: série 2 do gráfico |
| ok | fundo `#e9f8ef`, texto `#13653a` | faixa de estado "tudo certo" |

Versão escura (mesma estrutura): fundo `#0f131a`, superfície `#171c25`, tinta `#eef1f6`, tinta-2 `#a9b2c3`, tinta-3 `#7d879a`, linha `#262d3a`, destaque `#5b7cff`, ok fundo `#11291c` e texto `#5fd394`.

**Componentes**
- **Faixa de estado:** logo abaixo do título, uma frase curta dizendo como as coisas estão, com ícone de "check" à esquerda. Fundo verde-claro, texto verde-escuro, padding 10 px por 14 px, cantos de 10 px, peso 500. Para aviso, usar âmbar; para problema, vermelho, na mesma forma.
- **Blocos de informação:** grade de 3 colunas iguais, 14 px de espaço. Cada bloco tem borda de 1 px `#e3e8f0` (sem sombra), cantos de 12 px e padding de 14 px por 16 px. Dentro: rótulo com ícone, número grande, uma linha pequena de apoio e, quando fizer sentido, um gráfico de linha fininho (2 px) de 40 px de altura, sem eixos.
- **Botões:** altura de uns 40 px, padding 10 px por 16 px, cantos de 9 px, peso 600, ícone de 18 px antes do texto. Principal: fundo azul cobalto e texto branco. Secundário: fundo `#eef1f6` e texto escuro. Sem borda e sem gradiente.

**Ícones**
- Estilo **Lucide** (lucide.dev): traço de 1,8, pontas e cantos arredondados, 24x24 desenhados em 18 px.
- Usados na referência: house, cpu, thermometer, gauge, gamepad, library, wrench, activity (logo), sun, file-down, check, play, gpu (placa).

**Textos**
- Frases curtas e diretas, em português, na voz de quem usa.
- O botão diz exatamente o que acontece ("Fazer um teste rápido", não "Iniciar").
- Sem travessão: usar dois-pontos ou vírgula.

**Evitar**
- Gradientes decorativos e sombras pesadas.
- Todos os elementos com o mesmo canto.
- Rótulos em caixa alta acima de títulos.
- Textos ligados por ponto do meio ("A · B · C").
- Seta "→" nos botões.
