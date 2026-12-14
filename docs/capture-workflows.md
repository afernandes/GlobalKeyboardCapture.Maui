# Captura por tela, comandos e protocolos

Estas APIs pertencem ao código em desenvolvimento da linha 2.x. Configure o pipeline com `.UseKeyboardHandling()` e `.AddKeyboardHandling(...)`. Os exemplos usam os namespaces `GlobalKeyboardCapture.Maui.Configuration`, `GlobalKeyboardCapture.Maui.Core.Execution` e `GlobalKeyboardCapture.Maui.Handlers`.

## Telas, foco e janelas

Crie um `KeyboardPageScope` na thread de UI e guarde a instância durante a vida da página. Ao descartar o escopo, os handlers continuam pertencendo ao chamador. A página pode reaparecer sem precisar registrar os comandos outra vez.

```csharp
var scope = new KeyboardPageScope(service, page, "Checkout");
scope.IgnoreWhileFocused(searchEntry);
scope.IgnoreWhileFocused(passwordEntry);
scope.RegisterHandler(scanner, priority: 50);
scope.RegisterHandler(hotkeys);
```

O escopo acompanha Appearing, Disappearing e descarregamento. O controle manual por `IsEnabled` respeita as restrições de visibilidade e foco. Chame `scope.Dispose()` quando a página for encerrada definitivamente. Para excluir todos os handlers de uma tela durante a edição, registre os controles com `IgnoreWhileFocused`. Essa opção funciona também em plataformas Apple.

No Windows e Android, use `isolateWindow: true` quando a página já tiver uma janela conectada. Também é possível usar `service.CreateScope(KeyboardPageScope.ForWindow(window), "Checkout")`. Recrie esse filtro quando a janela nativa for substituída. A identidade é local ao processo. Apple usa uma origem compartilhada e recusa o filtro explícito por janela.

O filtro global `options.FocusPolicy` aceita `Always` (padrão), `IgnoreTextInput` e `IgnorePasswordInput`. Windows reconhece TextBox, RichEditBox e PasswordBox. Android verifica EditText. Foco desconhecido passa pelo filtro. Controles personalizados, WebView e o teclado coalescido Apple podem não informar a categoria. Para dados sensíveis, suspenda a captura explicitamente e mantenha o diagnóstico de conteúdo desativado. Atalhos globais do Windows são independentes desse filtro.

## Comandos e concorrência

```csharp
var commandToken = hotkeys.RegisterCommand("F2", viewModel.SearchCommand);
var refreshToken = hotkeys.RegisterHotkeyAsync(
    "F5", viewModel.RefreshAsync, KeyboardConcurrencyPolicy.KeepLatest);
```

O comando recebe um parâmetro opcional. Se CanExecute retornar falso, a tecla passa adiante por padrão. Use `consumeWhenDisabled: true` para consumi-la mesmo assim. O handler revalida CanExecute antes de executar. A decisão inicial acontece na thread de entrada e precisa ser rápida e segura nessa thread.

A função assíncrona recebe um CancellationToken e retorna Task. O dispatcher inicia a função e o handler consome a tecla de forma síncrona. Observe `Execution.Failed` para erros. Descarte os tokens para remover registros. Reset, substituição e remoção solicitam cancelamento cooperativo e descartam pendências.

| Política | Chamadas repetidas |
|---|---|
| IgnoreWhileRunning | Ignora enquanto houver execução ativa. É o padrão. |
| CancelPrevious | Solicita cancelamento e inicia a nova chamada. Pode haver sobreposição. |
| Queue | Serializa até 32 pendências por padrão. O excesso gera falha observável. |
| Parallel | Permite concorrência sem limite local. |
| KeepLatest | Mantém uma única chamada pendente. |

As políticas se aplicam a cada atalho registrado. O descarte assíncrono do serviço aguarda os workers de IAsyncKeyHandler, inclusive os em remoção. Uma função de atalho que ignora o cancelamento pode continuar. Não aguarde o descarte do serviço dentro de seu próprio worker.

