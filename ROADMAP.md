# GlobalKeyboardCapture.Maui — plano de evolução

## Entregas verificadas

A [versão 2.2.0](https://www.nuget.org/packages/GlobalKeyboardCapture.Maui/2.2.0) inclui leitura assíncrona, escopos hierárquicos, comandos XAML e roteamento indexado. Consulte o [PR #14](https://github.com/afernandes/GlobalKeyboardCapture.Maui/pull/14), a [CI do merge](https://github.com/afernandes/GlobalKeyboardCapture.Maui/actions/runs/50151789144) e a [publicação](https://github.com/afernandes/GlobalKeyboardCapture.Maui/actions/runs/50154540302).

A [versão 2.1.0](https://github.com/afernandes/GlobalKeyboardCapture.Maui/releases/tag/v2.1.0) foi publicada no NuGet por Trusted Publishing. A [CI](https://github.com/afernandes/GlobalKeyboardCapture.Maui/actions/runs/49187655438) validou os quatro destinos, o runtime Windows e eventos injetados em emulador Android. O [workflow de release](https://github.com/afernandes/GlobalKeyboardCapture.Maui/actions/runs/49189126797) reutilizou o rascunho e publicou o consumidor Android com trimming. Consulte o [histórico anterior](ROADMAP.history.md).

## Próximas etapas

- Registrar evidências por aparelho na [matriz de homologação](docs/hardware-matrix.md).
- Validar os projetos experimentais GS1 e Generators em consumidores antes de considerar sua publicação independente.
- Manter o núcleo privado até concluir os [critérios de compatibilidade](docs/core-evaluation.md).

## Quinze itens em ordem de implementação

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
