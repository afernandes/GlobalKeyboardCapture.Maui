# GlobalKeyboardCapture.Maui — plano de evolução

## Versão 2.6.0 publicada

[Guia de atualização](docs/capture-26.md) · [Homologação física](docs/hardware-matrix.md)

| Item | Prioridade | Entrega | Referência |
|---|---|---|---|
| 1 | P0 | Fixar o instante da fronteira aceita | PendingBoundary |
| 2 | P0 | Preservar a origem de cada ação adiada | SequenceInvocation |
| 3 | P0 | Vincular ações à janela correta | SequenceActionDispatcher |
| 4 | P1 | Definir a extensão longa inválida | InvalidExtensionPolicy |
| 5 | P1 | Invalidar progresso antigo | BarcodeHandler |
| 6 | P1 | Separar rejeição de candidato e de leitura | FrameRejected |
| 7 | P1 | Corrigir Explain para a fase da tecla | KeyboardEventEligibility |
| 8 | P1 | Reconhecer janela inativa em Explain | KeyboardCatalogQueries |
| 9 | P1 | Uniformizar a comparação de descritores | KeyboardDeviceRegistry |
| 10 | P1 | Manter a seleção do dispositivo conectado | GestureCaptureSession |
| 11 | P1 | Vincular a sugestão à conexão validada | CreateValidatedProfile |
| 12 | P1 | Unificar a precedência do cancelamento | KeyGestureReader |
| 13 | P1 | Garantir ida e volta dos gestos em JSON | KeyboardShortcutJson |
| 14 | P1 | Validar importações no exemplo | ProfileExchangeViewModel |
| 15 | P1 | Diferenciar sequências irmãs de prefixos estritos | KeyboardBindingInspector |
| 16 | P1 | Compartilhar definições imutáveis de sequência | SequenceDefinition |
| 17 | P1 | Alocar estado apenas quando houver correspondência | KeySequenceHandler |
| 18 | P1 | Adicionar consulta limitada de conflitos | IKeyboardConflictQueries |
| 19 | P2 | Reutilizar o índice de vínculos em Explain | KeyboardBindingIndex |
| 20 | P2 | Separar consulta e ciclo de vida no serviço | KeyboardCatalogQueries |
| 21 | P2 | Separar reconhecimento e execução de sequências | SequenceMatcher |
| 22 | P2 | Explicitar a duração do histórico de duplicatas | DuplicateHistoryLifetime |
| 23 | P2 | Oferecer progresso por origem | SequenceSourceProgress |
| 24 | P2 | Expor saturação de sessões | KeyboardHealthDetails |
| 25 | P2 | Oferecer prévia de importação de perfil | IKeyboardProfileImport |
| 26 | P2 | Criar simulador de leitura no exemplo | ScannerSimulatorView |
| 27 | P2 | Separar painéis e estado do exemplo | CaptureHealthViewModel |
| 28 | P1 | Converter os casos em regressões permanentes | Capture260RegressionTests |
| 29 | P1 | Ampliar a matriz de desempenho | SequenceScalingBenchmarks |
| 30 | P1 | Validar compatibilidade e experiência de atualização | ApiCompatibility.props |

## Versão 2.5.0 publicada

O [guia da versão](docs/capture-25.md) detalha os padrões e as opções de migração.

| Itens | Entrega | Evidência no repositório |
| --- | --- | --- |
| 1–2 | Reprocessamento da extensão de delimitador e consumo por evento | Capture250RegressionTests |
| 3–4 | Cancelamento por origem e continuidade em mudanças de nome | Capture250RegressionTests |
| 5–7 | Temporização compartilhada, conflitos por rota e progresso sem notificações fora de ordem | ScannerTimingPolicy, KeyboardBindingInspector, BarcodeHandler |
| 8–10 | Coordenação de registros, sessões compartilhadas e fases do scanner | RegistrationCoordinator, InputSessionRegistry, ScannerPhase |
| 11–13 | Plano de roteamento, índice versionado e reutilização de temporizadores | KeyboardRoutingPlan, KeyboardBindingIndex, PendingBoundary |
| 14–16 | Transformações, validação de GTIN e política de repetição | Capture250ContractTests |
| 17–19 | Validação independente, política de conexão e isolamento de sequências | ScannerValidationResult, KeyboardConnectionPolicy, SequenceIsolationMode |
| 20–22 | Explicação de rotas, JSON de atalhos e saúde por motivo | IKeyboardRouting, KeyboardShortcutJson, IKeyboardHealthDetails |
| 23 | Exemplo MVVM com editor, calibração e painel de saúde | WindowsRuntimeIntegration |
| 24 | Regressões, fragmentação exaustiva e medições | Capture250RegressionTests, Capture250ContractTests, Capture250Benchmarks |
| 25 | Guia, exemplos compilados e comparação com o pacote 2.4.0 | ScenarioExamples, ApiCompatibility.props |

