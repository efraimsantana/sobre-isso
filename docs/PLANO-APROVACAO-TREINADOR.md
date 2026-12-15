# Plano — Cadastro como atleta + solicitação e aprovação de treinador

> Status: decisões fechadas (2026-12-15). Muda a regra do `PLANO.md` §1 ("cadastro de treinador é **livre**, sem aprovação") e §4.1 / §10.2.

## 1. Objetivo

Hoje qualquer pessoa vira treinador sozinha, em dois lugares:

- **Cadastro** (`Pages/Account/Register.cshtml.cs`): o seletor `PapelCadastro` (Atleta / Treinador / Ambos) dá o papel `Coach` e cria o `CoachProfile` na hora.
- **Perfil** (`Pages/Account/Profile.cshtml.cs` → `OnPostAtivarTreinadorAsync` → `PerfilService.AtivarTreinadorAsync`): botão "Ative o perfil de treinador — é livre, sem aprovação".

Novo fluxo:

1. Todo mundo se cadastra **como atleta** (sem escolha de papel).
2. No perfil, o atleta **solicita ser treinador** e preenche bio, CREF, modalidades e especialidades.
3. Um usuário com o papel novo **`Admin`** vê as solicitações pendentes e **aprova** ou **recusa** (com motivo).
4. Na aprovação, o sistema chama a ativação que já existe (`AtivarTreinadorAsync`): papel `Coach` + `CoachProfile` com código de convite. O solicitante é notificado (in-app, push e e-mail).

## 2. Decisões

| Tema | Decisão |
|---|---|
| Quem aprova | Papel novo `Admin` (Identity role). Não tem relação com `Coach`/`Athlete`: é um papel de gestão do sistema, sem "modo" próprio. |
| Primeiro admin | **Decidido:** configuração `Admin:Emails` (lista). No startup, um `AdminBootstrapper` dá o papel `Admin` às contas com esses e-mails e o e-mail confirmado. Também é a única forma de conceder `Admin` (não há tela para isso). |
| Treinadores que já existem | **Decidido:** continuam treinadores (sem migração de dados). Só as **novas** ativações passam pela aprovação. |
| Usuário só-treinador (sem papel de atleta) | Continua funcionando. Não se cria mais conta assim. |
| Solicitação pendente | No máximo **uma** por usuário (índice único parcial). **Não expira:** fica na fila por tempo indeterminado, até um admin decidir ou o usuário cancelar. |
| Recusa | Exige motivo, que aparece para o solicitante. **Sem carência:** ele pode enviar uma nova solicitação quando quiser. |
| Pré-requisito | E-mail confirmado (já é exigido para receber solicitações, §4.1). |
| CREF | **Decidido:** opcional na solicitação. |
| Visão do admin | **Decidido:** além da fila, o admin vê a **lista de todos os treinadores** (seção 6.3). |
| Autoaprovação | Proibida: o admin não aprova a própria solicitação (só vale se houver mais de um admin). |
| Revogar treinador | Fora do escopo do MVP deste plano (fica na seção 9). |

## 3. Modelo de dados

Nova entidade em `Domain/Users.cs` (ou `Domain/CoachApplication.cs`):

```csharp
public enum StatusSolicitacaoTreinador { Pendente, Aprovada, Recusada, Cancelada }

/// <summary>Pedido de um usuário para ganhar o papel de treinador; decidido por um Admin.</summary>
public class SolicitacaoTreinador
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;

    // Dados informados (copiados para o CoachProfile na aprovação)
    public string? Bio { get; set; }
    public string? Cref { get; set; }
    public List<Modalidade> Modalidades { get; set; } = [Modalidade.Corrida];
    public string? Especialidades { get; set; }
    public string? Mensagem { get; set; }          // "Por que quer ser treinador" / experiência

    public StatusSolicitacaoTreinador Status { get; set; } = StatusSolicitacaoTreinador.Pendente;
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public DateTime? DecididoEm { get; set; }
    public Guid? DecididoPorId { get; set; }        // admin (FK SetNull, para não quebrar na exclusão do admin)
    public string? MotivoRecusa { get; set; }
}
```

