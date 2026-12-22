# Features/Calendar

Calendário (FullCalendar), endpoint JSON de eventos, tela Hoje e painel do treinador (PLANO §6, Fase 3).

## Serviços
| Classe | Faz |
|---|---|
| `ICalendarService.EventosAsync(viewer, atleta, de, ate, unidade)` | Treinos (via `IPrescriptionService.ListarDoAtletaAsync`) + provas (`IGoalsService`) no formato do FullCalendar. `null` = sem permissão (atleta só os seus; treinador precisa de vínculo ativo) → 404. Treino de OUTRO treinador visto por um treinador: só resumo (título = tipo, estimativa, status) — nunca nome, nota, execução ou fotos. `startEditable` só no treino criado por quem vê (`proprio`) e `Planned`: o treinador nos que prescreveu, o atleta nos treinos próprios. Treino próprio do atleta (`CoachId == AthleteId`, `doAtleta`): para o atleta é "Você" e arrastável; para o treinador é resumo rotulado "Nome (atleta)", nunca editável. `conflito` = mais de um TREINADOR no dia (treino próprio não conta). Máx. 124 dias por consulta. |
| `ICalendarService.DetalheAsync` | Modal do treino: resumo para quem pode ver o resumo; conteúdo (`_WorkoutStructure`) só para atleta dono e treinador que prescreveu. `PodeEditar` (= `ICoachingAccess.CanEditWorkoutAsync` + `Planned`) liga Editar/Duplicar/Excluir: treinador → `/treinos/{id}/editar`; atleta no treino próprio → `MeusTreinosRoutes.Editar`. Treino do treinador visto pelo atleta: sem ações de alteração. |
| `ITodayService` | Hoje do atleta (treinos de hoje com estrutura, próximos 7 dias, próximo treino além da janela quando ela está vazia, próxima prova, resumo da semana; `TreinoDoDia.Proprio` marca o treino próprio) e painel do treinador (aguardando avaliação = execução sem review, nunca treino próprio do atleta; atletas sem treino DESTE treinador na próxima semana; provas em 45 dias). |

| `ResumoSemanaRegras` (puro) | Resumo da semana corrente (seg–dom, fuso de Brasília) na tela Hoje: treinos concluídos (Concluído/Parcial) de planejados, sem Descanso; volume feito (execução) de planejado (estimativa da estrutura nas zonas do atleta), um item por modalidade: distância na corrida, tempo (h:mm) no ciclismo ("Corrida 32/40 km · Ciclismo 3:10/4:00"); km de bike nunca soma com km de corrida e semana só de corrida fica sem o nome da modalidade. Testes em `ResumoSemanaTests`. |

## Páginas
- `/calendario` — atleta: o próprio. Treinador: `?atleta={id}` (sem atleta → escolher). `?data=yyyy-MM-dd` abre na data (links das notificações). Celular: `listWeek`; desktop: mês/semana/lista.
  Handlers: `GET ?handler=Eventos&atleta=&start=&end=` (JSON), `GET ?handler=Detalhe&id=` (partial htmx), `POST ?handler=Remarcar` (arrastar; JSON `{ok, erros, avisos}`), `POST ?handler=Duplicar|Excluir`. Os três chamam `IPrescriptionService` com o id de quem está logado: só quem criou o treino altera — atleta em treino do treinador ou treinador em treino próprio do atleta → 404.
  Clique num dia (`data-novo`): treinador → `/atletas/{id}/treinos/novo?data=`; atleta → `MeusTreinosRoutes.Novo(data)`. Atleta também tem "+ Treino" e "Meus treinos" no topo.
- `/atletas/{id}/calendario` → redireciona para `/calendario?atleta={id}`.
- `/hoje` — modo atleta: Hoje (treino de hoje → barra "Sua semana" → próxima prova ou convite para cadastrar → próximos; laranja só em "Registrar treino"; dia sem treino mostra o próximo treino e atalhos; "Adicionar treino" (botão "+" neutro, ou com texto no estado vazio) → `MeusTreinosRoutes.Novo(hoje)`, link "Meus treinos", treino próprio com autor "Você" e atalho Editar enquanto `Planned`); modo treinador: painel (solicitações de `CoachingQueries`, `_LoadAlertsPanel`, avaliação, semana seguinte, provas).
- JS `wwwroot/js/calendar.js`, CSS `wwwroot/css/calendar.css`. FullCalendar 6.1.22 (MIT) em `wwwroot/lib/fullcalendar` (bundle standard + locale pt-br).

## Integração
- Remarcar/duplicar/excluir usam `IPrescriptionService` (as notificações de alteração já saem de lá; treino próprio não notifica ninguém).
- Cadastro/edição do treino próprio é da feature Prescription (`MeusTreinosRoutes`); o calendário só linka.
- Clique num dia (treinador) abre `/atletas/{id}/treinos/novo?data=`; "Copiar semana" abre `/atletas/{id}/copiar-semana?semana=` (Plans).
- Sugestão para Coaching: linkar `/atletas/{id}/calendario` e `/provas?atleta={id}` na ficha do atleta.
