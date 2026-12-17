# Métricas e performance

Métricas ficam desativadas por padrão. Habilite somente quando houver um `MeterListener` ou pipeline OpenTelemetry preparado.

[!code-csharp[Metrics](snippets/ScenarioExamples.cs?name=metrics)]

Meter: `GlobalKeyboardCapture.Maui`.

Instrumentos estáveis:

- `keyboard.events.received`;
- `keyboard.events.dispatched`;
- `keyboard.events.ignored`;
- `keyboard.events.repeated`;
- `keyboard.handlers.invocations`;
- `keyboard.handlers.duration` (nanosegundos);
- `keyboard.handlers.errors`.
- `keyboard.actions.duration` (nanosegundos);
- `keyboard.actions.errors`.

Instrumentos de handler medem despacho; instrumentos de action medem o callback executado, não o tempo de espera na fila de UI. Handlers criados por `KeyboardHandlerFactory` herdam a opção de métricas. Ao construir handlers manualmente, configure também `Execution.EnableMetrics` na inicialização.

Quando `EnableMetrics` é `false`, o dispatch não inicializa instrumentos nem lê o relógio. O projeto `GlobalKeyboardCapture.Maui.Benchmarks` mede normalização, lookup, scanner completo/overflow, sequências e despacho com métricas desligadas, ligadas e com listener.

## Gate de regressão

O workflow compara tempo e alocações com a referência revisada em `eng/benchmarks/reviewed-baseline.json` para os 15 casos identificados por classe, método e parâmetros. A política em `GlobalKeyboardCapture.Maui.Benchmarks/benchmark-policy.json` limita aumento de tempo a 20% e de alocação a 16 bytes por operação; também compara alocações com métricas ligadas/desligadas. Resultados obrigatórios ausentes e mudanças de sistema, CPU, runtime, SDK ou arquitetura falham na validação.

A primeira execução ou troca de ambiente exige revisão e execução manual com `bootstrap_baseline = true`. Bootstrap não comprova ausência de regressão histórica. Não aumente limites nem reinicie a referência apenas para deixar o check verde. O arquivo `validated-baseline.json` é um candidato. Confira os relatórios brutos e registre a origem no PR antes de substituir a referência. Os relatórios permanecem disponíveis por 90 dias.

Execute `pwsh -File eng/benchmarks/Test-BenchmarkPolicy.ps1` na raiz para testar a política com fixtures. Números de ShortRun são evidência local comparativa, não promessa de latência em teclado físico.

## Índice por dispositivo

A partir de 32 registros, quando pelo menos metade da lista tem identificador de dispositivo e há entre dois e 16 identificadores, o registro prepara listas ordenadas para cada dispositivo e uma lista genérica. Métricas e diagnóstico mantêm o percurso completo. Os filtros continuam sendo avaliados na entrega.

Use `dotnet run --project GlobalKeyboardCapture.Maui.Benchmarks -c Release -- --filter '*DeviceRoutingBenchmarks*' --job short` para comparar o percurso linear com o índice. A carga usa oito dispositivos, 10% de registros genéricos e três prioridades. Os seis resultados medem despacho com o índice já construído. O custo de alterar registros fica fora da medição. Esses casos são adicionais aos 15 da referência original.
