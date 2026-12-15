# Features/Account

Cadastro, login, perfis, consentimento LGPD e aprovação de treinadores.

- Serviços, regras e modelos da feature ficam aqui (namespace `CnEndurance.Web.Features.Account`).
- Páginas Razor ficam em `Pages/Account/` (e a administração em `Pages/Admin/`).
- Registre serviços em `AccountFeature.AddAccountFeature` (já chamado em Program.cs).
- Veja docs/ARQUITETURA.md.

## Regras

- **Cadastro** sempre cria o papel `Athlete` + `AthleteProfile`; o consentimento de dados de saúde é obrigatório.
- **Treinador com aprovação** (`docs/PLANO-APROVACAO-TREINADOR.md`):
  - O usuário pede pelo card "Quero ser treinador" do `/perfil` → `SolicitacaoTreinador` `Pendente` (uma por usuário; exige e-mail confirmado; não expira).
  - Um `Admin` aprova ou recusa em `/admin/treinadores`. Aprovar chama `PerfilService.AtivarTreinadorAsync` e copia bio, CREF, modalidades e especialidades para o `CoachProfile`. Recusar exige motivo; o usuário pode pedir de novo na hora.
  - Regras puras em `SolicitacaoTreinadorRegras` (sem autoaprovação; só decide o que está `Pendente`). Decisões concorrentes: a segunda recebe `JaDecidida`.
  - Avisos (in-app, push e e-mail) via `ISolicitacaoTreinadorNotifier`. O link do aprovado (`/perfil?handler=AtualizarPapeis`) faz `RefreshSignInAsync` e entra no modo Treinador.
- **Admin** vem só da configuração `Admin:Emails` (`AdminBootstrapper`): concedido a contas com e-mail confirmado no startup, na confirmação de e-mail e no login. Tirar o e-mail da configuração não remove o papel.
- Treinadores criados antes da aprovação continuam ativos (aparecem como "Anterior à aprovação" na lista do admin).
