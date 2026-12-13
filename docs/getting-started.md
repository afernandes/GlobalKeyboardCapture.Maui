# Primeiros passos

Instale o pacote e configure as duas partes obrigatórias no `MauiProgram.cs`: lifecycle nativo e serviços.

Este guia descreve o código da linha 2.x, inclusive alterações em **Unreleased**. A versão abaixo é a versão-alvo do projeto, não uma confirmação de publicação no NuGet. Confira o changelog da versão efetivamente instalada; para validar código ainda não publicado, use o ProjectReference do sample.

```xml
<PackageReference Include="GlobalKeyboardCapture.Maui" Version="2.0.0" />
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
