# AfsBench

Windows desktop app (C# .NET 10, Avalonia 12, CommunityToolkit.Mvvm) for hardware monitoring, stress tests with
thermal protection, benchmarks, game FPS capture/overlay and Windows tuning. Owner is not a programmer: UI text and
anything shown to him is Brazilian Portuguese; code comments in this repo are Portuguese too.

## Layout
- `src/AfsBench.Core` (no Windows APIs), `src/AfsBench.Windows` (WMI, registry, LHM/PawnIO sensors, ETW, DirectX),
  `src/AfsBench.App` (views + view models). Tests mirror them under `tests/`.
- Action plan with struck-through done items: `docs/notas/2026-11-27-plano-de-acao.md`. Notes in `docs/notas/`.

## Commands
- Build: `dotnet build AfsBench.sln`; test: `dotnet test AfsBench.sln --no-build` (output in Portuguese:
  "total:", "falhou:"). Use `git -c safe.directory=* ...` for git.
- Portable build: `scripts/publicar.ps1` (close AfsBench first; output in `publish\AfsBench`).
- Headless screenshots of every screen: set `AFSBENCH_SAVEART=1` and run the test
  `Telas_TodasConferidas_NosAmbientes_ClaroEEscuro` (with `AFSBENCH_REALCOVERS=1` the library shot uses real covers from the local cache); new-theme shots go to `art/temas-novos` (test `Temas_Novos_RenderizamInicioEHardware_ClaroEEscuro`); PNGs land in `.superpowers/sdd/2026-11-22-rework-visual/art/final`.

## Rules
- Files mix CRLF and LF; keep each file's endings. Git Bash `sed -i` turns CRLF into LF.
- No em dash in UI text. Never test system-changing features (game mode, DNS, drivers) on the owner's main PC;
  use the fakes in tests.
- Third-party credit (ResetExplode, MIT) must stay in adapted files and in TERCEIROS.md.
