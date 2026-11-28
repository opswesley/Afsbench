# AfsBench

Programa para Windows que mostra o hardware do PC, mede temperatura e desempenho, testa a estabilidade e ajuda
a deixar o PC melhor para jogar e fazer live.

## O que ele faz

- **Início:** processador, memória e placa de vídeo ao vivo, com avisos de saúde do PC.
- **Hardware:** peças, sensores, placa de vídeo e bateria.
- **Testes:** estresse com proteção de temperatura (para sozinho no limite) e teste completo da memória RAM.
- **Benchmarks:** notas de CPU, RAM, placa de vídeo e disco, para comparar o PC com ele mesmo.
- **Jogos:** FPS de qualquer jogo (sem injetar nada), overlay, histórico de partidas, biblioteca com perfil por jogo.
- **Ferramentas:** modo jogo (desfaz tudo ao desligar), DNS, programas, drivers e guia de overclock na BIOS.

## Como rodar

Precisa do .NET SDK 10 (versão em `global.json`) e Windows 10/11 de 64 bits. O programa abre como administrador
(os sensores e a captura de FPS exigem).

```powershell
dotnet build AfsBench.sln
dotnet run --project src/AfsBench.App
```

Testes:

```powershell
dotnet test AfsBench.sln
```

Pasta portátil (não precisa de .NET instalado no PC de destino), gerada em `publish\AfsBench`:

```powershell
.\scripts\publicar.ps1
```

## Organização

- `src/AfsBench.Core`: regras e contas, sem nada do Windows (dá para testar em qualquer lugar).
- `src/AfsBench.Windows`: tudo que fala com o Windows (sensores, WMI, registro, DirectX, ETW).
- `src/AfsBench.App`: as telas (Avalonia).
- `tests/`: testes de cada projeto.
- `docs/notas/`: plano de ação, QAs e anotações.
- `scripts/`: gerar a pasta portátil e medir desempenho.

## Créditos

Bibliotecas e projetos de terceiros, com as licenças, estão em [TERCEIROS.md](TERCEIROS.md).
