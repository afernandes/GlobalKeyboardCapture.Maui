# Captura assíncrona, escopos e XAML

Estes exemplos usam o pacote GlobalKeyboardCapture.Maui 2.2.0. A aplicação continua registrando UseKeyboardHandling e AddKeyboardHandling conforme os [primeiros passos](getting-started.md). Configure os [perfis](scanner.md) antes de criar o leitor.

## Ler um código ou acompanhar uma fila

Injete GlobalKeyboardCapture.Maui.Handlers.BarcodeReader na página. O registro é transitório e cada instância admite uma operação por vez. Inicie a leitura após o vínculo com a janela. O leitor já instala seu próprio handler. Outro handler com prioridade superior pode consumir a mesma entrada.

~~~csharp
using GlobalKeyboardCapture.Maui.Handlers;

static async Task<string?> ReadCodeAsync(BarcodeReader reader, CancellationToken token)
{
    var result = await reader.ReadAsync(TimeSpan.FromSeconds(5), token);
    return result.IsSuccess ? result.Value : null;
}

static async Task MonitorAsync(BarcodeReader reader, Action<BarcodeReadResult> observe,
    CancellationToken token)
{
    await foreach (var result in reader.ReadAllAsync(token, capacity: 64))
        observe(result);
}
~~~

| Status | Ação do consumidor |
| --- | --- |
| Success | Consumir Scan e Value. Preservar Scan.RawValue para decodificação posterior. |
| Rejected | Inspecionar Rejection sem registrar o valor. O fluxo contínuo segue ativo. |
| Timeout | O prazo da leitura individual expirou. |
| Canceled | O token foi cancelado. Descartar o estado parcial. |
| ScopeEnded | O escopo expirou ou foi desativado. Reabrir ao voltar à tela. |
| DeviceDisconnected | O serviço de dispositivos detectou a desconexão do leitor selecionado. |
| Unavailable | Conferir o vínculo da janela e o estado de captura. |
| Overflow | A fila encheu. Após entregar os itens já aceitos, o leitor encerra. Conferir o último código confirmado antes de retomar. |

O produtor usa TryWrite e nunca espera espaço na fila. Interromper o await foreach com break libera o registro. Cancele o token no desaparecimento da página. Quando a leitura precisa respeitar um escopo ou um dispositivo específico, passe o serviço de dispositivos, o escopo e o filtro ao construtor.

## Roteamento de um diálogo

~~~csharp
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Handlers;

static async Task<BarcodeReadResult> ReadInDialogAsync(IKeyHandlerService service,
    KeyHandlerOptions options, IKeyboardDeviceService devices, int deviceId, CancellationToken token)
{
    var filter = new KeyboardDeviceFilter(deviceId);
    using var page = service.CreateScope(filter, "Checkout");
    using var dialog = page.CreateChildScope("Scan", CaptureScopeMode.Exclusive);
    var reader = new BarcodeReader(service, options, devices, dialog, filter);
    return await reader.ReadAsync(TimeSpan.FromSeconds(10), token);
}
~~~

Shared preserva a prioridade global. Disabled inicia desativado e passa a compartilhar a fila quando habilitado. Exclusive reserva a entrada correspondente para a subárvore, mesmo se estiver vazia. Bubble tenta primeiro a subárvore e depois seus ancestrais até que alguém consuma a entrada. O escopo compatível mais recente de cada modo tem precedência. Os filtros dos pais continuam valendo. O descarte do pai encerra os filhos.

## Comandos XAML

Adicione o namespace abaixo ao ContentPage e declare os comandos antes do conteúdo. O contexto da página deve expor ClearLogCommand como ICommand.

~~~xml
<ContentPage xmlns="http://schemas.microsoft.com/dotnet/2021/maui"
             xmlns:keys="clr-namespace:GlobalKeyboardCapture.Maui.Xaml;assembly=GlobalKeyboardCapture.Maui">
    <keys:Keyboard.Bindings>
        <keys:KeyboardBinding Gesture="Ctrl+L" Priority="20" Command="{Binding ClearLogCommand}" />
    </keys:Keyboard.Bindings>
    <Label Text="Ctrl+L para limpar" />
</ContentPage>
~~~

Cada página mantém sua própria coleção. A navegação e o descarregamento liberam os registros. A troca do contexto ou dos comandos reconstrói o escopo. Use o painel do exemplo para conferir atalhos e conflitos, medir latência e exportar contadores agregados. Ative a exibição de caracteres apenas com dados sintéticos. O reconhecimento de campos protegidos depende da plataforma.

## Extensões experimentais

Os projetos separados GlobalKeyboardCapture.Generators e GlobalKeyboardCapture.GS1 são opcionais. Empacote localmente com dotnet pack -c Release no diretório de cada projeto. O primeiro adiciona KeyboardShortcut e RegisterKeyboardShortcuts em classes parciais. O segundo interpreta o texto bruto com new Gs1Parser().Parse(scan.RawValue). Verifique IsValid antes de consumir campos. O perfil exige o AI 01 e aceita 10, 17 e 21. O leitor precisa enviar ASCII 29 entre campos variáveis e os campos seguintes. Consulte o [dicionário de sintaxe GS1](https://github.com/gs1/gs1-syntax-dictionary).
