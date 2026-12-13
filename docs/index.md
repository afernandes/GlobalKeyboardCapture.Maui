# GlobalKeyboardCapture.Maui

Captura de teclado em toda a aplicação para .NET MAUI 10, com handlers tipados, hotkeys, scanner keyboard-wedge, scopes, sequências, diagnostics e metadados do dispositivo de entrada.

O pipeline normal é **app-wide**: recebe teclas enquanto uma janela do aplicativo está ativa. Hotkey realmente global ao sistema operacional é um recurso separado, disponível apenas no Windows por `IGlobalHotkeyService`.

## Plataformas

| Plataforma | Captura app-wide | Teclas de função | Propagação nativa |
|---|---:|---:|---|
| Windows | Sim | F1–F24 | Pode ser interrompida quando `Handled` é respeitado |
| Android | Sim | F1–F12 | O callback original sempre permanece encadeado |
| iOS | Sim, teclado externo | F1–F20 | Observacional; não impede a propagação Apple |
| Mac Catalyst | Sim | F1–F20 | Observacional; não impede a propagação Apple |

Comece em [Primeiros passos](getting-started.md), consulte os guias por cenário e use a <xref:GlobalKeyboardCapture.Maui> para os contratos completos.

Esta documentação acompanha o código 2.x e pode incluir recursos ainda em **Unreleased**. Verifique a versão instalada antes de copiar exemplos. Os [contratos de estabilização](audit-stabilization.md) detalham texto nativo, filas assíncronas, diagnóstico seguro, gravação/replay e migração. A [release](release.md) depende de gates locais e externos; compilação não equivale a validação física.
