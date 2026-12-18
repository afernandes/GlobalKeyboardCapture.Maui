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

O workflow reutiliza os arquivos originais do rascunho após verificar SHA-256 e procedência do pacote, símbolos e SBOM para o workflow, tag e commit. Uma release pública, um manifesto incompleto ou uma atestação inválida bloqueia a retomada. Preserve a tag e os arquivos para investigação.

O NuGet assina o pacote publicado. Por isso, o workflow valida a assinatura com `dotnet nuget verify --all` e compara nomes e SHA-256 de cada entrada descompactada, permitindo apenas a adição de `.signature.p7s` ao pacote principal. Os símbolos são comparados separadamente. Divergências bloqueiam a publicação. Mudanças de conteúdo exigem uma nova versão por PR.

Apenas HTTP 404 permite tentar o envio do arquivo ausente. A release fica em rascunho até a confirmação de ambos os arquivos e a publicação do consumidor Android com trimming. Execute `pwsh -File eng/Test-ReleaseRecovery.ps1` para testar a recuperação offline com o GitHub simulado.

A identidade do assembly permanece em `2.0.0.0` na linha compatível 2.x. A versão de arquivo acompanha o pacote. A referência de compatibilidade para a versão 2.5.0 é o pacote 2.4.0. O teste de consumo espera pelo índice de versões e restaura o sample em cache isolado. Somente a ausência da versão no índice ou NU1102 do próprio pacote admite novas tentativas com espera progressiva. O publish usa o resultado desse restore.

## Decisão sobre assinatura

Não será armazenado um certificado PFX no GitHub neste momento. Author signing exige certificado público de code signing, timestamp RFC 3161 e registro prévio do certificado no NuGet.org. Até que esse ativo exista e possua rotação e custódia definidas, a cadeia adotada é:

- autenticação OIDC de curta duração pelo Trusted Publishing;
- provenance e SBOM assinados pelo serviço de attestations do GitHub;
- hashes SHA-256 publicados junto do release;
- assinatura de repositório aplicada pelo feed NuGet.org após a publicação.

Se um certificado adequado for adquirido, a inclusão de `dotnet nuget sign` deve ocorrer antes da geração dos hashes e das attestations, com a chave privada em cofre/HSM e nunca em arquivo versionado.

## Verificação pelo consumidor

Baixe os artefatos do release e confira `SHA256SUMS`. Para provenance, use `gh attestation verify <pacote> --repo afernandes/GlobalKeyboardCapture.Maui`. Depois que o NuGet.org indexar o pacote, `dotnet nuget verify` permite inspecionar sua assinatura de repositório.
