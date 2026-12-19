# Captura e diagnóstico na versão 2.6.0

Os exemplos exigem GlobalKeyboardCapture.Maui 2.6.0. Para a versão anterior, consulte o [guia da versão 2.5.0](capture-25.md). Mantenha as duas chamadas de inicialização `UseKeyboardHandling()` e `AddKeyboardHandling(...)`. Os serviços novos são opcionais e não exigem métodos adicionais nas interfaces existentes.

## Scanner

A janela de duplicidade parte da conclusão do terminador aceito. Com uma janela de 100 ms, duas leituras do mesmo valor na mesma origem e perfil separadas por 99 ms são repetidas. Aos 100 ms a segunda é independente. Esperar uma extensão do delimitador não desloca a primeira fronteira.

| Opção | Padrão | Quando mudar |
|---|---|---|
| `DuplicateScanPolicy` | `Allow` | Use `Report` para receber `IsDuplicate`, `Ignore` para descartar ou `Reject` para sinalizar uma rejeição. |
| `DuplicateHistoryLifetime` | `Session` | Use `Reader` para comparar chamadas de `ReadAsync` no mesmo leitor. Um fluxo de `ReadAllAsync` já é uma sessão. |
| `InvalidExtensionPolicy` | `Consume` | Use `Replay` quando o conteúdo excedente puder iniciar o próximo código. |

Com `LongestMatch`, dois perfis terminados em `!` e `!XY` e mínimos de 2 e 3 caracteres respectivamente, `AB!XYCD!` termina em duas leituras. O primeiro código é `AB`. O segundo é `CD` com `Consume` ou `XYCD` com `Replay`, após expirar a espera final. Uma extensão incompleta e divergente já devolve os caracteres à próxima leitura.

[!code-csharp[Configurar scanner e paginação](snippets/ScenarioExamples.cs?name=capture26)]

Use `FrameRejected` para contar rejeições finais. `ScanRejected` continua expondo falhas de candidatos, inclusive quando outro perfil vence. Evite somar os dois eventos. Descartar ou reiniciar o handler dentro de um callback invalida o progresso anterior.

O histórico opcional retém o último valor por perfil e origem na memória. Chame `ClearDuplicateHistory()` ao trocar de usuário ou encerrar o atendimento. Uma suspensão durante uma operação limpa o histórico e uma desconexão observada remove a conexão correspondente. Entre operações o leitor não observa eventos de dispositivo. Evite registrar códigos em logs.

No exemplo, use **Scanner simulator** com o GTIN sintético inicial e `Report`. Execute duas vezes variando a pausa. A janela de 250 ms inclui o tempo para digitar o segundo código. Troque o último dígito por 2 para reproduzir `InvalidFormat`. O relógio é controlado pelo simulador, sem injeção de eventos no sistema.

## Dispositivos e sequências

A captura de gestos devolve `Canceled` para um token já cancelado antes de buscar o dispositivo. Uma conexão obrigatória ausente interrompe a seleção. Com `AllowMatchingDescriptor`, o ID inicial tem preferência até desconectar. A comparação usa `OrdinalIgnoreCase`. Depois da desconexão apenas uma correspondência inequívoca é aceita. Trate `AmbiguousDevice` pedindo uma nova seleção. Depois de validar a calibração, crie o perfil com `original.CreateValidatedProfile("scanner", validacao, politica)` para usar o ID validado. A validação negativa lança `InvalidOperationException`.

Um prefixo adiado pertence à janela e ao teclado que o completaram, mesmo em sessões compartilhadas. Consulte `GetProgress()` para ver estados ativos, passe um `KeyboardDeviceFilter` para selecionar origens ou use `GetProgressSnapshot()` para o formato histórico. Uma tecla sem início correspondente não abre uma nova sessão isolada. Ao atingir 64 sessões ocupadas, consulte `RejectedSessionRequests` ou os contadores agregados `RejectedSequenceSessions` e `RejectedScannerSessions`.

## Inspeção e importação

`Explain` considera a janela, a fase da tecla e a repetição sem executar os comandos. Use a identidade da janela anexada para diagnosticar uma origem real. O ID zero representa uma origem sem janela identificada.

`IKeyboardConflictQueries.FindConflicts` distingue sequências idênticas, prefixos estritos e sequências irmãs. Para incluir as irmãs use `IncludeSharedPrefixes = true`. `TotalCount` e `Counts` cobrem a consulta completa. `MaxResults` limita a materialização, mas a contagem ainda pode exigir comparar todos os pares. Reinicie a paginação se o catálogo mudar. Para obter só as contagens use `GetConflictSummary()`. A consulta histórica `AnalyzeConflicts()` permanece disponível.

1. Passe o JSON a `IKeyboardProfileImport.PreviewImport` e confira `Validation` e `Changes`. A ausência de um comando restaura seu padrão. A gramática aceita o espaço não separável U+00A0 como caractere.
2. Verifique os vínculos externos no contexto da página. Ignore somente os comandos substituídos pelo perfil. O exemplo permite trocar Ctrl+I por Ctrl+L e vice-versa, mas impede assumir Ctrl+S.
3. Após a confirmação, confira novamente os conflitos externos e use `TryApply` na mesma instância. Se a revisão mudou, refaça a prévia. A revisão protege o catálogo de atalhos da instância. Registros externos têm ciclo de vida independente.

## Verificação

Execute os testes do núcleo e do consumidor Windows. Para medir custo e alocações, use `dotnet run -c Release --project GlobalKeyboardCapture.Maui.Benchmarks -- --filter "*SequenceScalingBenchmarks*"`. Compare ambientes equivalentes. A execução curta com `--job dry` valida a matriz, sem estabelecer uma referência estatística. Registre os testes com aparelhos na [matriz de hardware](hardware-matrix.md).
