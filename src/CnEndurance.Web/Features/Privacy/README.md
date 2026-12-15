# Features/Privacy

LGPD: consentimentos, exportar meus dados e excluir conta. Páginas em `Pages/Privacy/`.

| Rota | Página | Acesso |
|---|---|---|
| `/privacidade` | `Index` — consentimentos, exportar, excluir conta | logado |
| `/privacidade?handler=Exportar` | download `cn-endurance-meus-dados-AAAAMMDD.zip` | logado |
| `/privacidade/politica` | `Policy` — política de privacidade (**rascunho jurídico**) | pública |
| `/termos` | `Terms` — termos de uso (**rascunho jurídico**) | pública |
| `/privacidade/conta-excluida` | `Deleted` — confirmação pós-exclusão | pública |

## Consentimento

- O cadastro (feature Account) grava `TermosAceitosVersao = AccountConstants.TermosVersaoAtual` e
  `ConsentimentoDadosSaudeEm`. Ao publicar uma nova versão dos termos, altere `AccountConstants.TermosVersaoAtual`:
  `/privacidade` mostra "Há uma versão nova" com botão **Aceitar**.
- O atleta pode **retirar/registrar** o consentimento de dados de saúde em `/privacidade` (grava/limpa o timestamp).
  Features que registram dados de saúde podem checar `ConsentimentoDadosSaudeEm != null`.

## Exportação (`IPrivacyService.ExportAsync`)

ZIP com `dados.json` (camelCase, enums como texto, métrico) + `fotos/AAAA-MM-DD_<id>.jpg`:
conta e consentimentos, perfis, zonas, vínculos (da outra parte só o nome), treinos recebidos com execução,
avaliação, conversa e metadados das fotos, provas, alertas, conteúdo de treinador (catálogo, planos, grupos,
treinos prescritos, comentários e avaliações feitas), notificações e aparelhos inscritos no push.
Dados de terceiros ficam de fora (só nomes para dar contexto).

## Exclusão (`IPrivacyService.DeleteAccountAsync`)

Confirmação por **senha** + checkbox. Em uma transação:
1. vínculos `Active` → `Ended`, `Pending` → `Cancelled` (a outra parte recebe `VinculoEncerrado`);
2. apaga notificações, inscrições push, comentários escritos, fotos enviadas, treinos recebidos (com execução,
   fotos, conversa e avaliação), provas, zonas, alertas, grupos, catálogo, planos, envios, perfis;
3. se outros usuários dependem de registros dele (treinos que **prescreveu** para atletas, avaliações, provas
   cadastradas para atletas — FKs `Restrict`), o usuário é **anonimizado** ("Conta excluída", e-mail
   `excluido-<id>@excluido.invalid`, sem senha, papéis, claims, logins; bloqueado). O histórico do atleta é dele (§5).
   Senão o usuário é removido.

Depois do commit, apaga do storage as chaves `WorkoutPhoto.ChaveArquivo/ChaveMiniatura` (treinos do atleta e
fotos que ele enviou), `FotoPerfilKey` e os prefixos `users/{id:N}/` e `users/{id}/`.

**Convenção para as outras features:** todo objeto no storage deve estar registrado no banco
(`WorkoutPhoto`, `FotoPerfilKey`) **ou** sob o prefixo `users/{userId:N}/`. Se criar outra entidade com arquivo,
inclua-a em `PrivacyService` (exportação e exclusão).
