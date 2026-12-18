# Créditos e licenças de terceiros

## ResetExplode

O AfsBench usa como referência, e pode conter trechos adaptados, do projeto ResetExplode
(https://github.com/GustavoReset/ResetExplode), versão v0.16 (commit `ce1d9b3`). O código original fica no GitHub dele
e o guia de como ele funciona em `docs/referencia/resetexplode.md`. Arquivos do AfsBench com código
adaptado de lá têm o comentário `// Adaptado de ResetExplode (MIT): <arquivo original>`.

```
MIT License

Copyright (c) 2026 Gustavo (GustavoReset)

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Bibliotecas que vão junto no programa

Lista conferida em 28/11/2026 pelos pacotes usados na compilação.

### Leitura de sensores e hardware
- **LibreHardwareMonitorLib**: Mozilla Public License 2.0 (https://github.com/LibreHardwareMonitor/LibreHardwareMonitor)
- **DiskInfoToolkit** e **BlackSharp.Core** (vêm junto com o LibreHardwareMonitor, para ler os discos): Mozilla Public License 2.0
- **HidSharp** (vem junto com o LibreHardwareMonitor, para dispositivos USB): Apache License 2.0, de James F. Bellinger

A MPL 2.0 pede o texto da licença junto do programa. Se algum arquivo dessas bibliotecas for modificado, as modificações precisam ficar públicas. O código do AfsBench não é afetado.

### Driver PawnIO
- **PawnIO**: GPL-2.0, de namazso (https://pawnio.eu, código em https://github.com/namazso/PawnIO)
- O AfsBench **não leva** o instalador do PawnIO no pacote. Se o driver não estiver no PC, o programa oferece
  instalar pelo winget (`namazso.PawnIO`) ou abre o site oficial, e só confere a assinatura digital oficial antes
  de executar qualquer instalador. Assim o AfsBench não redistribui o PawnIO e não tem as obrigações da GPL.
### Telas e desenho
- **Avalonia**: MIT
- **SkiaSharp** e **HarfBuzzSharp** (desenho e texto, vêm junto com o Avalonia): MIT
- **ANGLE** (Avalonia.Angle.Windows.Natives, desenho pela placa de vídeo): BSD 3-Clause, The ANGLE Project Authors
- **MicroCom.Runtime**: MIT
- **CommunityToolkit.Mvvm**: MIT

### Testes de placa de vídeo
- **Vortice** (Direct3D11, Direct3D12, DXGI, D3DCompiler, Dxc, Mathematics): MIT
- **SharpGen.Runtime** (vem junto com o Vortice): MIT
- **DirectX Shader Compiler** (Vortice.Dxc.Native, da Microsoft): licença da Microsoft para o compilador, mais as licenças LLVM e MIT que vêm no pacote

### Windows, log e captura de FPS
- **System.Management**, **System.Diagnostics.EventLog**, **Microsoft.Extensions.*** (log): MIT, da Microsoft
- **Microsoft.Diagnostics.Tracing.TraceEvent** (captura de FPS dos jogos): MIT, da Microsoft

### Fonte
- **Onest** (fonte das telas): SIL Open Font License 1.1, de Onest Project Authors. Texto em `licencas/OFL-Onest.txt`.

### Dados da internet (não vão no pacote)
- **Capas de jogos**: vêm da loja Steam (store.steampowered.com e CDN da Steam) e, se o usuário colocar uma chave,
  do SteamGridDB (https://www.steamgriddb.com). São baixadas no computador de cada pessoa, só com o nome do jogo.
  As imagens pertencem aos donos dos jogos e a quem as enviou.

## Textos das licenças
Estão na pasta `licencas/` do pacote: MPL-2.0, Apache-2.0 (com a exceção LLVM usada pelo DirectX Shader Compiler),
BSD-3-Clause (ANGLE), MIT (modelo; os direitos autorais de cada projeto são dos respectivos autores, indicados
nos repositórios listados acima) e a OFL da fonte Onest. O texto MIT do ResetExplode, com o nome do autor, está no
início deste arquivo.
