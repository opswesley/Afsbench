# Ferramentas > Programas: decisão do rework

Layout aprovado: abas **Instalar / Atualizar**, cada uma usando a tela toda (`programas-abas.html`).

- A aba Atualizar mostra no título quantos programas têm versão nova.
- A aba Instalar mostra a lista completa em colunas, por categoria, com caixinha e o selo "instalado".
- A busca no winget fica no topo da aba Instalar.
- O aviso do driver de vídeo fica numa faixa embaixo.

## Ícones reais

Cada programa aparece com o ícone de verdade:

- **Já instalado:** o ícone vem do .exe do programa (o mesmo jeito do `GameArt.Icon`).
- **Não instalado:** um pacote de ícones fica guardado dentro do AfsBench (recurso embutido). Nada é baixado na hora.
- **Sem ícone guardado:** fica a letra inicial com a cor do programa.

Os ícones do arquivo HTML vêm da internet só para o exemplo.

## Programas novos no catálogo

Os IDs do winget precisam ser conferidos na implementação, com `winget show <id>`, que só lê e não instala nada.

**Navegador**
- Firefox Developer Edition

**Conversa**
- WhatsApp

**Para programar** (categoria nova)
- Visual Studio Code
- Git
- GitHub Desktop
- Node.js LTS
- Python 3
- Windows Terminal
- PowerShell 7
- Docker Desktop

**Antes e depois de formatar** (categoria nova)
- Rufus (pendrive de boot)
- Ventoy (vários ISOs num pendrive)
- DDU (limpar o driver de vídeo antes de trocar de placa)
- Macrium Reflect (backup)
- Malwarebytes (segunda opinião contra vírus)
- Snappy Driver Installer
