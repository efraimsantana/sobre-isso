# Features/Prescription

Prescrição de treinos (`ScheduledWorkout`), envio em massa (`AssignmentBatch`) e a **renderização da estrutura**
de um treino para um atleta.

## API pública — `IPrescriptionService` (scoped)

Use estes métodos em vez de gravar `ScheduledWorkout` direto (Fase 3: copiar semana, aplicar plano, arrastar no
calendário). Retornam `Resultado<T>` (Features/Catalog): `NaoEncontrado` = não existe **ou** sem permissão → 404;
`Invalido` → mostrar `Erros`; `Avisos` = treinos de **outros** treinadores no mesmo dia (§4.7 d, não bloqueia).

| Método | Regra |
|---|---|
| `PrescreverAsync(coachId, IReadOnlyList<RascunhoTreino>, OrigemLote?)` | **Núcleo.** Vínculo Active com TODOS os atletas (senão nada é gravado), modalidade/tipo (`IModalidades`), estrutura válida. Copia o conteúdo (snapshot). Com `OrigemLote` cria o `AssignmentBatch` (ex.: `AssignmentBatchOrigem.CopiaSemana`). `RascunhoTreino.PlanAssignmentId` liga a um plano. Modalidade do treino fora do vínculo (ex.: Fortalecimento num vínculo só de Corrida) gera **aviso**, não bloqueia |
| `CriarAsync(coachId, RascunhoTreino)` | Treino avulso |
| `CriarDoModeloAsync(coachId, templateId, athleteId, data, nota?)` | Modelo do próprio catálogo |
| `PreVisualizarEnvioAsync(coachId, PedidoEnvio, unidade)` | Por atleta: `EstruturaView` com zonas convertidas + conflitos |
| `EnviarAsync(coachId, PedidoEnvio)` | Modelo → atletas e **grupos** (só membros ativos) × datas (≤ 31) → lote |
| `DesfazerLoteAsync(coachId, loteId)` | Remove só os `Planned` (de atletas ativos); sem restantes, apaga o lote |
| `LotesRecentesAsync` / `ObterLoteAsync` | Tela do lote |
| `ObterParaEdicaoAsync(coachId, workoutId)` | Só quem criou: treinador que prescreveu (vínculo ativo) ou o atleta no treino próprio |
| `CustomizarAsync(coachId, workoutId, ConteudoTreino, nota)` | Marca `Customizado=true` se o conteúdo mudou e veio de modelo/lote/plano |
| `RemarcarAsync` / `DuplicarAsync` / `ExcluirAsync` | Só quem criou; treino já registrado (Status ≠ Planned) não muda |
| `ConflitosAsync(coachId, atletas, datas)` | Treinos de outros treinadores nos dias |
| `ExpandirDestinatariosAsync(coachId, atletas, grupos)` | Atletas ativos de atletas+grupos; id alheio → null |
| `ListarDoAtletaAsync(viewerId, athleteId, de, ate)` | Atleta ou treinador ativo (null = sem permissão). `TreinoListado.Proprio` = o treino é de quem está vendo (`CoachId == viewerId`): para o treinador, `false` → só resumo; para o atleta, `true` só nos treinos que ele cadastrou |

Conteúdo: `ConteudoTreino.De(template | scheduledWorkout | trainingPlanItem)`.

### Treinos próprios do atleta

O atleta (papel Atleta) cadastra treinos no **próprio** calendário e gerencia só os que ele cadastrou. Não há tabela
nem migration: treino próprio é um `ScheduledWorkout` com `CoachId == AthleteId` (`ScheduledWorkout.CriadoPeloAtleta`,
não mapeado — em LINQ use `w.CoachId == w.AthleteId`).

- **API:** os mesmos métodos, passando o **próprio id como `coachId`**:
  `CriarAsync(atletaId, new RascunhoTreino(atletaId, data, conteudo, null, nota))`, `ObterParaEdicaoAsync`,
  `CustomizarAsync`, `RemarcarAsync`, `DuplicarAsync`, `ExcluirAsync`. `ListarDoAtletaAsync(atletaId, atletaId, …)`
  devolve `Proprio = true` nos treinos próprios.
- **Autorização:** página com `AthleteOperations.CreateOwnWorkout` (papel Atleta e `userId == athleteId`) /
  `ICoachingAccess.CanCreateOwnWorkout`. `CanEditWorkoutAsync`: treino próprio → só o atleta; treino do treinador → só o
  treinador que prescreveu (o atleta **nunca** altera treino enviado pelo treinador — continua só leitura; registrar
  execução e comentar seguem como antes). Sem permissão → `NaoEncontrado`/null → **404**, também em htmx/JSON.
- **Restrições:** sem modelo (`TemplateId`), plano (`PlanAssignmentId`) ou lote → `NaoEncontrado`; `Customizado` nunca
  é marcado; treino já registrado não muda.
