# Perfis, calibração e diagnóstico na versão 2.4.0

Este guia cobre as mudanças desde a [versão 2.3.0](capture-23.md).

## Escolha uma política para o scanner

Configure `KeyHandlerOptions.ScannerMatchPolicy` antes de criar o handler ou o leitor. Prefira separar os dispositivos por filtro sempre que possível. Com perfis sobrepostos, a mesma entrada pode ter interpretações diferentes.

| Política | Quando usar |
| --- | --- |
| `FirstValid` (padrão) | O primeiro perfil válido na ordem de configuração vence na mesma fronteira. Um delimitador adicional compatível pode ser consumido após o tamanho fixo. |
| `HighestPriority` | A maior `BarcodeScannerProfile.Priority` vence na mesma fronteira. Empates seguem a ordem de configuração. |
| `LongestMatch` | Com delimitadores como `!` e `!!`, aguarde a extensão. Se ela não chegar, use o resultado curto após o prazo entre caracteres. |
| `Independent` | Receba resultados de cada perfil. Uma entrada pode gerar vários eventos. |

Por exemplo, com tamanho fixo 3 e um segundo perfil terminado em `!`, a entrada `ABC!DEF!` gera dois códigos por padrão. Se o caractere inicial do código seguinte também puder ser o delimitador opcional, separe os dispositivos ou escolha protocolos inequívocos. A arbitragem é local ao handler e à origem. Dois leitores independentes podem receber a mesma entrada.

Assine `ProgressChanged` de `BarcodeHandler` ou de `BarcodeReader` antes da operação. O progresso informa estágio, quantidade e origem disponível, sem o código. Use `ScanCompleted` ou o resultado do leitor para obter o conteúdo. Atualize a interface na thread principal. O tempo de espera de uma leitura deve comportar a resolução do delimitador.

## Troque as preferências do usuário

Cadastre `diagnostics.clear` nos atalhos padrão com `options.Shortcuts.Add("diagnostics.clear", "Ctrl+L")`. Injete `IKeyboardShortcutProfiles` após configurar a captura.

[!code-csharp[Ativar perfil](snippets/ScenarioExamples.cs?name=profiles24)]

`TryActivate` começa nos padrões, verifica todas as alterações e troca o conjunto de uma vez. Consulte `Issues` quando `Success` for falso. `Validate` simula a ativação. `TryImport` continua alterando apenas as chaves fornecidas. O aplicativo controla a identidade do usuário e a persistência de `ExportProfile` (esquema 1). A ativação vale para o serviço compartilhado. O exemplo guarda dois perfis em memória durante a vida do editor.

Use `IKeyboardBindingCatalog.FindBindings` para inspecionar um gesto e prefixos de sequências antes de confirmar uma edição. `AnalyzeConflicts(origin)` restringe a análise aos filtros e à rota da origem. Sem uma origem, o catálogo indica sobreposições possíveis entre filtros compatíveis. Predicados dinâmicos e o resultado real de cada comando ainda dependem da execução.

## Calibre o scanner e valide a sugestão

[!code-csharp[Coleta e validação](snippets/ScenarioExamples.cs?name=calibration24)]

Use duas séries de códigos de teste diferentes do mesmo aparelho e termine cada código com Enter ou Tab. A calibração precisa de eventos individuais para medir intervalos. Um texto inteiro colado em um evento não fornece essa informação. `Text` tem prioridade sobre `Character` e um texto vazio não produz caractere.

O progresso distingue amostras aceitas e descartadas. O padrão de `MaxDiscardedSamples` é zero. Uma mudança de origem invalida a coleta. Verifique mediana, P95, P99, tamanhos e intervalos antes de adotar a sugestão. A validação usa as margens da primeira coleta e não altera perfis ativos.

Para captura de gesto e calibração, `AllowIndependent` permite filtros disjuntos, `RejectIfBusy` exige o serviço livre e `CancelPrevious` cancela pedidos sobrepostos. Trate `Busy`, `Interrupted`, cancelamento e tempo esgotado antes de aplicar preferências. Uma leitura de código de barras continua tendo o limite de uma operação por leitor.

## Observe o estado da captura

Consulte `IKeyboardHealth.GetSnapshot()` para ver janelas, escopos, registros, filas assíncronas, descartes, leituras, rejeições e os últimos horários UTC. As contagens pertencem ao serviço e não armazenam conteúdo das teclas. Uma rejeição descreve um diagnóstico de perfil. Ela pode ocorrer na mesma entrada que outro perfil aceitou.

Ao migrar, conserve o token do primeiro registro. Descartar o token de um registro duplicado não remove o original. Ações pendentes associadas a uma origem interrompida podem ser canceladas. Uma falha de agendamento antes da execução deixa a tecla disponível para o próximo handler. Use `KeyboardActionDispatcher.TryDispatch` para consultar a aceitação do agendamento. Um retorno positivo não garante que a ação terminou com sucesso.

## Valide antes da implantação

No exemplo, capture um novo atalho, confirme a mudança, alterne entre os perfis e restaure os padrões. Cancele a calibração com Esc e depois repita a coleta com o dispositivo físico. Registre os resultados na [matriz de homologação](hardware-matrix.md). A [validação de release](release.md) inclui o pacote e os consumidores.
