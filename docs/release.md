# Processo de release

O workflow `release.yml` é a única rota suportada para publicar a linha 2.x. Ele é acionado por uma tag `vX.Y.Z`, aceita somente um commit contido em `main` e exige que a tag corresponda a `CurrentVersion` no projeto da biblioteca.

## Configuração única no NuGet.org

Cadastre uma policy de **Trusted Publishing** na conta `AndersonN` com estes valores:

- proprietário: `afernandes`;
- repositório: `GlobalKeyboardCapture.Maui`;
- workflow: `release.yml`;
- environment: `release`.

Confirme no GitHub que o environment `release` existe e exige a aprovação do mantenedor antes da publicação. O estado remoto e a policy do NuGet precisam ser verificados pelo mantenedor; a configuração no código não comprova sua disponibilidade. Não é necessário armazenar uma API key de longa duração.

## Ordem segura

1. concluir as validações físicas indicadas no `ROADMAP.md`;
2. atualizar `CurrentVersion`, changelog e `PublicApiBaselineVersion` quando aplicável, no PR;
3. aprovar e mergear o PR em `main`;
4. aguardar todos os checks: o workflow exige uma execução bem-sucedida de `ci.yml` em `main` para o SHA exato da tag;
5. criar e enviar a tag correspondente;
6. aprovar o environment `release`;
7. acompanhar a criação do draft, publicação no NuGet, smoke test e publicação final do GitHub Release.

O workflow gera `.nupkg`, `.snupkg`, SBOM SPDX 2.2, `SHA256SUMS`, provenance SLSA e attestation do SBOM. O GitHub Release permanece em draft até o pacote aparecer no flat container do NuGet e o sample real ser publicado para Android com trimming usando `PackageSmokeVersion` como PackageReference, sem ProjectReference da biblioteca. Restore isolado não satisfaz esse gate.

## Falhas e retomada

Baseline de API ausente só é aceito em HTTP 404; falhas de rede/autorização não significam ausência. Corrija a causa antes de tentar novamente.

Se a versão já estiver publicada, o retry compara o SHA-256 do pacote remoto com o pacote local. Divergência bloqueia a retomada. Não mova a tag, sobrescreva artefatos publicados nem tente substituir uma versão NuGet. Investigue a divergência e, se houver mudança de conteúdo, prepare uma nova versão por PR.

Um draft existente pode ser atualizado; uma release já pública é recusada. Falhas posteriores à publicação no NuGet não desfazem o pacote: corrija o gate e retome apenas quando a identidade dos artefatos estiver preservada. Publicar o consumidor não substitui validação física nem execução Apple. Os gates externos continuam no [roadmap do repositório](https://github.com/afernandes/GlobalKeyboardCapture.Maui/blob/main/ROADMAP.md).

## Decisão sobre assinatura

Não será armazenado um certificado PFX no GitHub neste momento. Author signing exige certificado público de code signing, timestamp RFC 3161 e registro prévio do certificado no NuGet.org. Até que esse ativo exista e possua rotação e custódia definidas, a cadeia adotada é:

- autenticação OIDC de curta duração pelo Trusted Publishing;
- provenance e SBOM assinados pelo serviço de attestations do GitHub;
- hashes SHA-256 publicados junto do release;
- assinatura de repositório aplicada pelo feed NuGet.org após a publicação.

Se um certificado adequado for adquirido, a inclusão de `dotnet nuget sign` deve ocorrer antes da geração dos hashes e das attestations, com a chave privada em cofre/HSM e nunca em arquivo versionado.

## Verificação pelo consumidor

Baixe os artefatos do release e confira `SHA256SUMS`. Para provenance, use `gh attestation verify <pacote> --repo afernandes/GlobalKeyboardCapture.Maui`. Depois que o NuGet.org indexar o pacote, `dotnet nuget verify` permite inspecionar sua assinatura de repositório.
