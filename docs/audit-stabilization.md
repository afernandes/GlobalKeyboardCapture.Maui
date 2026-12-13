# Estabilização e novos contratos de captura

## Migração

Os nomes canônicos de `KeyGesture.ToString()` e `KeyEventArgs.ToString()` não mudaram.
`KeyEventArgs.Text` representa o texto produzido pelo layout e não participa da
comparação de atalhos. `null` significa indisponível; vazio significa que o evento
não produziu texto. Android usa Unicode nativo e Windows consulta o layout sem
alterar o buffer de dead keys. Apple continua com translator/cache e fallback HID:
isso **não comprova composição IME nem correção de layout na primeira tecla**.

`IsCapturing` agora exige uma view conectada. `KeyHandlerService.CaptureState`
separa habilitação, número de views e capacidades declaradas pelo adaptador.
Esses dados não substituem prova de entrega de eventos com hardware.

As consultas também são injetáveis por `IKeyboardCaptureStateProvider` e
`IKeyboardBindingInspector`, sem ampliar `IKeyHandlerService`. Consulte a
[decisão de contratos públicos e configuração](public-contracts.md).

As opções de despacho são copiadas na construção. Para mudar captura de key-up,
repetição ou diagnóstico, configure antes de construir a aplicação; não mutacione
o objeto esperando reconfigurar subscriptions nativas já instaladas.

## Scanners simultâneos

Cada combinação plataforma, janela, dispositivo e conexão tem buffers próprios por perfil. O terminador
limpa apenas os perfis aplicáveis que reconhecem aquele terminador. Quando mais de
um perfil aceita a mesma leitura, o primeiro perfil configurado que a valida vence.
Espaço e Shift são aceitos; texto nativo preserva caixa, símbolos e Unicode. A
contagem de tamanho continua em unidades UTF-16, como `string.Length`.

Há no máximo 64 sessões de dispositivo por handler. Sessões expiradas/inativas são
liberadas antes de admitir outra origem; uma leitura ativa não é desalojada para
aceitar um novo dispositivo. Eventos sem device-id compartilham uma sessão por
plataforma e janela. Windows não identifica cada teclado neste pipeline.

Os eventos de scanner continuam síncronos. Falhas de um assinante são reportadas
em `Execution.Failed`, sem impedir os demais assinantes ou a próxima leitura.
Registre scanners antes de atalhos de Enter e use `StopOnHandled` quando a leitura
concluída não deve executar também um comando de tela.

## Sequências e lifecycle

`PreferLongest` conserva a maior sequência concluída enquanto aguarda uma extensão.
Prefixos repetidos usam tabela de falhas; progresso parcial vence mesmo sem outra
tecla. A troca de origem cancela a sessão: teclas de dois dispositivos nunca formam
uma única sequência. Para sequências independentes simultâneas, crie um handler por
dispositivo e use os filtros de registro existentes.

Suspensão, desativação de scope, remoção de handler e descarte cancelam buffers e
trabalho pendente dos handlers que implementam `IResettableKeyHandler`. Ações já
iniciadas não são abortadas. Não compartilhe a mesma instância stateful entre scopes
com lifecycle independente: o reset da instância afeta todos os seus registros.

## Execução assíncrona

Cada registro de `IAsyncKeyHandler` possui uma fila serial limitada por
`AsyncQueueCapacity` (256 por padrão). Ordem é preservada dentro do registro;
registros diferentes podem trabalhar em paralelo. Quando cheia, a fila rejeita o
evento mais novo, não bloqueia input nativo e reporta a razão no diagnóstico.
Não há promessa de entrega sem perdas sob saturação.

Suspender/retirar o registro cancela a execução atual cooperativamente e descarta a
fila pendente. `DisposeAsync` aguarda encerramento dos workers; um handler que ignora
cancelamento pode impedir esse encerramento. Nunca espere esse método dentro do
próprio handler que ele precisa encerrar.

## Atalhos por localização e conflitos

```csharp
var binding = new KeyBinding(KeyGesture.Parse("Ctrl+Enter"), KeyLocation.Numpad);
using var registration = hotkeys.RegisterHotkey(binding, ConfirmOrder);
var conflicts = hotkeys.GetConflicts(binding);
```

Uma localização específica precede um registro genérico do mesmo gesto. Tokens
antigos não removem substituições novas. `TryRegisterHotkey` recusa colisões sem
substituir o registro existente. A consulta cobre o handler; prioridade e filtros
dos registros/scopes continuam definindo participação entre handlers diferentes.
`KeyHandlerService.GetBindingConflicts()` também lista potenciais colisões entre
handlers ativos, com nomes de scope e prioridades. A consulta não presume que
filtros de dispositivos distintos se sobrepõem nem calcula sua interseção; os resultados são candidatos à revisão, não colisões garantidas.

Windows OS-global exige a thread proprietária da janela. Para iniciar de outra
thread, use `RegisterHotkeyAsync` com um `IKeyboardDispatcher` daquela janela.
O adapter valida acesso em vez de fazer espera síncrona que poderia causar deadlock.
F12 não deve ser usado em hotkeys OS-global, pois é reservado pelo Windows ao debugger.

## Diagnóstico, teste e replay

`KeyboardActionDispatcher` permite injetar uma fila determinística de UI e observar
`Failed`. Métricas `keyboard.actions.duration` e `keyboard.actions.errors` representam
callbacks executados; métricas de handler continuam representando despacho.

`IncludeSensitiveDiagnosticData` é falso por padrão: remove gesto, códigos nativos,
flags e identificação do dispositivo. O sample de diagnóstico opta explicitamente
por exibir esses dados; não use o sample para digitar senhas ou dados pessoais.

`KeyboardRecorder` é limitado e somente em memória. Por padrão grava apenas
metadados sem conteúdo; replay de uma gravação redigida é recusado. Para reproduzir
bugs, habilite `includeContent` com consentimento, obtenha um snapshot e use
`KeyboardRecorder.ReplayAsync` contra um handler. Nada é injetado no sistema
operacional; referências nativas não são mantidas. Limpe a gravação após o uso.

Para páginas, prefira `KeyboardHandlerFactory`: as instâncias criadas pertencem ao
chamador, não ficam retidas como transientes descartáveis no contêiner raiz. Cancele
sequências/remova registros ao sair; descarte handlers no encerramento definitivo.

## Gates e limites da evidência

- Testes neutros verificam algoritmos e concorrência sem workload.
- `GlobalKeyboardCapture.Maui.ConsumerTests` referencia o assembly real no Windows.
- `PackageSmokeVersion` troca o ProjectReference do sample por PackageReference;
  o workflow publica esse consumidor Android com trimming após indexação no NuGet.
- Baselines de API falham em erros diferentes de HTTP 404.
- Benchmarks comparam ambiente, tempo e alocações ao último baseline validado;
  primeira execução é bootstrap explícito, não prova de ausência de regressão.
- Mudanças de CPU/runtime/OS exigem revisão, nunca atualização silenciosa de limites.
- Hardware Apple/USB/Bluetooth, Firebase e publicação permanecem gates externos.
