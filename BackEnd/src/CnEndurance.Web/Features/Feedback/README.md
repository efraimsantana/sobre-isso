# Features/Feedback

Execução, fotos, conversa e avaliação do treinador (PLANO §4.3, §5, Fase 4).

## Serviços
| Classe | Faz |
|---|---|
| `ExecutionService` | Registro pelo atleta dono: concluído/parcial/não fiz, distância, tempo, pace calculado, FC, RPE 0–10, sensação 1–5, dor, comentário, métricas por modalidade (`MetricasModalidade`; corrida = nenhuma). Em Fortalecimento a tela não pede distância nem mostra pace, e a distância enviada é ignorada (`ModalidadeInfo.TemDistancia`). `CargaSrpe = RPE × minutos`. Treino futuro não pode ser registrado. "Não fiz" → `Status = Skipped`, remove a execução e guarda o motivo como comentário. Depois de gravar chama `ILoadAlertService.OnExecutionRegisteredAsync` (dor → alerta imediato) e `IFeedbackNotifier`. `UndoAsync` (só o atleta dono) desfaz o registro: volta a `Planned`, apaga a execução e a avaliação do treinador; mantém fotos e conversa; sem notificação. |
| `MetricasModalidade` / `FeedbackUi` | Métricas por modalidade e sua exibição. **Ciclismo:** potência média e normalizada (0–2500 W), cadência média (0–250 rpm) e ganho de elevação (0–10000 m), todas opcionais, assim como a distância. A elevação é digitada e exibida em m ou ft (unidade do usuário) e gravada em metros (`elevacaoGanhoM`). No lugar do pace aparece a **velocidade média** (km/h ou mph), mas o banco continua com `PaceMedioSegKm` (s/km). sRPE sem mudança. IF/TSS ficam para a C2. |
| `PhotoService` | Upload (só atleta dono): máx. 5 por treino, 10 MB por arquivo (medido no que foi lido, não no tamanho declarado), formato pelos bytes (JPEG/PNG/WebP/HEIC). `PhotoProcessor` (SkiaSharp) corrige a orientação EXIF, reduz a 1600 px, regrava JPEG **sem metadados** (EXIF/GPS) e gera miniatura de 400 px. Chaves `fotos/{atleta}/{treino}/{foto}.jpg` (+ `_mini.jpg`) — `PhotoService.Prefixo(atleta)` serve para apagar tudo na exclusão de conta (Privacy). `ListAsync` só gera URL pré-assinada depois de `CanViewWorkoutDetailsAsync`. |
| `WorkoutFeedbackService` | Detalhe (atleta dono + treinador que prescreveu), conversa (`WorkoutComment`) e avaliação (`CoachReview`, nota 1–5, só após execução, regravável). |
| `RegisterListService` | Lista de `/registrar`: pendentes (até hoje, 14 dias) e registrados recentes (21 dias). |

## Páginas
- `/registrar` (`Pages/Feedback/Register`) — lista do atleta (navegação inferior).
- `/registrar/{id}` (`Workout`) — formulário + fotos. JS `wwwroot/js/feedback-register.js`: campos condicionais, pace ao vivo (no ciclismo, velocidade ao vivo por script da própria página), compressão no navegador (canvas → JPEG ≤ 1600 px) e envio via fetch.
- `/treinos/{id}/execucao` (`Detail`) — execução, fotos, avaliação e conversa (htmx). No ciclismo mostra velocidade, potência, cadência e elevação; a lista de `/registrar` traz as mesmas métricas resumidas (`FeedbackUi.ResumoMetricas`). Rotas em `FeedbackRoutes`.

## HEIC
Os binários nativos do SkiaSharp (Windows/Linux) **não decodificam HEIC/HEIF**. Na prática o navegador converte antes do envio (o Safari do iPhone decodifica HEIC no canvas). Se um HEIC chegar cru, a foto é rejeitada com mensagem amigável (`PhotoProcessor.MensagemHeic`). Para aceitar HEIC no servidor seria preciso libheif (ex.: Magick.NET) — fora do MVP.

## Pontos de integração
- **Notificações:** `FeedbackNotifier` (implementa `IFeedbackNotifier` sobre `INotificationService`, chamado depois do SaveChanges, melhor esforço): execução registrada → treinador que prescreveu (`TreinoRegistrado`); comentário → a outra parte (`Comentario`); avaliação → atleta (`Avaliacao`). Url: `FeedbackRoutes.Detalhe(id)`.
- **Rate limiting:** a página `/registrar/{id}` (upload de fotos e registro) usa `[EnableRateLimiting(RateLimitPolicies.Upload)]` (só POST).
- **Exclusão de conta (Privacy):** apaga as chaves das linhas `WorkoutPhoto` (foto + miniatura) e também o prefixo `PhotoService.Prefixo(atleta)` (objetos órfãos).
- **Estrutura do treino:** usa `Pages/Shared/_WorkoutStructure.cshtml` (Prescription, `IWorkoutStructureViewService`): zonas convertidas para o pace/FC do atleta.
- **Calendário / Hoje / detalhe do treino:** linkar "Registrar treino" para `FeedbackRoutes.RegistrarTreino(id)` e "Ver execução" para `FeedbackRoutes.Detalhe(id)`.
- **Painel do treinador:** "treinos aguardando avaliação" = treinos do treinador com `Execution != null && Review == null` (link `FeedbackRoutes.Detalhe`).
