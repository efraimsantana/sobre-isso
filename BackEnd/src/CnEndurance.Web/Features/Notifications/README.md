# Features/Notifications

Notificações in-app (central `/notificacoes`), Web Push (VAPID) e lembrete diário do treino de amanhã.

## API para as outras features

```csharp
public class MinhaPagina(INotificationService notifications, ...) : PageModel
{
    // ... sua operação ...
    await db.SaveChangesAsync();                         // 1) salve a sua operação primeiro
    await notifications.NotifyAsync(                     // 2) depois notifique
        athleteId, NotificationTypes.NovoTreino,
        "Treino novo", $"{coachNome} enviou: {treino.Nome} ({treino.Data:dd/MM})",
        url: $"/treinos/{treino.Id}");
}
```

- `NotifyAsync(userId, tipo, titulo, mensagem, url)` grava a `Notification` **e** dispara Web Push para todos os
  aparelhos do usuário (`PushSubscription`). Inscrições expiradas (HTTP 410/404) são removidas.
- `NotifyManyAsync(userIds, …)` para vários destinatários (ids repetidos são ignorados).
- O serviço usa o **mesmo `AppDbContext`** da requisição e chama `SaveChangesAsync` — por isso chame depois de
  salvar a sua operação (senão as suas mudanças pendentes serão salvas junto).
- Falha de push nunca lança exceção para quem chamou (só log). Sem chaves VAPID, só a central in-app funciona.
- `titulo` ≤ 150, `mensagem` ≤ 1000, `url` ≤ 500 caracteres (truncados). `url` deve ser um **caminho local**
  (`/…`); a central só redireciona para URLs locais.
- Tom das mensagens (§11): curto e direto — "Treino registrado! Veja como foi.", "Bora!".

### Onde cada feature deve chamar

| Tipo (`NotificationTypes`) | Quem chama | Quando | Destinatário | URL sugerida |
|---|---|---|---|---|
| `SolicitacaoVinculo` | Coaching | atleta solicita vínculo (busca ou convite) | treinador | `/atletas` (aba solicitações) |
| `VinculoAceito` | Coaching | treinador aceita | atleta | `/perfil` (meus treinadores) |
| `VinculoEncerrado` | Coaching / Privacy | uma parte encerra o vínculo (Privacy já chama na exclusão de conta) | a outra parte | `/perfil` ou `/atletas` |
| `NovoTreino` | Prescription / Plans | treino avulso, envio em massa, aplicação de plano, cópia de semana — **uma notificação por atleta por envio**, não por treino | atleta | `/calendario?data=yyyy-MM-dd` ou detalhe do treino |
| `LembreteTreino` | **Notifications (job)** | todo dia às `Notifications:Lembrete:Hora` (fuso `FusoHorario`) para treinos `Planned` de amanhã | atleta | `/calendario?data=…` |
| `TreinoRegistrado` | Feedback | atleta registra execução | treinador que prescreveu | detalhe do treino |
| `Comentario` | Feedback | novo comentário na conversa | a outra parte (atleta ↔ treinador que prescreveu) | detalhe do treino |
| `Avaliacao` | Feedback | treinador avalia | atleta | detalhe do treino |
| `AlertaCarga` | Load | `LoadAlert` criado (aumento brusco, dor, 3 não realizados) | **todos** os treinadores ativos (`NotifyManyAsync`) | ficha/carga do atleta |

E-mail para solicitações de vínculo (Fase 5): a feature Coaching envia com `Infrastructure.Email.IEmailSender`
além de chamar `NotifyAsync`.

## Central `/notificacoes`

- `Pages/Notifications/Index` — lista (50 mais recentes), "marcar todas como lidas", tocar abre a URL e marca lida
  (`POST ?handler=Abrir&id=`), `POST ?handler=Lida&id=` (htmx), `GET ?handler=Contador` → partial `_Badge`.
- Badge da navegação inferior: `_BottomNav` carrega o contador por htmx (`load`, a cada 60 s e no evento
  `cn:notificacoes`).
- Notificação de outro usuário → **404**.

## Web Push

1. **Gerar chaves VAPID** (uma vez por ambiente; a chave privada é segredo):
   ```bash
   npx web-push generate-vapid-keys           # Node
   # ou, sem Node (OpenSSL):
   openssl ecparam -name prime256v1 -genkey -noout -out vapid.pem
   openssl ec -in vapid.pem -outform DER | tail -c +8 | head -c 32 | base64 | tr '/+' '_-' | tr -d '='   # privada
   openssl ec -in vapid.pem -pubout -outform DER | tail -c 65 | base64 | tr '/+' '_-' | tr -d '='        # pública
   ```
2. Configurar (user-secrets em dev, variáveis de ambiente em produção):
   ```bash
   dotnet user-secrets set Notifications:Vapid:PublicKey  "<pública>"  --project BackEnd/src/CnEndurance.Web
   dotnet user-secrets set Notifications:Vapid:PrivateKey "<privada>"  --project BackEnd/src/CnEndurance.Web
   dotnet user-secrets set Notifications:Vapid:Subject    "mailto:voce@dominio" --project BackEnd/src/CnEndurance.Web
   # produção: Notifications__Vapid__PublicKey / __PrivateKey / __Subject
   ```
   Trocar as chaves invalida as inscrições existentes (os aparelhos precisam ativar de novo).
3. O usuário ativa em `/notificacoes` → botão **Ativar** (pedido de permissão só a partir de um toque — exigência
   do iOS, que além disso só aceita push com o app instalado na Tela de Início, iOS ≥ 16.4).
   `wwwroot/js/notifications-push.js` inscreve no `PushManager` e envia para `POST /notificacoes/push`
   (JSON de `PushSubscription.toJSON()` + antiforgery no header); "Desativar" chama `?handler=Remover`.
4. `wwwroot/sw.js` trata `push` (mostra a notificação com `title`, `body`, `url`, `tag`) e `notificationclick`
   (foca a janela aberta e navega para a URL, ou abre uma nova).
5. Web Push exige HTTPS (em dev, `https://localhost:5001` funciona).
6. **Segurança (SSRF):** o servidor faz POST no endpoint da inscrição, então só aceitamos endpoints `https` (porta
   padrão) em `Notifications:DominiosPush` (padrão: `fcm.googleapis.com`, `push.services.mozilla.com`,
   `push.apple.com`, `notify.windows.com` e subdomínios). Outros → 400. O `WebPushSender` repete a checagem e
   descarta inscrições antigas fora da lista. Valores na configuração são **acrescentados** aos padrões.

## Lembrete diário

`TrainingReminderService` (BackgroundService) acorda às `Notifications:Lembrete:Hora` (padrão 19h,
`America/Sao_Paulo`) e chama `TrainingReminderJob.RunAsync(amanhã)`: um aviso por atleta listando os treinos
`Planned` (exceto `Descanso`). Idempotente (não repete para quem já recebeu o lembrete daquela data).
Desligar: `Notifications:Lembrete:Habilitado=false`.

## Offline (PWA)

`wwwroot/sw.js`: assets versionados *cache-first*; `/hoje` e `/calendario` *network-first* com cópia em cache;
demais navegações caem em `/offline`. O cache de páginas (`cn-pages`) é apagado no logout e quando a sessão expira.