- `Data/Configurations/SolicitacaoTreinadorConfiguration.cs`: status como texto, `Modalidades` como na `CoachProfileConfiguration`, índice único parcial `(user_id) WHERE status = 'Pendente'`, índice em `(status, criado_em)` para a fila do admin, FK `UserId` com cascade.
- `AppDbContext`: `DbSet<SolicitacaoTreinador> SolicitacoesTreinador` (é edição em arquivo compartilhado; avisar no PR).
- `Roles.Admin = "Admin"` em `Domain/Enums.cs` e semente em `ApplicationRoleConfiguration` com id fixo `0193f000-0000-7000-8000-000000000003`. **Não** incluir `Admin` em `Roles.All` se esse array for usado para modos/seletores (conferir onde é usado).
- Migration: `dotnet ef migrations add Account_SolicitacaoTreinador --project BackEnd/src/CnEndurance.Web -o Data/Migrations` (tabela + seed do papel).

## 4. Regras de negócio (puras, testáveis)

`Features/Account/SolicitacaoTreinadorRegras.cs`, no mesmo molde de `VinculoRegras`:

- `PodeSolicitar(ehTreinador, emailConfirmado, temPendente)` → `Ok | JaETreinador | EmailNaoConfirmado | JaPendente`. Uma recusa anterior não bloqueia.
- `PodeDecidir(solicitacao, adminId)` → `Ok | NaoPendente | Autoaprovacao`.

## 5. Serviço

`Features/Account/SolicitacaoTreinadorService.cs`, registrado em `AccountFeature.AddAccountFeature`:

| Método | O que faz |
|---|---|
| `SolicitarAsync(userId, dados)` | Valida regras e `IModalidades`, grava `Pendente`, notifica os admins (`ISolicitacaoTreinadorNotifier`). |
| `CancelarAsync(userId)` | Só a própria solicitação pendente → `Cancelada`. |
| `MinhaAsync(userId)` | Última solicitação do usuário, para o card do perfil. |
| `PendentesAsync()` / `HistoricoAsync(filtro, pagina)` | Fila (mais antigas primeiro, com "há N dias") e histórico para o admin (nome, e-mail, data, CREF, modalidades). |
| `TreinadoresAsync(busca, pagina)` | Todos os usuários com papel `Coach` (veja 6.3). Só leitura. |
| `AprovarAsync(id, adminId)` | Numa transação: status `Aprovada`, `DecididoEm/Por`, chama `PerfilService.AtivarTreinadorAsync(user)` e copia bio, CREF, modalidades e especialidades para o `CoachProfile`. Depois do `SaveChanges`, notifica o solicitante. |
| `RecusarAsync(id, adminId, motivo)` | Motivo obrigatório (até 500 caracteres). Status `Recusada`, notifica o solicitante. |

Concorrência: dois admins decidindo ao mesmo tempo → atualizar com `WHERE status = 'Pendente'` (ou token de concorrência). Quem perde recebe "Esta solicitação já foi decidida".

`PerfilService.AtivarTreinadorAsync` passa a ser **interno**: só a aprovação (e o `DevSeeder`) chama. Atualizar o comentário da classe ("cadastro de treinador é livre…").

### Atualizar as claims do aprovado

O papel fica no cookie. Depois da aprovação, a sessão do solicitante ainda não tem `Coach`. Proposta:
- Um middleware leve (ou um filtro na página `/perfil` e na `/modo`) compara `ICurrentUser.IsCoach` com um carimbo. A forma mais simples é chamar `userManager.UpdateSecurityStampAsync` na aprovação e configurar `SecurityStampValidatorOptions.ValidationInterval` curto. **Mas** trocar o security stamp desloga o usuário.
- **Recomendado:** o link da notificação "Você agora é treinador" leva a `/perfil?handler=AtualizarPapeis`, que chama `SignInManager.RefreshSignInAsync(user)` e redireciona para `/modo` com o modo Treinador. O `ValidationInterval` padrão (30 min) cobre quem não clicar.

## 6. Páginas e UI

Seguir `DESIGN.md` e os tokens `--cn-*`. Sem permissão → **404**.

