# Primeiros passos

Instale o pacote e configure as duas partes obrigatórias no `MauiProgram.cs`: lifecycle nativo e serviços.

Este guia usa o [pacote 2.3.0](https://www.nuget.org/packages/GlobalKeyboardCapture.Maui/2.3.0). Se ocorrer NU1605 por uma referência anterior a Microsoft.Maui.Controls, atualize a referência direta ou central para 10.0.100 ou posterior na linha MAUI 10. Consulte também a [migração da 2.2.0](capture-23.md).

```xml
<PackageReference Include="GlobalKeyboardCapture.Maui" Version="2.3.0" />
```

```csharp
builder
    .UseMauiApp<App>()
    .UseKeyboardHandling();

builder.Services.AddKeyboardHandling(options =>
{
    options.CaptureKeyUp = false;
    options.AllowKeyRepeat = false;
    options.EnableDiagnostics = false;
    options.EnableMetrics = false;
});
```

Injete `IKeyHandlerService`, crie um scope no ciclo de vida da página e registre os handlers necessários. Descarte o scope em `OnDisappearing`; todos os tokens pertencentes a ele serão removidos de forma idempotente.

Injete também `KeyboardHandlerFactory` e crie os handlers da página com `CreateBarcodeHandler()`, `CreateHotkeyHandler()` ou `CreateSequenceHandler()`. O chamador é proprietário dessas instâncias; o scope controla somente seus registros. Remova subscriptions e trabalho pendente ao sair e descarte os handlers no encerramento definitivo, não a cada saída se a mesma página será reutilizada. Não compartilhe handlers stateful entre scopes independentes.

```csharp
_scope = keyHandlerService.CreateScope("Checkout");
_scope.RegisterHandler(barcodeHandler, priority: 100);
_scope.RegisterHandler(hotkeyHandler, priority: 50);
```

Para campos de texto, suspenda a captura enquanto houver foco com `SuspendCapture()` e descarte o token ao perder foco. Consulte o [sample diagnóstico](https://github.com/afernandes/GlobalKeyboardCapture.Maui/tree/main/GlobalKeyboardCapture.Maui.Sample) para um fluxo completo.
