# Features/Load

Carga de treino (sRPE), volume planejado × realizado e alertas (PLANO §4.7 c, Fase 4).

## Regras
- `LoadCalculator` (puro): sRPE = RPE × minutos (`WorkoutExecution.CalcularCargaSrpe`); semana = segunda a domingo; carga semanal = soma do sRPE de todas as modalidades; volume = metros realizados **por modalidade** (só modalidades com distância: Fortalecimento entra em sessões, tempo e sRPE, não em volume); planejado estimado pela estrutura (passos por distância/tempo, repetições multiplicadas). Considera **todos** os treinos do atleta (todos os treinadores); treinos "Descanso" não contam.
- `LoadAlertRules` (puro), limiares em `Load:Alertas` (`LoadAlertOptions`):
  - aumento > `PercentualAumento` (15%) sobre a média das `SemanasBase` (3) anteriores — carga total e volume por modalidade; exige `MinimoSemanasComDados` (2) semanas-base com treino;
  - dor relatada → imediato, por treino;
  - `SequenciaNaoRealizados` (3) seguidos não realizados (Skipped ou planejado com data passada; hoje/futuro ignorados).
- `LoadAlertService`: grava um `LoadAlert` por **treinador ativo** do atleta, com deduplicação (dor: mesmo treino; aumento: mesma semana/modalidade; sequência: mesma sequência). `OpenForCoachAsync` / `CountOpenForCoachAsync` / `HistoryAsync` / `ResolveAsync` filtram por vínculo ativo.
- `LoadAlertBackgroundService`: recálculo diário às `HoraRecalculo` (5 h) no fuso `Load:FusoHorario` (America/Sao_Paulo). Desligado no ambiente `Testing`.

## Páginas
- `/progresso` — "Meu progresso" (atleta).
- `/atletas/{athleteId}/carga` — "Carga do atleta" (treinador com vínculo ativo; senão 404) + histórico de alertas.
- `/alertas` — alertas em aberto do treinador; resolver via htmx.
- Gráficos em SVG gerado no servidor (`_LoadCharts`), sem biblioteca JS. Rotas em `LoadRoutes`.

## Pontos de integração
- **Painel do treinador:** `ILoadAlertService.OpenForCoachAsync(coachId, 5)` + `<partial name="/Pages/Load/_LoadAlertsPanel.cshtml" model="new LoadAlertsPanelVm(alertas, true)" />`; contador: `CountOpenForCoachAsync`.
- **Notificações:** `LoadAlertNotifier` (implementa `ILoadAlertNotifier`) é chamado depois do SaveChanges com os alertas novos e faz um `NotifyManyAsync` (`AlertaCarga`) para todos os treinadores do mesmo alerta. Url: `LoadRoutes.CargaDoAtleta(athleteId)`.
- **Ficha do atleta (Coaching):** linkar `LoadRoutes.CargaDoAtleta(id)`; perfil do atleta: linkar `LoadRoutes.MeuProgresso`.

## Pendências
- Limiares **por treinador** (o plano prevê): hoje são globais por configuração; exigiria campo em `CoachProfile` + migration.
