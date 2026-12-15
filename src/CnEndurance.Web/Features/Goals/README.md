# Features/Goals

Provas e objetivos (PLANO §4.4).

- `IGoalsService`: CRUD pelo atleta e por qualquer treinador com vínculo ativo (`ICoachingAccess.CanManageGoalsAsync`); `CriadoPorId` = quem cadastrou. Sem permissão → `NaoEncontrado` (404). Prova exige data; distância/tempos lidos com `UnitFormatter` na unidade de quem edita. Prioridade A/B/C, resultado (tempo + comentário).
- Consultas para outras features: `NoPeriodoAsync` (calendário), `ProximaProvaAsync` (Hoje), `ProvasProximasDoTreinadorAsync` (painel).
- Páginas: `/provas` (atleta: as suas; treinador: `?atleta=`), `/provas/editar/{id?}` (`?atleta=` e `?data=` para nova).
- Provas aparecem no calendário (`cn-fc-prova`, 🏁, prioridade).
