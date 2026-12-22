# Features/Load

Carga de treino (sRPE), volume planejado × realizado e alertas (PLANO §4.7 c, Fase 4).

## Regras
- `LoadCalculator` (puro): sRPE = RPE × minutos (`WorkoutExecution.CalcularCargaSrpe`); semana = segunda a domingo; carga semanal = soma do sRPE de todas as modalidades; volume **por modalidade**, na medida de `ModalidadeInfo.Volume(m)`: metros na corrida, **tempo no ciclismo** (`WeeklyLoad.MedidaPlanejada/MedidaReal`; km de bike fica em `DistanciaInformativa`, fora do volume e dos alertas); Fortalecimento entra só em sessões, tempo e sRPE; planejado estimado pela estrutura (passos por distância/tempo, repetições multiplicadas); a duração planejada do ciclismo vem do `WorkoutEstimator`, que também converte passo por distância em tempo. Considera **todos** os treinos do atleta (todos os treinadores); treinos "Descanso" não contam.
- `LoadAlertRules` (puro), limiares em `Load:Alertas` (`LoadAlertOptions`):
  - aumento > `PercentualAumento` (15%) sobre a média das `SemanasBase` (3) anteriores — carga total e volume por modalidade (distância na corrida, tempo no ciclismo, mesmos limiares); exige `MinimoSemanasComDados` (2) semanas-base com treino;
  - dor relatada → imediato, por treino;
  - `SequenciaNaoRealizados` (3) seguidos não realizados (Skipped ou planejado com data passada; hoje/futuro ignorados).
- `LoadAlertService`: grava um `LoadAlert` por **treinador ativo** do atleta, com deduplicação (dor: mesmo treino; aumento: mesma semana/modalidade; sequência: mesma sequência). `OpenForCoachAsync` / `CountOpenForCoachAsync` / `HistoryAsync` / `ResolveAsync` filtram por vínculo ativo.
- `LoadAlertBackgroundService`: recálculo diário às `HoraRecalculo` (5 h) no fuso `Load:FusoHorario` (America/Sao_Paulo). Desligado no ambiente `Testing`.

## Páginas
- `/progresso` — "Meu progresso" (atleta).
- `/atletas/{athleteId}/carga` — "Carga do atleta" (treinador com vínculo ativo; senão 404) + histórico de alertas.
- `/alertas` — alertas em aberto do treinador; resolver via htmx.
- `?modalidade=` escolhe o volume exibido (`_LoadFiltros`, só aparece com mais de uma modalidade com volume). Sem o parâmetro, abre na primeira com volume no período. Ciclismo aparece em horas (h:mm, `VolumeFormatter`), com os km só como informação.
- Gráficos em SVG gerado no servidor (`_LoadCharts`), sem biblioteca JS. Rotas em `LoadRoutes`.

## Pontos de integração
- **Painel do treinador:** `ILoadAlertService.OpenForCoachAsync(coachId, 5)` + `<partial name="/Pages/Load/_LoadAlertsPanel.cshtml" model="new LoadAlertsPanelVm(alertas, true)" />`; contador: `CountOpenForCoachAsync`.
- **Notificações:** `LoadAlertNotifier` (implementa `ILoadAlertNotifier`) é chamado depois do SaveChanges com os alertas novos e faz um `NotifyManyAsync` (`AlertaCarga`) para todos os treinadores do mesmo alerta. Url: `LoadRoutes.CargaDoAtleta(athleteId)`.
- **Ficha do atleta (Coaching):** linkar `LoadRoutes.CargaDoAtleta(id)`; perfil do atleta: linkar `LoadRoutes.MeuProgresso`.

## Pendências
- Limiares **por treinador** (o plano prevê): hoje são globais por configuração; exigiria campo em `CoachProfile` + migration.
