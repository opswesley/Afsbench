# Notas: leitura de sensores

Verificado em 13/11/2026 com LibreHardwareMonitorLib 0.9.6, máquina Xeon E5-2667 v4 + X99-H9S + RTX 5060.

## Driver PawnIO

- A LibreHardwareMonitorLib 0.9.6 não usa mais o WinRing0; o acesso de baixo nível (MSR da CPU, chip Super I/O da placa-mãe, SMBus) passa pelo driver **PawnIO**.
- Os módulos (`PawnIo.IntelMSR.bin`, `PawnIo.RyzenSMU.bin`, `PawnIo.LpcIO.bin` etc.) vêm dentro da biblioteca, mas o **driver em si precisa ser instalado à parte** (instalador oficial do PawnIO).
- Sem o driver: a GPU funciona normalmente (NVAPI/NVML); temperatura/clock/consumo da CPU e ventoinhas/voltagens da placa-mãe **não aparecem**. O programa mostra só o que existe — nunca inventa.
- `LhmSensorProvider.IsPawnIoInstalled()` verifica a chave de serviço `HKLM\SYSTEM\CurrentControlSet\Services\PawnIO`.
- **Instalar o driver é decisão do Lucas** (não instalado até o momento).

## Custo da leitura

- Uma leitura completa leva ~80 ms de relógio, quase tudo esperando o driver NVIDIA (contadores D3D). Roda em segundo plano; não trava a interface.
- Tempo de CPU por leitura: ~27–42 ms ⇒ ~0,2–0,3% da CPU deste Xeon (16 threads) a 1 leitura/s. Meta: < 1%.
- Em máquinas com poucos núcleos esse custo pesa mais; o teste `Poll_IsCheapOnCpu` usa a contagem de núcleos da máquina, então acusa se passar de 1%.