### 6.1 Cadastro (`Pages/Account/Register.cshtml[.cs]`)
- Remover o seletor de papel e `PapelCadastro` (`AccountConstants.cs`).
- Sempre cria `Athlete` + `AthleteProfile`. O consentimento de dados de saúde passa a ser **sempre** obrigatório.
- Texto curto abaixo do formulário: "É treinador? Crie sua conta e peça o perfil de treinador no seu perfil."

### 6.2 Perfil (`Pages/Account/Profile.cshtml[.cs]`)
Trocar o bloco "Ativar segundo papel" (treinador) por um card **"Quero ser treinador"** que mostra o estado:
- **Sem solicitação:** formulário (bio, CREF, modalidades, especialidades, mensagem) + "Enviar solicitação". Handler `OnPostSolicitarTreinadorAsync`.
- **Pendente:** "Solicitação enviada em dd/mm. Avisaremos quando for analisada." + botão "Cancelar solicitação".
- **Recusada:** motivo da recusa + formulário para enviar uma nova solicitação.
- **E-mail não confirmado:** aviso com link para reenviar a confirmação.
- Remover `OnPostAtivarTreinadorAsync` (manter `OnPostAtivarAtletaAsync` para quem é só treinador).

### 6.3 Admin (`Pages/Admin/` + `Features/Admin/` ou dentro de `Account`)
- `/admin/treinadores` — abas **Pendentes** / **Histórico** / **Treinadores**. Card por pedido: avatar, nome, e-mail, data, CREF, modalidades, mensagem.
- Aba **Treinadores** (lista de todos os treinadores, incluindo os anteriores à aprovação): avatar, nome, e-mail, CREF, modalidades, "aceitando alunos", nº de atletas com vínculo `Active`, nº de solicitações pendentes de atletas, e origem — "Aprovado por Fulano em dd/mm" ou "Anterior à aprovação". Busca por nome/e-mail e paginação. Só leitura: o admin vê dados de cadastro e contagens, **não** treinos nem dados de saúde dos atletas.
- Ações via htmx: **Aprovar** (confirmação) e **Recusar** (abre campo de motivo). Parcial `_SolicitacaoItem.cshtml` devolve o item atualizado.
- Proteção: policy `Policies.Admin` (`RequireRole(Roles.Admin)`) na pasta `/Admin`. Para responder 404 em vez de redirecionar para AccessDenied, checar `ICurrentUser.IsAdmin` no `OnGet/OnPost` e retornar `NotFound()` (mesmo padrão das outras features).
- Navegação: link "Administração" no `/perfil` (e no menu, se houver) só para `Admin`, com contador de pendentes. Não mexer na navegação inferior.
- `ICurrentUser`: acrescentar `bool IsAdmin`.

### 6.4 Convite (`/convite/{codigo}`)
Sem mudança: o visitante cria a conta como atleta, que é o caso dele.

## 7. Notificações e e-mail

Em `Features/Notifications/NotificationTypes.cs`:
- `SolicitacaoTreinador` → para cada admin: "Nova solicitação de treinador: Fulano", url `/admin/treinadores`.
- `TreinadorAprovado` → solicitante: "Seu perfil de treinador foi aprovado", url `/perfil?handler=AtualizarPapeis`.
- `TreinadorRecusado` → solicitante: "Sua solicitação de treinador não foi aprovada", url `/perfil#treinador`.

E-mail (via `IEmailSender`) só na aprovação e na recusa, porque são decisões que o usuário pode não ver no app. Implementação: `ISolicitacaoTreinadorNotifier` → `NotificationService`, chamado depois do `SaveChanges`, como os outros notifiers.

## 8. Itens transversais

- **Rate limiting:** POST de solicitação com a política já usada em formulários (o ambiente `Testing` desliga).
- **LGPD (`Features/Privacy/PrivacyService`):** a exportação inclui as solicitações do usuário. A exclusão de conta apaga as dele (cascade) e, se ele for admin, `DecididoPorId` vira `null`.
- **DevSeeder:** criar `admin@teste.local` (senha `Teste@12345`) com papel `Admin` + `Athlete`, e uma solicitação pendente de exemplo. O `treinador@teste.local` continua treinador direto.
- **Configuração:** `Admin__Emails__0=...` em `.env.example`, `.env.prod.example` e `docs/DEPLOY.md`.
- **Documentação:** atualizar `PLANO.md` (§1, §4.1 "cadastro livre" → "com aprovação", §10.2), `docs/ARQUITETURA.md` (papel Admin, policy, 404), `Features/Account/README.md` e o texto dos Termos, se citarem o cadastro de treinador.

