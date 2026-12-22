# Features/Plans

Planos de N semanas e copiar semana (PLANO §4.2, Fase 3). Só o treinador dono (§5).

## Regras de datas (`PlanDates`, puro e testado)
- Semana = segunda a domingo. Aplicar a partir de uma data: a semana 1 é a semana da data de início; itens que cairiam antes do início são pulados (semana parcial).
- Copiar semana: mesmo dia da semana na semana de destino (origem/destino normalizados para a segunda).

## Serviços
| Classe | Faz |
|---|---|
| `IPlansService` | CRUD do plano (1–104 semanas; reduzir semanas apaga itens excedentes), arquivar, duplicar; itens do catálogo ou avulsos (um bloco com duração/distância + zona; no ciclismo, zona de potência até Z7) — sempre snapshot; copiar semana dentro do plano. `AplicarAsync`: um `PlanAssignment` por atleta (atletas + grupos via `ExpandirDestinatariosAsync`) + **`PrescreverAsync`** (vínculo, modalidade, uma notificação `NovoTreino` por atleta). `DesfazerAplicacaoAsync`: remove os `Planned`; sem restantes apaga a aplicação. |
| `ICopyWeekService` | Copia os treinos DESTE treinador na semana para outra semana / outros atletas / grupos via `PrescreverAsync` com `OrigemLote(CopiaSemana)` — desfazível em `/enviar/lote/{id}` (Prescription). |

## Páginas (papel Coach)
- `/planos`, `/planos/{id}` (grade semana × dia com htmx: `?handler=NovoItem|Celula` GET, `AdicionarItem|RemoverItem` POST), `/planos/{id}/aplicar`.
- `/atletas/{athleteId}/copiar-semana?semana=yyyy-MM-dd`.
- Plano/atleta de outro treinador → 404.
