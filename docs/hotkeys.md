# Hotkeys

Prefira `KeyGesture` e `KeyboardKey`; a API textual continua disponível e normaliza aliases históricos.

[!code-csharp[Hotkeys](snippets/ScenarioExamples.cs?name=hotkeys)]

`HotkeyHandler` é app-wide, não OS-global. Para uma combinação disponível mesmo com outra aplicação em foco, use `IGlobalHotkeyService`; atualmente somente Windows informa `IsSupported == true`.

O token retornado remove exatamente o registro que o criou. Um token antigo não remove uma substituição mais recente da mesma combinação.

## Localização e conflitos

`KeyBinding` combina um gesto com uma localização opcional. Para distinguir Enter numérico, use `new KeyBinding(KeyGesture.Parse("Ctrl+Enter"), KeyLocation.Numpad)` com `RegisterHotkey`. Uma localização específica precede a genérica do mesmo gesto.

`GetConflicts(binding)` consulta colisões locais; `TryRegisterHotkey(binding, action, out token)` recusa sobreposição sem substituir registros. No serviço concreto, `KeyHandlerService.GetBindingConflicts()` lista potenciais conflitos entre handlers ativos, com scope e prioridade. Não calcula a interseção dos filtros de dispositivo; cabe ao consumidor decidir se os candidatos podem receber o mesmo evento. Essa consulta não faz parte de `IKeyHandlerService`.

Para consumidores desacoplados, injete `IKeyboardBindingInspector` (`Core.Execution`), registrado sobre o mesmo singleton do pipeline. Veja a [decisão de contratos públicos](public-contracts.md).

Remoção, substituição ou reset invalida callbacks ainda na fila de UI. `Execution.Failed` reporta exceções das ações; ações já iniciadas não são abortadas.

## Windows OS-global

Verifique `IsSupported` e `IsAttached`. Operações síncronas de registro, remoção e limpeza exigem a thread proprietária da janela. De outra thread, use a extensão `RegisterHotkeyAsync` com um `IKeyboardDispatcher` dessa janela. O descarte do token fora dela agenda a remoção nativa, sem aguardar sua conclusão.

Combinações podem estar ocupadas ou reservadas pelo sistema. O harness usa Ctrl+Alt+F6; não use F12 para o teste OS-global. Isso não altera o suporte app-wide a F12. Registre e descarte cada atalho conforme o lifecycle do seu proprietário.
