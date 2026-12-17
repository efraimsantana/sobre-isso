# E-mail ao Strava — esclarecimento da API Policy

> Rascunho para enviar a developers@strava.com antes de implementar a Parte B de `docs/PLANO-INTEGRACAO-STRAVA.md` (ver §2.1–§2.3).
> Antes de enviar: trocar os campos entre colchetes, criar o app no Strava (Single Player Mode) e informar o Client ID.
> Ao receber a resposta, registrar o resultado no §2.1 do plano.

---

**Para:** developers@strava.com
**Assunto:** Policy clarification: coaching platform displaying athlete-authorized data to their linked coach

Hello Strava Developer team,

I'm the developer of **CN Endurance** (https://www.cnendurance.com.br), a web app based in Brazil for endurance coaching. It currently supports running only. Coaches use it to prescribe workouts to their athletes, and athletes use it to log how each workout went: distance, duration, pace, heart rate, perceived effort and comments. The coach then reviews the session and gives feedback.

We would like to add a Strava integration and want to be sure our design follows the API Agreement and API Policy that took effect on June 1, 2026. Before we build it, could you confirm the points below in writing?

**How the integration would work**
- The **athlete** connects their own Strava account through OAuth (`activity:read_all`). Before that, our app shows a consent screen that says which data will be imported and that **their linked coach will be able to see it**. We record that consent.
- When a new activity arrives through the webhook, we read a summary only: date, sport type, distance, moving time, average heart rate and the activity link. We use it to pre-fill the log for that day's planned workout. The athlete reviews it, adds effort and comments, and submits.
- The submitted summary is visible to the athlete and to **the coach the athlete is linked to**, and to no one else. It is never public and never shared with third parties. If the athlete ends the coaching relationship, the coach loses access.
- We do not store streams, GPS or polylines, or photos. We do not use Strava data for AI or analytics, and we do not charge users for the Strava integration.
- We handle athlete deauthorization (`/oauth/revoke` and webhook), activity deletion (within 48 hours) and data deletion (within 30 days).

**Questions**
1. **Showing data to the linked coach.** Policy §2.3 says Strava Data may be shown only to the user it relates to. Agreement §5.13 refers to sharing with the user's "prior express consent". With the explicit, revocable athlete consent described above, may we show the athlete's activity summary to their linked coach? If yes, are there conditions we must meet, such as consent wording or a "View on Strava" link?
2. **Policy §6.1.** Please clarify the opening clause, "Unless your Developer Application has an athlete capacity of 9,999 or less…". Does it allow different display rules for apps at that capacity?
3. **Storage.** Policy §6.2 limits caching to 7 days. After the athlete reviews and submits their workout log, may we keep the summary values (distance, duration, average HR, activity ID/link) in our database for as long as the athlete's account is active? If not, what would be the compliant approach for a training log?
4. **Subscription.** Under Policy §3.3, will our athletes need an active Strava subscription to connect, or does the requirement apply only to the developer account?
5. **Capacity.** We plan a pilot with up to 10 athletes and then expect to need a few hundred. Is a coaching use case like ours eligible for a capacity increase after review?
6. **Optional write-back.** If the athlete opts in, may we use `activity:write` to add a short line describing the prescribed workout to the activity description, for example "Planned: 6×800 m – CN Endurance"?

I'm happy to share screens of the consent flow or any other details you need. Thank you for your help.

Best regards,
[Your name]
[Role] — CN Endurance
[Strava app Client ID]
https://www.cnendurance.com.br
