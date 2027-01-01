# O que mudou

## 0.0.6 beta

Revisão completa com 49 problemas corrigidos.

- **Atualização:** não fecha o programa durante driver, instalação, teste ou Modo jogo; arquivos de troca em pasta protegida; a cópia antiga é guardada se a troca e a volta falharem; download parado desiste; funciona com "%" no caminho; não atualiza se o programa estiver solto na raiz do disco.
- **Windows:** o botão JOGAR não remove mais preferências de placa de vídeo e tela cheia feitas por você; DNS e Modo RAM voltam ao original em mais situações; perfil da placa não é esquecido se a volta falhar.
- **Diagnósticos:** Saúde do PC, erros no fim do estresse, upload em internet lenta, memória em canal único, análise das partidas e relatório.
- **Telas e assistente:** janela não congela ao reabrir sensores, o assistente não mostra resultado antigo como novo e textos ficaram mais corretos.

## 0.0.5 beta

- **Atualiza sozinho ao abrir:** ao abrir, o programa confere o GitHub e, havendo versão nova, baixa e troca a própria pasta, **sem precisar clicar**. Só faz isso com o programa parado (sem jogo, teste, benchmark, overlay ou Modo RAM) e não repete a mesma versão se a troca voltar atrás. Chave em Ajustes > Geral ("Atualizar sozinho ao abrir"), ligada de fábrica.

- **Travas na atualização:** o botão "Baixar e atualizar" não roda duas vezes seguidas e "Verificar atualização" espera 30 s entre consultas (o GitHub limita pedidos repetidos).
- **Atualização por dentro do programa:** o botão **"Baixar e atualizar"** (Ajustes > Geral) baixa o .zip da release, troca a pasta do programa (com cópia de segurança que volta se a troca falhar) e abre de novo. Só baixa do repositório oficial e recusa arquivos que tentem sair da pasta.

## 0.0.4 beta

- **Atualização com notas:** "Verificar atualização" (Ajustes > Geral) agora mostra **"O que muda na versão nova"** dentro do app, com o texto da release.
- **Modo RAM:** barra de carregamento com a etapa de agora ao ligar e desligar; análise item por item com a memória de cada programa; libera a memória em espera ao ligar e mostra a RAM livre antes e depois; aviso em vermelho para serviços que não voltaram sozinhos.
- **Modo RAM:** o programa que você adiciona em "Deixar aberto" some da caixa de escolha (e volta se você o tirar da lista).
- **Ajustes reorganizados:** abas Aparência, **IA**, **Testes**, Teclas e Geral. O Modo leve foi para Aparência, os componentes protegidos para Testes, e o seletor de tema repetido saiu.
- **USB:** o programa lê o **nome** de cada aparelho e separa o que é de fora do que é peça de dentro do PC (luzes RGB da placa, Bluetooth da placa Wi-Fi, bomba/tela do water cooler, hubs internos, câmera do notebook). Só os de fora entram na contagem de "em uso". Em **Ajustes > Geral > Aparelhos USB ligados agora** dá para corrigir o palpite, aparelho por aparelho.
- **Placa de vídeo integrada** (Intel HD/UHD, por exemplo): agora mostra o **uso** pelos contadores do Windows, e o "0 GB" virou "memória compartilhada", com uma explicação do que fica no processador.
- **Bateria:** quando o Windows não estima o tempo, o programa calcula pela carga que sobrou e pelo consumo de agora; a carga que passava de 100% (104%) agora para em 100%.
- **Driver dos sensores (PawnIO):** depois de instalar, o aviso diz que falta reiniciar o AfsBench e traz o botão **"Reiniciar o AfsBench agora"**.
- Histórico: a coluna da data ficou um pouco mais larga (a hora não corta com fonte maior).

## 0.0.3 beta

- O botão **Verificar atualização** agora enxerga versões marcadas como beta. Na 0.0.2 ele não avisava sobre elas.
- Limite da IA: uma **barrinha** em Ajustes mostra quanto do limite do dia já foi usado e **fica vermelha nos últimos 10%**, com aviso (também no chat). O Groq informa o limite sozinho; nos outros provedores, informe o limite do seu plano em "Avançado". Quando o limite acaba, o programa diz **em quanto tempo tentar de novo**, se o provedor informar.
- Número da versão atualizado.
- Quando o Google não libera o plano grátis do Gemini para a sua conta, o programa agora diz isso (antes dizia "a chave não foi aceita") e sugere outro provedor.

## 0.0.2 beta


**Segurança**
- A instalação de programas usa só o `winget` da pasta protegida do Windows.
- O relatório em HTML protege o título e as anotações contra código malicioso.
- Ao voltar o DNS ao original, os endereços salvos são conferidos antes de serem usados.

**Estabilidade**
- O FPS médio não sai mais errado em partidas ou transmissões muito longas.
- A lista de programas em segundo plano não falha quando um programa fecha durante a leitura.
- Um erro ao tratar as teclas de atalho não derruba mais o programa.
- Modo RAM: a configuração do Explorer é anotada antes de ser alterada, para ser devolvida mesmo se faltar energia.

**Assistente de IA**
- Com a IA desligada, nada é enviado ao provedor e os botões antigos do chat se apagam.
- Quando uma ação pedida no chat falha, o assistente avisa.
- O botão "Instalar 7-Zip" agora aparece.
- Nos Ajustes, uma bolinha verde mostra **Conectado**: quem já tem a chave salva é verificado sozinho, sem precisar clicar em "Testar conexão".

**Jogos**
- Saíram as chaves "Overlay ao jogar" e "Modo jogo ao jogar" da Biblioteca: o botão JOGAR só abre o jogo.
- Os argumentos extras de um jogo não aceitam mais quebra de linha no fim.

**Outros**
- Novo botão **Verificar atualização** em Ajustes > Geral.
- A chave do SteamGridDB agora fica protegida pelo Windows.
- Arquivos de resultado ou de histórico danificados não quebram mais as telas.
- O teste de DNS não conta mais resposta recusada como sucesso.
- A pasta temporária dos instaladores de driver ficou mais protegida.
- Os modelos de overlay passaram a ser numerados de 1 a 81 (os de número 66 em diante mudaram uma posição).

Detalhes técnicos da revisão em [docs/QA.md](docs/QA.md).
