# Atalhos configuráveis e calibração do scanner

Este guia descreve o pacote GlobalKeyboardCapture.Maui 2.3.0. Para a versão 2.2.0 publicada, consulte o [guia de captura assíncrona](capture-preview.md).

## Migração da 2.2.0

| Situação | Padrão da 2.3.0 | Como manter o comportamento anterior |
| --- | --- | --- |
| Comandos XAML de páginas visíveis | `Automatic` limita a captura à janela no Windows e Android. A fonte Apple é compartilhada pelo aplicativo. | Defina `RoutingMode="Application"` no binding. |
| Uma rota exclusiva ou com propagação muda durante um código ou uma sequência | `ResetPartialInput` descarta o progresso das origens afetadas. | Configure `options.ScopeInterruption = ScopeInterruptionPolicy.Preserve` após avaliar o risco de juntar entradas de telas distintas. |

Use `RoutingMode="Window"` para exigir isolamento. O comando fica inativo se a plataforma não identificar a janela. Alterar o comando, parâmetro ou gesto de um item atualiza o binding correspondente. Um gesto temporariamente inválido preserva a última combinação válida apenas enquanto o comando e o parâmetro permanecem iguais. Limpar o gesto remove o vínculo direto.

## Remapear um comando

Mantenha `.UseKeyboardHandling()` no builder. Adicione o identificador ao registro já existente de serviços.

~~~csharp
builder.Services.AddKeyboardHandling(options =>
{
    options.Shortcuts.Add("diagnostics.clear", "Ctrl+L");
});
~~~

Na página, declare o namespace `xmlns:keys="clr-namespace:GlobalKeyboardCapture.Maui.Xaml;assembly=GlobalKeyboardCapture.Maui"` e exponha `ClearLogCommand` no contexto de dados.

~~~xml
<keys:Keyboard.Bindings>
    <keys:KeyboardBinding ShortcutId="diagnostics.clear"
                          Command="{Binding ClearLogCommand}" />
</keys:Keyboard.Bindings>
~~~

`ShortcutId` tem precedência sobre `Gesture`. Um identificador desconhecido deixa o vínculo inativo. Injete `KeyGestureReader` e `IKeyboardShortcutService` na página.

~~~csharp
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Handlers;

static async Task<bool> ChangeShortcutAsync(
    KeyGestureReader reader, IKeyboardShortcutService shortcuts, CancellationToken token)
{
    var result = await reader.CaptureAsync(cancellationToken: token);
    return result.Gesture is { } gesture && shortcuts.TryRebind("diagnostics.clear", gesture);
}
~~~

Por padrão, a captura aguarda até dez segundos, ignora repetições e modificadores isolados, e aceita Esc para cancelar. Uma captura exclusiva reserva a rota do aplicativo. Para restringir a captura à janela já conectada no Windows ou Android, passe `new GestureCaptureOptions { Filter = KeyboardPageScope.ForWindow(Window) }`. Cancele a operação ao sair da página.

O serviço de atalhos é compartilhado pelo aplicativo. Salve a cópia de `Export()` por usuário e carregue-a com `TryImport()`. A importação valida o conjunto final e permite trocar dois atalhos na mesma operação. Um identificador desconhecido, gesto inválido ou conflito no catálogo rejeita toda a alteração. Use `Reset()` ao restaurar os padrões. A aplicação também deve conferir atalhos avulsos, sequências e reservas do sistema operacional.

## Calibrar um scanner

Injete `ScannerCalibrationService`. Com a janela ativa, leia códigos de teste usando o mesmo dispositivo e o mesmo terminador, Enter ou Tab. Cada código deve conter pelo menos dois caracteres após o prefixo. A configuração padrão pede dez amostras em até um minuto.

~~~csharp
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Handlers;

static async Task<BarcodeScannerProfile?> SuggestAsync(
    ScannerCalibrationService calibration, CancellationToken token)
{
    var result = await calibration.CalibrateAsync(new ScannerCalibrationOptions
    {
        SampleCount = 5,
        Timeout = TimeSpan.FromSeconds(45)
    }, token);
    return result.Status == GestureCaptureStatus.Success
        ? result.CreateSuggestedProfile("Checkout")
        : null;
}
~~~

O cálculo usa intervalos por caractere, portanto requer eventos individuais com tempos mensuráveis. O resultado inclui média, percentil 95, máximo, comprimento mínimo, terminador e identificador do dispositivo quando disponível. A margem do timeout também considera a espera pelo terminador. A calibração não armazena os códigos. Informe `ExpectedPrefix` apenas se o prefixo for conhecido. Dispositivos misturados, prefixo divergente ou intervalos inconsistentes invalidam a sugestão.

Valide o perfil com outros códigos, comprimentos e digitação manual. A aplicação decide se deve aplicá-lo ao construir um novo leitor. Os leitores existentes conservam sua configuração.

## Registro em lote e interrupções

~~~csharp
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;

static IDisposable RegisterPage(IKeyboardCaptureScope scope, IKeyHandler scanner, IKeyHandler shortcuts)
{
    return scope.RegisterHandlers(batch =>
    {
        batch.Add(scanner, priority: 50);
        batch.Add(shortcuts, priority: 20);
    });
}
~~~

O escopo nativo da biblioteca publica os novos registros em conjunto. Descartar o token remove somente os registros criados pelo lote. A prioridade maior executa primeiro e empates seguem a ordem de inclusão.

Handlers com estado por origem podem implementar `IContextualResettableKeyHandler` e consultar `context.Matches(source)` antes de limpar cada sessão. A leitura assíncrona distingue a expiração de um perfil do prazo da operação. Uma rejeição de perfil não vence outro perfil que aceitou o mesmo quadro. Use um escopo do mesmo serviço que criou o leitor e filtros compatíveis com os perfis. Quando há seleção explícita de scanners e inventário disponível, a desconexão do último dispositivo compatível encerra a leitura.

## Medir o custo de registrar uma página

O benchmark `RegistrationBenchmarks` registra e remove dez handlers sobre 100 ou 1.000 registros existentes. A opção `Indexed` distribui os registros existentes por oito dispositivos. Para reproduzir no diretório da solução, execute o comando a seguir.

~~~powershell
dotnet run --project GlobalKeyboardCapture.Maui.Benchmarks -c Release -- --filter '*RegistrationBenchmarks*' --job short
~~~

Compare `Mean` e `Allocated` entre `Individual` e `Batch` com a mesma contagem e o mesmo valor de `Indexed`. Esse teste mede o custo das alterações no cadastro. Para avaliar a latência de uma tecla, execute os benchmarks de despacho separadamente.
