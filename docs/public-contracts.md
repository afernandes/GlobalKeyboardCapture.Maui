# ADR: consultas segregadas e configuração de captura

**Estado:** implementada localmente, sujeita à revisão do PR.
**Data:** 11/09/2026.
**Responsável pela aprovação:** mantenedor do projeto.

## Contexto

Estado detalhado e conflitos estavam disponíveis apenas em `KeyHandlerService`, exigindo cast ou dependência da implementação. A interface principal também pode ser implementada por consumidores; ampliá-la com novos membros obrigatórios quebraria essas implementações.

## Decisão

Adicionar `IKeyboardCaptureStateProvider` e `IKeyboardBindingInspector` em `Core.Execution`. Ambos são contratos de consulta, sem controle de lifecycle. `AddKeyboardHandling()` registra as duas interfaces, `IKeyHandlerService` e o concreto sobre o mesmo singleton. Os métodos concretos continuam disponíveis e `IKeyHandlerService` não ganhou membros obrigatórios.

O estado é um snapshot e as capacidades são declaradas, não prova de funcionamento físico. Conflitos são candidatos entre registros ativos, sem cálculo de interseção de filtros. Não use essas consultas no hot path de cada tecla.

## Alternativas e consequências

- Ampliar a interface principal: descoberta simples, mas quebra implementações externas e mistura consulta com comandos.
- Exigir o concreto: sem novos contratos, mas consumidores precisam conhecer a implementação.
- Interfaces segregadas (adotado): permitem injeção direta e doubles pequenos; adicionam dois tipos à API pública.

Quem substitui a implementação padrão no DI deve substituir também os contratos de consulta, se quiser que reflitam seu pipeline customizado. Os aliases padrão referenciam o singleton `KeyHandlerService`, não um serviço alternativo registrado posteriormente.

## Configuração

Opções de despacho e adaptadores são capturadas na construção; perfis de scanner são copiados ao construir cada handler. Registros, scopes e suspensão continuam dinâmicos. Alterar o objeto de opções não reinstala fontes nativas. Reconfiguração dinâmica de key-up, repetição e diagnóstico não é adicionada nesta versão: exigiria coordenação explícita de eventos e rebind.

## Validação e pendências

- Teste contra assembly real confirma identidade dos aliases de DI e descarte assíncrono do provider.
- Teste neutro cobre snapshots e 1.000 ciclos de attach/detach, scopes e suspensão.
- Exemplo de página do README tem fonte em `snippets/CheckoutPage.cs`, compilado em cada build do sample; teste neutro exige igualdade textual com o README.
- Stress de fila cobre 100 ciclos de saturação, cancelamento cooperativo e rejeição após encerramento.
- Esses testes não são medição de heap, prova de ausência de vazamento nativo ou validação física.

## Evolução posterior

Métricas de profundidade/espera da fila, diagnóstico guiado no sample, bindings configuráveis e perfis persistidos permanecem propostas separadas. A publicação desta estabilização não depende dessas features; dependências externas continuam no roadmap.