- **Treinadores:** os ativos veem só o **resumo** (como treino de outro treinador); sem detalhes, conversa nem
  avaliação (`CanReviewAsync` é sempre falso). O treino próprio entra na carga do atleta (e nos alertas de carga).
- **Notificações:** criar/alterar/remarcar/excluir e registrar execução de treino próprio **não notificam ninguém**
  (`PrescriptionNotifier`, `FeedbackNotifier`). O lembrete diário do treino de amanhã vale também para ele (sem "com …").
- **Rotas** (`MeusTreinosRoutes`): `/meus-treinos` (lista), `/meus-treinos/novo?data=yyyy-MM-dd`,
  `/meus-treinos/{id}/editar` (treino do treinador → 404).
- Testes da matriz de acesso: `tests/CnEndurance.Tests/Integration/TreinoProprioAccessTests.cs`.

### Notificações

`PrescriptionNotifier` (implementa `IPrescriptionNotifier` sobre o `INotificationService`), chamado pelo serviço
DEPOIS do SaveChanges, em melhor esforço: treinos novos → **uma** `NovoTreino` por atleta por operação
(avulso, envio, cópia de semana, plano); treino alterado/remarcado ou removido → atleta, só se for de hoje em diante.
Treino próprio do atleta (`CoachId == AthleteId`) → ninguém é notificado.
URL: `/calendario?data=yyyy-MM-dd`. `NoOpPrescriptionNotifier` fica disponível para testes.

## Renderização da estrutura (reutilizável)

Para Calendar, Hoje, detalhe do treino e Feedback:

```csharp
// PageModel (depois de autorizar o acesso ao treino)
var view = await structureViews.ParaTreinoAsync(treino, currentUser.Unidade); // IWorkoutStructureViewService
// várias de uma vez: ParaTreinosAsync(treinos, unidade) → dicionário por Id
```
```cshtml
<partial name="_WorkoutStructure" model="view" />   @* Pages/Shared/_WorkoutStructure.cshtml *@
```

- Zonas resolvidas com as zonas ATUAIS do atleta + modelo do treinador que prescreveu (`ZoneResolver`):
  "Z4 · 4:27–4:44/km · 160–168 bpm"; unidade de quem vê (km/mi; tiros &lt; 1000 m ficam em metros).
- Atleta sem referências → mostra só a zona e o aviso para o treinador preencher (`EstruturaView.AvisoSemZonas`).
- **Ciclismo** (alvo de cada passo; as zonas são as da linha de ciclismo do atleta, sem o modelo do treinador):
  - `Zona` = zona de potência: "Z4 · 228–263 W" (sem FTP, "Z4 · 91–105% FTP");
  - `Potencia` = % do FTP: "88–94% FTP · 220–235 W" (sem FTP, só o %);
  - `ZonaFc` = zona de FC: "Z2 · 114–137 bpm" (sem FC, "Z2 · zona de FC");
  - a cadência do passo entra depois do alvo ("Z4 · 228–263 W · 85–95 rpm"); o passo `Corrida` aparece como "Pedal";
  - etiqueta "Indoor" (`EstruturaView.Indoor`) e avisos `AvisoSemFtp` / `AvisoSemFc` só quando o treino usa esse alvo.
- Inclui observações e a estimativa ("≈ 8,5 km · 52:00").
- Versão pura, sem banco: `WorkoutStructureRenderer.Montar(estrutura, zonas, modelo, unidade, paraAtleta, modalidade)`.

## Páginas (papel Coach)

| Rota | |
|---|---|
| `/enviar` (`?modelo=`, `?atleta=`) | Modelo → atletas/grupos → datas → pré-visualização por atleta → enviar |
| `/enviar/lote/{id}` | Treinos do envio e **desfazer** |
| `/atletas/{athleteId}/treinos` (`?de=yyyy-MM-dd`) | Lista de 14 dias: próprios com estrutura e ações (editar, remarcar, duplicar, excluir); de outros treinadores só resumo |
| `/atletas/{athleteId}/treinos/novo` (`?data=`, `?modelo=`) | Treino avulso (do zero ou de um modelo), aviso de conflito via htmx |
| `/treinos/{id}/editar` | Customizar / remarcar / excluir |

Sem vínculo ativo, treino de outro treinador → **404**. Atleta (sem papel Coach) → AccessDenied.

**Integração:** a lista `/atletas` (atalhos Catálogo / Enviar treino / Modelo de zonas e ícones por atleta), a ficha
`/atletas/{id}` e o perfil já linkam estas rotas; Feedback usa `_WorkoutStructure`, e a lista do treinador linka
"Ver execução" (`FeedbackRoutes.Detalhe`). O calendário (Fase 3) pode linkar "novo treino" para
`/atletas/{id}/treinos/novo?data=yyyy-MM-dd` e "editar" para `/treinos/{id}/editar`.
