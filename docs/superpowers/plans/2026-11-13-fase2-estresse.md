# AfsBench - Fase 2 (Estresse + tela de live) - Plano

**Objetivo:** testes de estresse de CPU, RAM e GPU em sequências automáticas, com um guarda de segurança
que para tudo sozinho, e uma tela de live com números grandes.

**Spec:** `docs/superpowers/specs/2026-11-13-afsbench-design.md` (seção 5: limites adaptativos, peças
protegidas, estatísticas, sequências). **Referência:** `docs/referencia/resetexplode.md` (motores adaptados).

## Decisões desta fase

- **Limite da CPU:** TjMax da peça (lido pelos sensores: temperatura + "Distance to TjMax") menos **15 °C**.
  Sem TjMax conhecido: **85 °C**. Nunca abaixo de 50 °C.
- **Limite da GPU:** **83 °C** (abaixo de onde NVIDIA/AMD começam a reduzir clock).
- O usuário pode **baixar** os limites; nunca subir acima do calculado.
- **Zona de alerta:** a 5 °C do limite (só aviso, cor laranja).
- **Sem leitura de temperatura** da peça em teste por **2 segundos seguidos** = para o teste.
  (Um único segundo sem leitura acontece quando o driver demora; dois seguidos não.)
- **Erro de memória** ou **erro de hardware** (WHEA, driver de vídeo reiniciou) = para o teste.
- **Peça protegida** (ex.: RTX 5060): teste de GPU bloqueado nela.
- **RAM:** usa no máximo 60% da livre e sempre deixa **pelo menos 3 GB livres** (Windows + TikTok LIVE Studio).
- **Sequência:** Preparação (confere leituras e temperatura inicial) → Aquecimento → Teste → Resfriamento → Resultado.
- **Resultado:** Concluído, Interrompido (pelo usuário), Abortado (pelo guarda, com o motivo) ou Erro.
- **Estatísticas:** mínimo/médio/máximo de temperaturas, uso, clock e consumo; FPS mín/méd/máx e 1% low no teste de GPU.

## Tarefas

1. `Core/Testing/ThermalLimits` + `SafetyGuard` (lógica pura, testes cobrindo cada regra acima).
2. `Core/Testing/SessionStats` + `TestProfiles` (perfis prontos).
3. Motores: `Core/Testing/CpuRamStress` (adaptado de StressTester.cs), `Windows/Testing/GpuBurn`
   (adaptado de GpuBurn.cs, Vortice/Direct3D 11), `Windows/Testing/HardwareErrorLog` (adaptado de OcCheck.cs).
4. `Core/Testing/TestRunner`: executa a sequência, chama o guarda a cada leitura, junta estatísticas.
5. Tela "Testes ao vivo": escolher perfil, iniciar/parar, etapa, tempo restante, números grandes, avisos, resultado.
6. Verificação: testes automáticos com peças simuladas. **Teste real nas peças só com o Lucas no PC.**

## Estado (13/11/2026)

- Feito e testado com peças simuladas (236 testes): guarda, limites, estatísticas, perfis, orquestrador,
  motor de CPU/RAM (rodado só em carga mínima: 1 thread, 64 MB, menos de 1 s), erros de hardware, tela de testes ao vivo.
- Visual refeito inspirado no ResetExplode (preto, cartões com borda fina, números em fonte monoespaçada), com roxo nos destaques.
- **Não verificado ainda:** teste de GPU de verdade (janela DirectX) e qualquer teste completo nas peças.
  Primeira execução real com o Lucas no PC, como administrador, começando pelo "Rápido: CPU".
- Conhecido: sem administrador o sensor de consumo da CPU aparece como 0 W (valor que a biblioteca devolve);
  deveria aparecer "sem leitura". Corrigir depois.
- Os testes foram escritos junto com o código (não vi cada um falhar antes); cobrem cada regra do guarda.