## Scanner

```csharp
var profile = new BarcodeScannerProfile("Warehouse")
{
    StartCharacter = '\u0002',
    EndDelimiter = "\r\n",
    MinLength = 3,
    MaxLength = 128
};
options.BarcodeProfiles.Add(profile);
```

O início opcional descarta entradas anteriores ao marcador. O delimitador final substitui as teclas e os caracteres terminadores do perfil e pode atravessar vários eventos. Para STX/ETX, use `EndDelimiter = "\u0003"`. Para finalizar por tamanho, use `FixedLength` em unidades UTF-16 sem EndDelimiter. Limpe TerminatorKeys se não quiser aceitar também o Enter padrão. Esses controles precisam ser produzidos pelo dispositivo como texto. Combinações com Ctrl, Alt e Meta permanecem excluídas.

Teclas lógicas configuradas têm precedência. Para caracteres, o scanner usa Text e só recorre a Character ou espaço quando Text é nulo. Texto vazio não produz caractere. Um evento pode gerar várias leituras. Em cada posição, o primeiro perfil válido vence. As sessões separam plataforma, janela, dispositivo e conexão. A sequência mantém uma sessão por handler e descarta progresso parcial quando muda a origem. Ações já reconhecidas sobrevivem à troca.

`ScanRejected` informa perfil, janela e motivo sem conteúdo digitado. Os motivos incluem tamanho insuficiente, excesso, timeout, prefixo ou sufixo ausente, velocidade e limite de sessões. O timeout é observado na próxima entrada ou limpeza de sessões. As rejeições são por perfil e podem coexistir com a aceitação de outro perfil. Assinantes são síncronos e devem retornar rapidamente.

## Dispositivos

Injete `IKeyboardDeviceService`, consulte `IsSupported` e leia `Devices`. No Android, o monitor acompanha dispositivos com fonte de teclado e emite DeviceConnected, DeviceDisconnected e DeviceChanged. Remova os assinantes ao sair da tela. O ConnectionId muda quando o mesmo ID retorna após desconexão. Use DeviceDescriptor no perfil para restringir a origem quando o fabricante fornecer um descritor adequado. Esses dados servem para roteamento e não comprovam identidade.

Nas demais plataformas o inventário é vazio e IsSupported é falso. A captura comum permanece disponível. Valide os perfis em leitores reais, inclusive reconexões USB/Bluetooth, mudança de layout, foco e troca de janela.

## Interrupção de entrada e ciclo de vida

Na versão em desenvolvimento, configure a política durante o registro.

```csharp
builder.Services.AddKeyboardHandling(options =>
{
    options.FocusPolicy = KeyboardFocusPolicy.IgnorePasswordInput;
    options.FocusInterruption = FocusInterruptionPolicy.ResetPartialInput;
});
```

O padrão `Preserve` mantém o progresso quando um evento é ignorado por foco. Com `ResetPartialInput`, o primeiro evento excluído descarta leituras parciais e sequências pendentes da mesma origem. Mudar o foco sem gerar um evento de teclado não dispara a limpeza. A política depende da classificação de foco informada pela plataforma.

Ao encerrar o último vínculo de uma janela identificada, o serviço invalida ações enfileiradas e sinaliza cancelamento ao código assíncrono em execução. O callback precisa observar o token para interromper trabalho já iniciado. Para eventos sem identificação de janela, a validade termina quando o último vínculo da aplicação é removido.

A configuração é validada e copiada durante o registro. Alterações posteriores à instância pública de opções ou a seus perfis não reconfiguram os handlers. As políticas assíncronas `Queue` e `KeepLatest` descartam pendências quando o dispatcher rejeita o reagendamento e notificam `Execution.Failed`. A próxima entrada pode iniciar outra operação.