## Versão 2.4.0 publicada

O [guia de migração](docs/capture-24.md) mostra as políticas e os limites. A numeração abaixo acompanha os vinte itens da revisão.

| Itens | Entrega | Como verificar |
| --- | --- | --- |
| 1–2 | Eliminação de leituras duplicadas e arbitragem de delimitadores | Fragmentação aleatória, perfis simultâneos e relógio simulado |
| 3–4 | Texto compartilhado e interrupções da calibração | Foco, modal e desconexão |
| 5–7 | Propriedade dos registros, descarte contextual de ações e resultado do despacho | Tokens duplicados e falha antes ou depois da execução |
| 8–10 | Ciclo de vida isolado, interrupções e filtros por origem | Suíte de captura e roteamento |
| 11–13 | Coordenação temporária, catálogo de conflitos e perfis atômicos | Concorrência e troca de usuário |
| 14–16 | Validação da calibração, saúde e progresso | Amostras rejeitadas, contadores e eventos |
| 17–18 | Atualização incremental de XAML, seleção de perfis e exemplo MVVM | Integração Windows com duas janelas |
| 19–20 | Testes, benchmarks, gerador, documentação e compatibilidade | Comparar o pacote com 2.3.0 e executar a [validação de release](docs/release.md) |

## Entregas verificadas

