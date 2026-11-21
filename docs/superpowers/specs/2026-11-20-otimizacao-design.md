# AfsBench - Otimização reversível (fase 3): desenho curto

Lucas pediu "monta aí, mas faz com cuidado" (20/11/2026) sem detalhar o problema; tudo abaixo é *(decisão do construtor)*
a partir do desenho original (perfis temporários e reversíveis; nunca mexer em Defender, UAC, Windows Update) e do
cuidado com a live.

## Objetivo
Um modo "jogo" que deixa o Windows mais leve para jogar e fazer live, e **volta exatamente ao que era** quando é
desligado, quando o AfsBench fecha, ou na próxima abertura se o programa caiu com ele ligado. Os benchmarks provam se
ajudou (rodar antes e depois).

## Ajustes (cada um com interruptor e explicação)
| Ajuste | Como | Como volta |
|---|---|---|
| Plano de energia Alto desempenho | `PowerSetActiveScheme` (powrprof). Se o plano não existir no PC, o ajuste é pulado com aviso (não cria plano novo). | Reativa o plano anotado antes |
| Modo de Jogo ligado | HKCU\Software\Microsoft\GameBar\AutoGameModeEnabled = 1 | Valor anotado, ou apaga se não existia |
| Gravação em segundo plano desligada (Game DVR) | HKCU\System\GameConfigStore\GameDVR_Enabled = 0 e HKCU\...\GameDVR\AppCaptureEnabled = 0 | Idem |
| Fechar programas em segundo plano | Lista dos programas abertos; o Lucas marca quais fechar (sugeridos: OneDrive, Teams, Widgets, atualizadores da Adobe, Google Drive, Dropbox...). Janela: pede para fechar; sem janela: encerra. | Reabre os que foram fechados, como usuário comum (pelo Explorer), nunca como administrador |

## Nunca
- Defender, UAC, Windows Update, drivers, serviços do Windows, nada que peça reiniciar, nada em HKLM.
- Fechar processos do Windows, o próprio AfsBench, TikTok LIVE Studio, OBS, Streamlabs, Discord, nem programas de
  acesso remoto (lista de proteção fixa, não aparece na tela).
- Criar plano de energia novo ou mudar configuração permanente.

## Como fica
- **Diário** em `%LocalAppData%\AfsBench\otimizacao.json`: o valor original de cada ajuste é gravado **antes** de mudar;
  desfazer lê o diário de trás para frente e apaga o arquivo no fim. Abertura do AfsBench com diário presente = desfaz
  e avisa.
- Núcleo (`AfsBench.Core/Optimization`): ajuste abstrato (capturar, aplicar, restaurar), sessão com diário, lista de
  proteção e de sugestões. Windows (`AfsBench.Windows/Optimization`): energia, registro, processos.
- Aba **Otimização** (grupo FERRAMENTAS): interruptores, lista de programas com caixa de marcar, botão LIGAR MODO JOGO /
  DESLIGAR E VOLTAR AO NORMAL, e o que está aplicado agora.

## Fora desta versão
Limpar memória em espera, aceleração do mouse, HAGS e qualquer ajuste em HKLM, perfil "GPU fraca".
