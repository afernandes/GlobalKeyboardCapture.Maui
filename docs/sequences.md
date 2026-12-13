# Sequências

`KeySequenceHandler` reconhece gestos ordenados e aplica timeout por registro. O comportamento histórico executa uma sequência curta imediatamente; escolha outra política quando uma sequência puder ser prefixo de outra.

[!code-csharp[Sequences](snippets/ScenarioExamples.cs?name=sequences)]

Políticas:

- `ExecuteImmediately`: executa a curta e ainda permite concluir a longa;
- `PreferLongest`: adia a curta; executa a longa se ela completar, ou a curta após divergência/timeout;
- `RejectAmbiguous`: rejeita o segundo registro com prefixo estrito.

`CancelPendingSequences()` limpa progresso parcial e ações adiadas. `GetProgressSnapshot()` retorna dados imutáveis; `ProgressChanged` é emitido fora do lock e somente agenda trabalho quando possui assinantes.

## Sobreposição e origem

Com `PreferLongest`, a maior sequência já concluída permanece candidata enquanto uma extensão é aguardada: entre A-B, A-B-C e A-B-C-D, concluir A-B-C não perde essa conclusão ao aguardar D. Prefixos repetidos são preservados; em execução imediata, A-A-A pode ocorrer duas vezes em A-A-A-A. O progresso parcial expira mesmo sem uma próxima tecla.

Cada handler mantém uma única sessão vinculada à plataforma, à janela, ao dispositivo e à conexão. Trocar de origem cancela o progresso e a espera por uma sequência mais longa. Ações já reconhecidas e encaminhadas à UI continuam válidas. Para dispositivos simultâneos independentes, crie um handler por dispositivo com filtros de registro. Sem device-id, não há como distinguir teclados da mesma plataforma.

## Cancelamento e execução

Remover uma sequência, suspender captura, desativar um scope, remover o handler ou descartá-lo invalida conclusões ainda aguardando dispatch. Uma ação já iniciada não é abortada. `Execution` permite injetar `IKeyboardDispatcher` e observar falhas em `Execution.Failed`; por padrão, ações são agendadas na main thread MAUI.

Prefira `KeyboardHandlerFactory.CreateSequenceHandler()` para ownership de página e métricas/logging configurados. Não compartilhe a mesma instância entre scopes com lifecycle independente. Consulte os [contratos de estabilização](audit-stabilization.md).
