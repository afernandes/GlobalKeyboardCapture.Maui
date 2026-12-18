# Scanner e roteamento na versão 2.5.0

Os exemplos exigem GlobalKeyboardCapture.Maui 2.5.0. Para a versão anterior, consulte o [guia da 2.4.0](capture-24.md).

## Migrar o scanner

Sem configuração adicional, o scanner continua aceitando repetições e deixa a validação de formato desativada. Com `LongestMatch` e delimitadores `!` e `!XY`, a entrada `AB!XCD!` produz `AB` e `XCD` após o prazo da última fronteira. O scanner preserva os horários dos caracteres reprocessados. Confirmar a leitura anterior, por si só, não marca o próximo evento como tratado. O sistema nativo continua recebendo uma decisão por evento, mesmo que ele contenha vários caracteres.

Para mercadorias com identificadores numéricos, configure o perfil antes de criar o handler.

[!code-csharp[Configurar o leitor](snippets/ScenarioExamples.cs?name=scanner25)]

O scanner aplica as regras de prefixo, sufixo e espaços do perfil. Depois executa as transformações na ordem cadastrada, confere o tamanho mínimo, valida o formato e consulta os predicados de `Validators`. O limite máximo também se aplica ao conteúdo bruto e a cada transformação. Retornar nulo ou lançar uma exceção na transformação rejeita a leitura com `TransformationFailed`. Um predicado falso ou com exceção gera `ValidationFailed`. Use funções rápidas, sem E/S, sem estado compartilhado e sem chamar o scanner. A configuração copia as listas, mas compartilha as instâncias das funções.

`Gtin` exige 8, 12, 13 ou 14 dígitos ASCII com dígito verificador módulo 10. Use `Ean8`, `UpcA`, `Ean13` ou `Gtin14` para restringir o comprimento. A validação preserva zeros iniciais. Ela não identifica a simbologia física nem confirma a existência do produto. Trate `Value` e `RawValue` como dados sensíveis.

### Repetições

| Política | Segunda leitura igual dentro do intervalo |
| --- | --- |
| `Allow` | Entrega normal, sem manter histórico |
| `Report` | Entrega com `IsDuplicate` igual a verdadeiro |
| `Ignore` | Consome a leitura sem publicar resultado |
| `Reject` | Publica a rejeição `Duplicate` |

A comparação ordinal usa o último valor transformado de cada perfil e origem. Cada leitura válida reinicia o intervalo, inclusive uma repetição. No limite exato a leitura volta a ser aceita. O padrão é 250 ms. Use nomes de perfil únicos ao habilitar a comparação. O histórico mantém o último valor em memória até substituição ou remoção da sessão. Uma venda pode incluir duas unidades iguais. Prefira `Report` quando precisar dessa distinção.

## Calibrar e acompanhar dispositivos

Colete uma segunda série e consulte `original.Validate(outra)`. O resultado contém `FailureReason`, a maior média por amostra, o maior intervalo incluindo o terminador e o limite sugerido. A validação recusa a própria série. A média pode atingir o limite configurado, enquanto um intervalo individual que atinge o prazo já expira.

A validação usa `RequireSameConnection` por padrão. Em `GestureCaptureOptions` o padrão continua sendo `FollowDeviceId`. Com política estrita e ID selecionado, a captura retorna `Interrupted` se o dispositivo estiver ausente. A geração zero indica ausência de informação de conexão. Use `AllowMatchingDescriptor` somente se o descritor não vazio identificar o equipamento no ambiente. Mudanças no nome de exibição preservam a leitura em andamento.

## Sequências e diagnóstico

`KeyHandlerOptions.SequenceIsolation` ou `KeySequenceHandler.Isolation` aceita `ResetOnSourceChange` por padrão. Use `PerSource` para manter uma sequência por janela e conexão, `PerWindow` para compartilhar entre teclados ou `PerDevice` para compartilhar entre janelas. Sem ID, a separação por dispositivo mantém a janela. Há até 64 sessões por handler. Uma nova origem não substitui uma sessão ocupada.

Resolva `IKeyboardRouting` pelo contêiner e use `Explain(binding, origin)` com o contexto da janela, do foco e do dispositivo. O resultado mostra nível, escopo, prioridade e motivo. `Conditional` ainda depende do comando e do consumo anterior. `UnknownHandler` indica comportamento personalizado. A consulta não executa comandos.

`IKeyboardHealthDetails.GetDetailedSnapshot()` agrega rejeições por motivo e interrupções por registro, sem valores lidos ou identificadores de dispositivo. A capacidade indicada é por fila assíncrona. Contadores concorrentes podem avançar entre leituras.

## Transferir atalhos

[!code-csharp[Serializar e ativar](snippets/ScenarioExamples.cs?name=shortcuts25)]

O esquema 1 contém `schemaVersion`, `id`, `name` e `shortcuts`. Um documento com a mesma estrutura sem versão é interpretado como versão 1. Propriedades duplicadas, campos extras e versões desconhecidas são recusados. A ativação verifica comandos, gestos e conflitos antes de trocar o conjunto inteiro. Comandos omitidos voltam aos padrões. A aplicação escolhe o armazenamento e verifica a identidade do usuário. No exemplo, selecione um perfil, edite um dos dois comandos e use **Export JSON** ou **Import JSON**. A importação exige o ID do perfil selecionado.

## Reproduzir a validação

Execute os [testes e a verificação de pacote](release.md). A suíte cobre as 2.048 partições de `AB!XCD!XYEF!` em eventos. Para medir o índice já carregado, as fronteiras sobrepostas e as sequências isoladas, execute na raiz do projeto.

```powershell
dotnet run --project GlobalKeyboardCapture.Maui.Benchmarks -c Release -- --filter "*Capture250Benchmarks*" "*ConflictAnalysisBenchmarks*" --job short
```

A execução curta de desenvolvimento no Windows alocou 32 bytes por consulta de conflitos com mil e dez mil atalhos distintos. A medição exclui a construção inicial do índice e usa um catálogo estável sem conflitos. Alterações nos atalhos invalidam o índice. Compare na mesma máquina antes de definir limites de desempenho. Testes com relógio simulado e compilação multiplataforma ainda exigem complementação com equipamentos físicos.
