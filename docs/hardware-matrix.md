# Homologação física

Use códigos sintéticos. Registre commit, modelo, sistema, layout, conexão, resultado esperado e observado e link para evidência sem conteúdo digitado. Execute cada cenário novamente depois de suspender, retomar, desconectar e reconectar. Uma tecla deve produzir um único comando. Leituras de conexões diferentes não podem ser concatenadas.

| Plataforma | Cenário | Critério | Estado |
| --- | --- | --- | --- |
| Windows | ABNT2 e leitor USB, duas janelas | Conferir AltGr, cedilha, numpad e encerramento de uma janela sem interromper a outra | Pendente |
| Android | USB OTG, Bluetooth e teclado físico | Conferir sequência, dispositivo, nova conexão e entrega única após recriar a Activity | Pendente |
| Android comercial | Coletores Zebra e Honeywell em modo teclado | Testar 100 códigos numerados por modelo, Enter e ASCII 29, sem perdas nem duplicatas | Pendente |
| iOS | Teclado externo | Conferir reconexão e política de foco com a propagação nativa | Pendente |
| Mac Catalyst | Dois layouts, símbolos e atalhos | Conferir tradução com Shift e comportamento sem informação de layout | Pendente |

A execução [Firebase](android-device-validation.md) complementa esta matriz com eventos injetados. Anexe o resultado da instrumentação dos dois aparelhos e identifique separadamente cada periférico de bancada.