## 9. Fora do escopo (próximos passos)

- Admin **revogar** o papel de treinador (o que fazer com os vínculos ativos e os treinos já prescritos?).
- Conceder/retirar `Admin` pela interface (por enquanto só pela configuração).
- Detalhe de um treinador (lista de atletas) na visão do admin.
- Verificar o CREF automaticamente.
- Pedir documentos (upload) junto com a solicitação.

## 10. Decisões tomadas (2026-12-15)

1. Primeiro admin: pela configuração `Admin:Emails`.
2. Treinadores atuais: continuam treinadores, sem passar pela aprovação.
3. Solicitação: fica pendente por tempo indeterminado; recusa sem carência para pedir de novo.
4. CREF: opcional.
5. Admin: vê a lista de todos os treinadores, além da fila de aprovação.

## 11. Testes

Unitários (`--filter Unit`):
- `SolicitacaoTreinadorRegrasTests`: todos os resultados de `PodeSolicitar` e `PodeDecidir`; recusa anterior não bloqueia.

Integração (`[Collection(AppCollection.Name)]`, dados únicos com `TestData.Email()`):
- Cadastro novo → só papel `Athlete`. Um POST forjado com `Input.Papel=Treinador` **não** dá `Coach` (regressão; ajustar `AccountRegistrationRegressionTests`).
- Atleta solicita → pendente; admin é notificado; segunda solicitação pendente é bloqueada.
- Admin aprova → `Coach` + `CoachProfile` com os dados copiados + código de convite; solicitante notificado e e-mail em `app.Emails`; depois do refresh, acessa `/atletas`.
- Admin recusa sem motivo → erro; com motivo → `Recusada`, e o usuário consegue enviar outra logo em seguida.
- Aba Treinadores: mostra um treinador aprovado e um criado direto (anterior), com a contagem de atletas ativos correta; não mostra quem só é atleta.
- Cancelar a própria solicitação; cancelar a de outro → 404.
- **Acesso indevido** (modelo `CoachingAccessTests`): atleta e treinador sem `Admin` recebem **404** em `GET /admin/treinadores` (todas as abas) e nos POSTs de aprovar/recusar (htmx incluso). Admin não aprova a própria solicitação.
- Decisão em dobro → a segunda falha sem alterar nada.
- O handler antigo `OnPostAtivarTreinador` não existe mais (POST → 404/400).
- LGPD: a exportação contém a solicitação; a exclusão a remove.
- `DevSeederTests`: o admin é criado com o papel.

E2E (opcional): cadastro → solicitação → login como admin → aprovar → modo Treinador disponível.

## 12. Ordem de implementação (commits pequenos)

1. `feat(account): papel Admin e entidade SolicitacaoTreinador` — domínio, configuração, migration, `ICurrentUser.IsAdmin`, policy, `AdminBootstrapper`.
2. `feat(account): regras e serviço de solicitação de treinador` + testes unitários e de integração do serviço.
3. `feat(account): cadastro sempre como atleta` — remove `PapelCadastro` e ajusta os testes de cadastro.
4. `feat(account): solicitar treinador pelo perfil` — card no `/perfil`, remove a ativação livre.
5. `feat(admin): fila de aprovação de treinadores` — páginas, htmx, testes de acesso indevido.
6. `feat(admin): lista de treinadores` — aba Treinadores com busca e contagens.
7. `feat(notifications): avisos de solicitação, aprovação e recusa` + e-mails + refresh de claims.
8. `feat(privacy): solicitações na exportação e na exclusão`.
9. `chore(dev): admin e solicitação no DevSeeder` + `.env` examples.
10. `docs: aprovação de treinador no PLANO, ARQUITETURA e README da feature`.
