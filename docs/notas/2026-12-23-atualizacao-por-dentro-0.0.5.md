# Atualização por dentro do programa (0.0.5 beta)

Nota geral sobre a mudança. O texto curto para colar na Release está em `publish/notas-do-release-0.0.5-beta.md`.

## O que mudou

Até a 0.0.4, o botão "Verificar atualização" (Ajustes > Geral) só avisava que havia versão nova e abria a página no
navegador. Na 0.0.5 ele faz o caminho todo:

1. Consulta as Releases do GitHub e mostra **"O que muda na versão nova"** (o texto da própria Release, já limpo).
2. O botão **"Baixar e atualizar"** baixa o `.zip` anexado à Release.
3. O programa se fecha, guarda uma **cópia da pasta atual**, troca os arquivos pelos novos e **abre de novo**.
4. Se a troca falhar, a cópia volta sozinha e o programa abre na versão antiga.

## Segurança

- Só baixa `.zip` de `github.com/opswesley/Afsbench/releases/download/...`, por https.
- Recusa arquivo do zip que tente gravar fora da pasta de destino.
- Só troca se o zip trouxer um `AfsBench.exe`.
- Só baixa quando a pessoa clica. Nada é verificado nem baixado sozinho.
- Os dados do usuário (histórico, resultados, configurações) ficam em `%LocalAppData%\AfsBench` e `Documentos\AfsBench`,
  fora da pasta do programa, e não são tocados.

## Limites conhecidos

- Quem está na 0.0.4.2 ou antes não tem o botão: troca a pasta à mão uma última vez.
- Não há conferência de hash do arquivo (a Release não publica um). Fica para uma próxima versão, se fizer sentido.
- A troca foi testada com uma pasta falsa (testes automáticos). O teste real é clicar no botão com a 0.0.4 aberta.

## Também nesta versão

- Notas da Release dentro do app (ver acima).

## Onde está no código

- `src/AfsBench.Core/Updates/UpdateChecker.cs`: lê a Release (notas e endereço do zip).
- `src/AfsBench.Core/Updates/UpdateInstaller.cs`: baixa, extrai com segurança e gera o script de troca.
- `src/AfsBench.App/ViewModels/SettingsPanelViewModel.cs`, `Views/SettingsPanel.axaml`, `App.Services.cs`: botão, download e fechar/abrir.
- Testes: `tests/AfsBench.Core.Tests/Updates/`.

## Atualização sozinha ao abrir (0.0.6)

- 20 segundos depois de abrir, o programa consulta o GitHub (uma vez por abertura). Chave: Ajustes > Geral > "Atualizar sozinho ao abrir" (ligada de fábrica).
- Só aplica com o programa parado: sem jogo, teste, benchmark, overlay ou Modo RAM. A checagem é refeita depois do download.
- Trava contra laço: `LastAutoUpdateTry` guarda a versão tentada; se a troca voltar atrás, não repete a mesma versão sozinho (o botão manual continua funcionando).
- Código: `src/AfsBench.App/App.AutoUpdate.cs`.
