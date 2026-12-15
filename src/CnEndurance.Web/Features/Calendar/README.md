# Features/Calendar

Calendário (FullCalendar), endpoint JSON de eventos, tela Hoje e painel do treinador (PLANO §6, Fase 3).

## Serviços
| Classe | Faz |
|---|---|
| `ICalendarService.EventosAsync(viewer, atleta, de, ate, unidade)` | Treinos (via `IPrescriptionService.ListarDoAtletaAsync`) + provas (`IGoalsService`) no formato do FullCalendar. `null` = sem permissão (atleta só os seus; treinador precisa de vínculo ativo) → 404. Treino de OUTRO treinador visto por um treinador: só resumo (título = tipo, estimativa, status) — nunca nome, nota, execução ou fotos. `startEditable` só no treino do próprio treinador e `Planned`. `conflito` = mais de um treinador no dia. Máx. 124 dias por consulta. |
| `ICalendarService.DetalheAsync` | Modal do treino: resumo para quem pode ver o resumo; conteúdo (`_WorkoutStructure`) só para atleta dono e treinador que prescreveu. |
| `ITodayService` | Hoje do atleta (treinos de hoje com estrutura, próximos 7 dias, próxima prova) e painel do treinador (aguardando avaliação = execução sem review; atletas sem treino DESTE treinador na próxima semana; provas em 45 dias). |

## Páginas
- `/calendario` — atleta: o próprio. Treinador: `?atleta={id}` (sem atleta → escolher). `?data=yyyy-MM-dd` abre na data (links das notificações). Celular: `listWeek`; desktop: mês/semana/lista.
  Handlers: `GET ?handler=Eventos&atleta=&start=&end=` (JSON), `GET ?handler=Detalhe&id=` (partial htmx), `POST ?handler=Remarcar` (arrastar; JSON `{ok, erros, avisos}`; 404 se não for o dono), `POST ?handler=Duplicar|Excluir`.
- `/atletas/{id}/calendario` → redireciona para `/calendario?atleta={id}`.
- `/hoje` — modo atleta: Hoje; modo treinador: painel (solicitações de `CoachingQueries`, `_LoadAlertsPanel`, avaliação, semana seguinte, provas).
- JS `wwwroot/js/calendar.js`, CSS `wwwroot/css/calendar.css`. FullCalendar 6.1.22 (MIT) em `wwwroot/lib/fullcalendar` (bundle standard + locale pt-br).

## Integração
- Remarcar/duplicar/excluir usam `IPrescriptionService` (as notificações de alteração já saem de lá).
- Clique num dia (treinador) abre `/atletas/{id}/treinos/novo?data=`; "Copiar semana" abre `/atletas/{id}/copiar-semana?semana=` (Plans).
- Sugestão para Coaching: linkar `/atletas/{id}/calendario` e `/provas?atleta={id}` na ficha do atleta.