A [versão 2.6.0](https://www.nuget.org/packages/GlobalKeyboardCapture.Maui/2.6.0) inclui recuperação de leituras, progresso por origem e prévia de importação de perfis. Consulte o [PR #23](https://github.com/afernandes/GlobalKeyboardCapture.Maui/pull/23), a [CI](https://github.com/afernandes/GlobalKeyboardCapture.Maui/actions/runs/50425387567) e a [publicação](https://github.com/afernandes/GlobalKeyboardCapture.Maui/actions/runs/50427023255).

A [versão 2.5.0](https://www.nuget.org/packages/GlobalKeyboardCapture.Maui/2.5.0) inclui validação de GTIN, perfis JSON e diagnóstico de rotas. Consulte o [PR #21](https://github.com/afernandes/GlobalKeyboardCapture.Maui/pull/21), a [CI](https://github.com/afernandes/GlobalKeyboardCapture.Maui/actions/runs/50403693808) e a [publicação](https://github.com/afernandes/GlobalKeyboardCapture.Maui/actions/runs/50405976182).

A [versão 2.4.0](https://www.nuget.org/packages/GlobalKeyboardCapture.Maui/2.4.0) inclui arbitragem de perfis de scanner, preferências por usuário e validação de calibração. Consulte o [PR #18](https://github.com/afernandes/GlobalKeyboardCapture.Maui/pull/18), o [PR #19 do pacote](https://github.com/afernandes/GlobalKeyboardCapture.Maui/pull/19), a [CI](https://github.com/afernandes/GlobalKeyboardCapture.Maui/actions/runs/50367167607) e a [publicação](https://github.com/afernandes/GlobalKeyboardCapture.Maui/actions/runs/50369634587).

A [versão 2.3.0](https://github.com/afernandes/GlobalKeyboardCapture.Maui/releases/tag/v2.3.0) inclui atalhos configuráveis, captura de gestos, calibração e registros em lote. Consulte o [PR #16](https://github.com/afernandes/GlobalKeyboardCapture.Maui/pull/16), a [CI](https://github.com/afernandes/GlobalKeyboardCapture.Maui/actions/runs/50330153800) e a [publicação](https://github.com/afernandes/GlobalKeyboardCapture.Maui/actions/runs/50332776546).

A [versão 2.2.0](https://www.nuget.org/packages/GlobalKeyboardCapture.Maui/2.2.0) inclui leitura assíncrona, escopos hierárquicos, comandos XAML e roteamento indexado. Consulte o [PR #14](https://github.com/afernandes/GlobalKeyboardCapture.Maui/pull/14), a [CI do merge](https://github.com/afernandes/GlobalKeyboardCapture.Maui/actions/runs/50151789144) e a [publicação](https://github.com/afernandes/GlobalKeyboardCapture.Maui/actions/runs/50154540302).

A [versão 2.1.0](https://github.com/afernandes/GlobalKeyboardCapture.Maui/releases/tag/v2.1.0) foi publicada no NuGet por Trusted Publishing. A [CI](https://github.com/afernandes/GlobalKeyboardCapture.Maui/actions/runs/49187655438) validou os quatro destinos, o runtime Windows e eventos injetados em emulador Android. O [workflow de release](https://github.com/afernandes/GlobalKeyboardCapture.Maui/actions/runs/49189126797) reutilizou o rascunho e publicou o consumidor Android com trimming. Consulte o [histórico anterior](ROADMAP.history.md).

## Próximas etapas

- Registrar evidências por aparelho na [matriz de homologação](docs/hardware-matrix.md).
- Validar os projetos experimentais GS1 e Generators em consumidores antes de considerar sua publicação independente.
- Manter o núcleo privado até concluir os [critérios de compatibilidade](docs/core-evaluation.md).

## Histórico dos quinze itens da versão 2.3.0

| Item | Resultado | Verificação ou limite |
| --- | --- | --- |
| 1 | [Referência de desempenho](docs/metrics.md) com 15 casos | Comparação de relatórios reais e testes de rejeição de referências incompatíveis |
| 2 | API pública comparada com 2.1.0 | Validação estrita nos quatro destinos com adições enumeradas |
| 3 | Recuperação de atraso no índice do NuGet | Restore isolado, número limitado de tentativas e testes de falha permanente |
| 4 | Separação entre entregas publicadas e planejamento | Histórico preservado e documentação de release revisada |
| 5 | [Matriz de homologação](docs/hardware-matrix.md) e pré-validação do Firebase | Regras validadas localmente. Execução em hardware pendente |
| 6 | BarcodeReader.ReadAsync | Prazo, cancelamento, rejeição, desconexão, escopo e janela |
| 7 | BarcodeReader.ReadAllAsync | Fila limitada, ordem mista, interrupção e sobrecarga |
| 8 | Escopos hierárquicos | Herança de filtros e ciclo de vida, exclusividade e propagação |
| 9 | Keyboard.Bindings em XAML | Comando herdado, inclusão e remoção em WinUI |
| 10 | Propriedades e estresse | Caracteres, sequências, scanner, dois milhões de eventos e descarte de 300 janelas simuladas |
| 11 | Diagnóstico na aplicação de exemplo | Exportação de agregados, atalhos, latência e teste instrumentado em Android 14 |
| 12 | Índice condicional por dispositivo | Equivalência com o percurso linear e seis medições locais |
| 13 | [Gerador opcional](GlobalKeyboardCapture.Generators/README.md) | Compilação de atalhos e diagnósticos GKC001 a GKC003 |
| 14 | [Perfil GS1 opcional](GlobalKeyboardCapture.GS1/README.md) | GTIN, lote, validade, série e delimitador ASCII 29 |
| 15 | [Prova de núcleo independente](docs/core-evaluation.md) | Testes e benchmarks usam o projeto privado. Tipos públicos continuam no pacote MAUI |

## Decisões e pendências

- O snapshot de registros mantém a ordem de prioridade. O índice por dispositivo preserva os predicados personalizados, a ordem e o consumo de eventos.
- A referência de desempenho em eng/benchmarks/reviewed-baseline.json vem dos relatórios da [execução 49205833883](https://github.com/afernandes/GlobalKeyboardCapture.Maui/actions/runs/49205833883). O job falhou na comparação histórica. Os relatórios têm 15 medições válidas. O workflow guarda 90 dias de resultados. Uma execução manual com bootstrap_baseline gera uma candidata para revisão por PR. Compare somente ambientes equivalentes.
- A homologação física permanece pendente até haver evidência por aparelho na [matriz](docs/hardware-matrix.md). O [Device Farm](docs/android-device-validation.md) requer projeto e identidade federada configurados.
- O processo de publicação está em [release](docs/release.md). A versão do pacote muda no PR de release.
