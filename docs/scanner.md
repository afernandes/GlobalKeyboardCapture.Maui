# Scanner keyboard-wedge

Um scanner keyboard-wedge se apresenta como teclado. Configure framing, velocidade, tamanho e dispositivo em `BarcodeScannerProfile`.

[!code-csharp[Scanner](snippets/ScenarioExamples.cs?name=scanner)]

Use `ScanCompleted` quando precisar de profile, valor bruto, duração e `KeyboardDeviceInfo`. `BarcodeScanned` mantém o evento textual compatível com a linha 1.x.

## Texto, framing e limites

`KeyEventArgs.Text` preserva texto nativo, caixa e Unicode. `null` permite fallback para `Character`/Space; string vazia significa que a tecla não produziu texto. Shift e espaço são aceitos; Ctrl, Alt e Windows/Meta são rejeitados, inclusive combinações AltGr expostas como Ctrl/Alt. Não presuma suporte a composição IME ou framing gerado com modificadores de controle.

Prefixos e sufixos são textos literais: `"STX"` representa três letras, não o caractere de controle STX. Configure o protocolo realmente emitido pelo scanner. Perfis são copiados na construção do handler; alterar a configuração depois não modifica uma leitura ativa.

Tamanhos são medidos em unidades UTF-16 (`string.Length`), não em grafemas. Após overflow, o restante do frame é descartado até terminador, timeout ou reset. Isso evita aceitar o final de uma leitura truncada como outro código válido.

No Android, o scanner com relógio padrão mede os intervalos pelo horário nativo de cada tecla. Assim, atrasos da interface não simulam pausas do leitor. Eventos sem horário nativo, replay e relógios personalizados usam o instante de processamento.

## Dispositivos e perfis simultâneos

Cada combinação de plataforma, janela, dispositivo e conexão possui buffers independentes por perfil. Há no máximo 64 sessões por handler; sessões inativas/expiradas podem ceder espaço, mas uma leitura ativa não é desalojada para admitir outra origem. Eventos sem identificação compartilham uma sessão por plataforma e janela.

Um terminador pode ser texto para outro protocolo. Por padrão, vence o primeiro perfil válido na mesma fronteira. Na versão 2.4, uma leitura de tamanho fixo pode reservar o delimitador seguinte para evitar duplicação. Consulte [políticas de arbitragem e progresso](capture-24.md).

## Eventos e lifecycle

`ScanCompleted` e `BarcodeScanned` são síncronos. Agende mudanças de UI com `MainThread.BeginInvokeOnMainThread`; para I/O demorado, encaminhe o resultado para um fluxo assíncrono controlado. Falhas de assinantes são isoladas e reportadas em `Execution.Failed`. Evite assinantes `async void`, cujas exceções após um `await` não podem ser isoladas pela chamada síncrona.

Remova subscriptions ao sair da tela. `ResetInput()` cancela buffers; o serviço também reseta handlers ao suspender/desativar/remover registros. Valide em hardware real porque firmware, terminadores e `DeviceId` variam por fabricante e conexão USB/Bluetooth.
