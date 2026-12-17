# Avaliação da separação do núcleo

## Decisão para a linha 2.x

Manter os tipos públicos em GlobalKeyboardCapture.Maui.dll. O projeto privado eng/GlobalKeyboardCapture.Core.Probe compila os mesmos arquivos do núcleo, handlers e perfis em net10.0 para testes e benchmarks. A referência ao MAUI foi substituída nesse experimento por um despachante que executa imediatamente. O projeto não é empacotável e não é dependência de produção.

Essa separação reduz a duplicação entre os projetos de teste e permite verificar roteamento, cancelamento e protocolos sem workloads. A execução imediata não reproduz afinidade com a thread da interface. Os testes Windows continuam consumindo o assembly MAUI e a aplicação de exemplo exercita os adaptadores nativos.

## Condições para adoção em produção

1. Injetar um despachante com semântica explícita de thread, cancelamento e falha, mantendo os padrões atuais para consumidores MAUI.
2. Compilar um consumidor contra a versão publicada e executar esse binário com a nova composição. Verificar identidade de tipos e encaminhamentos TypeForwardedTo para cada contrato movido, inclusive os usados em XAML.
3. Verificar compatibilidade de pacote, dependências transitivas e instalação com versões mistas. Repetir publicação com trimming e AOT nos destinos reais.
4. Comparar tempo e alocações com o mesmo ambiente. Publicar o núcleo separadamente apenas se houver consumidor independente e benefício medido. Reservar quebras inevitáveis para uma versão principal.
