# Plano: treinos de fortalecimento / musculação

> Status: **F1 implementada** na branch `feat/fortalecimento-f1` (17/12/2026); F2–F4 pendentes. Decisões de treino
> independente, kg para todos e lista completa de tipos fechadas na mesma data. Amplia o §4.0 do `PLANO.md` (modalidades) e antecipa parte da Fase 8, mas com uma
> modalidade que não é de endurance. Leia junto com `docs/ARQUITETURA.md`, `Features/Catalog/README.md` e
> `Features/Prescription/README.md`.

## 1. Situação atual

Hoje **já existe** o tipo `TipoTreino.Fortalecimento` (cor `#14B8A6`), mas ele fica **dentro da modalidade Corrida** e
usa a mesma estrutura de passos da corrida:

| Ponto | Como está | Problema para musculação |
|---|---|---|
| `EstruturaTreino` / `PassoTreino` (jsonb) | Passos com `Duracao` (tempo/distância/livre) e `Alvo` (zona, pace, FC, RPE) | Não tem exercício, séries, repetições, carga nem descanso entre séries |
| `TipoPasso.Exercicio` | Existe, mas é só um passo "parado" com tempo livre e observação | O treinador acaba escrevendo tudo em texto livre |
| Plano rápido (`PlansService`, linha ~358) | Fortalecimento vira um passo `Exercicio` com duração/zona | Zona não faz sentido em força |
| `WorkoutEstimator` | Soma tempo; passos `Exercicio` não somam distância | Não estima duração a partir de séries × descanso |
| `WorkoutExecution` | Distância, tempo, pace, FC, RPE, sensação, dor | Não registra carga usada nem séries feitas; a tela pede distância e mostra pace |
| `MetricasModalidade` | `Dictionary<string, decimal>` por modalidade | Não guarda dados por exercício |
| Carga (`LoadCalculator`) | sRPE (RPE × min) total + volume em metros por modalidade | O sRPE já serve. O volume em metros não se aplica |
| Vínculo (`CoachingRelationship.Modalidades[]`) | Só `Corrida` | Não dá para vincular um treinador "de força" de forma explícita |

O enum `Modalidade` é gravado como texto e a estrutura é jsonb, então boa parte da mudança **não exige migration**.

## 2. Decisão principal: nova modalidade `Fortalecimento`

**Decidido:** criar `Modalidade.Fortalecimento` em vez de continuar com um tipo dentro de Corrida. A sessão de força é
um **treino independente** (`ScheduledWorkout` próprio, com registro, dono e avaliação próprios), e não um bloco dentro
do treino de corrida. Força curta feita na mesma saída da corrida (educativos, core de 10–15 min) continua como passo
`Exercicio` simples (tempo + observação) dentro do treino de corrida.

Por quê:
- O sistema já ramifica por modalidade em `TiposTreino.PorModalidade`, `IModalidades.TipoValido`,
  `MetricasModalidade`, volume por modalidade em `LoadCalculator`/`LoadAlertRules`, `Modalidades[]` do vínculo e do
  perfil do treinador. Uma modalidade nova reaproveita todos esses pontos.
- Atende o cenário do `PRODUCT.md`: atleta com **treinador de corrida + treinador de fortalecimento**.
- Liga e desliga por ambiente com `Modalidades:Habilitadas` (feature flag pronta): `["Corrida", "Fortalecimento"]`.
- Zonas, pace e distância simplesmente não se aplicam a essa modalidade (sem `if` espalhado por tipo).

**Compatibilidade:** `TipoTreino.Fortalecimento` dentro de Corrida continua válido (há treinos, modelos e planos
gravados com ele). Ele passa a significar "fortalecimento rápido dentro da planilha de corrida" (ex.: educativos,
core de 15 min) e some do menu de criação numa fase posterior, sem apagar nada.

### 2.1 Tipos de treino da modalidade

**Decidido: lista completa.** Acrescentar em `TipoTreino` e em `TiposTreino.PorModalidade[Fortalecimento]`:

| Enum | Rótulo | Cor (proposta) | Uso |
|---|---|---|---|
| `Forca` | Força | `#0D9488` | Cargas altas, poucas repetições |
| `Hipertrofia` | Hipertrofia | `#059669` | Volume, 8–12 repetições |
| `ResistenciaMuscular` | Resistência muscular | `#10B981` | Muitas repetições, carga leve |
| `Potencia` | Potência | `#84CC16` | Pliometria, saltos, explosão |
| `Core` | Core | `#2DD4BF` | Abdômen, lombar, estabilização |
| `Mobilidade` | Mobilidade | `#06B6D4` | Mobilidade e alongamento |
| `Funcional` | Funcional / Circuito | `#22C55E` | Circuito, funcional |
| `Prevencao` | Prevenção | `#5EEAD4` | Educativos e preventivo para corredor |
| `Descanso` | Descanso | `#525252` (já existe) | Reaproveita o valor atual do enum |

Cores em uma família verde-água/verde/ciano, para a força ser reconhecida de longe sem colidir com as da corrida
(azul, roxo, âmbar, vermelho, amarelo, marrom, laranja, cinza). O tipo sempre leva o nome junto da cor (Rótulo Sempre
Rule do `DESIGN.md`). Conferir o contraste no tema claro e no escuro ao implementar e registrar as cores em `DESIGN.md`.

> Validar a lista com o treinador antes de codar: é o que aparece como etiqueta no calendário. Cores novas precisam
> seguir o `DESIGN.md` (contraste no tema escuro) e não colidir com as da corrida.

## 3. Estrutura do treino de força (jsonb, sem migration)

Reaproveitar `EstruturaTreino` → `PassoTreino`, que já é o formato único de catálogo, plano e treino prescrito. Tudo
que copia estrutura (catálogo → plano → prescrição, copiar semana, envio em massa, desfazer lote) passa a funcionar
sem mudança.

Acrescentar um objeto opcional em `PassoTreino`, usado só quando `Tipo == TipoPasso.Exercicio`:

```csharp
public class PassoTreino
{
    // ... campos atuais
    /// <summary>Só para TipoPasso.Exercicio na modalidade Fortalecimento.</summary>
    public ExercicioPrescrito? Exercicio { get; set; }
}

public class ExercicioPrescrito
{
    public Guid? ExercicioId { get; set; }          // item da biblioteca (Fase F3); nulo = nome livre
    public string Nome { get; set; } = "";          // snapshot do nome (como Nome do treino)
    public int Series { get; set; }                 // 1..20
    public int? RepeticoesMin { get; set; }         // "8-12" → 8 e 12; "10" → 10 e 10
    public int? RepeticoesMax { get; set; }
    public int? TempoSeg { get; set; }              // isometria / por tempo (prancha 45 s), em vez de reps
    public bool PorLado { get; set; }               // unilateral ("cada perna")
    public CargaPrescrita? Carga { get; set; }
    public int? DescansoSeg { get; set; }           // entre séries
    public string? Cadencia { get; set; }           // "3-1-1-0" (excêntrica-pausa-concêntrica-pausa)
}

public enum TipoCarga { Livre, Kg, PercentualRm, PesoCorporal, Rpe, Rir }

public class CargaPrescrita
{
    public TipoCarga Tipo { get; set; }
    public decimal? Min { get; set; }               // kg sempre em quilos (métrico no banco)
    public decimal? Max { get; set; }
}
```

- **Circuito / bi-set / superset** = `TipoPasso.Repeticao` com `Vezes` = voltas e sub-passos `Exercicio`. O editor e o
  `EstruturaValidator` já suportam repetição aninhada (máximo de níveis em `MaxNivelRepeticao`).
- **Aquecimento/mobilidade** continuam como passos `Aquecimento`/`Outro` com tempo livre.
- `EstruturaValidator`: regras novas para `Exercicio` com `Exercicio != null` (nome obrigatório até 120 caracteres,
  séries 1–20, reps 1–100, min ≤ max, reps **ou** tempo, carga coerente com o tipo: %RM 1–110, RPE 1–10, RIR 0–10,
  kg 0–500, descanso até 15 min) e proibição de `Alvo` zona/pace em treino da modalidade Fortalecimento.
- Treinos antigos (sem `Exercicio`) continuam válidos: o objeto é opcional e `DomainJson` ignora nulos.

### 3.1 Unidades

`UnitFormatter` concentra **toda** formatação. Acrescentar `FormatarCarga(CargaPrescrita)` e
`TryParseCarga`. **Decidido:** carga sempre em **kg para todos**, independente da unidade de distância do perfil (banco
também em kg). Libras ficam fora do escopo e podem entrar depois sem migration. Texto padrão do exercício, também centralizado: `Agachamento livre · 4 × 8–10 · 60 kg · desc. 1:30`.

### 3.2 Estimativa de duração

`WorkoutEstimator` ganha um ramo para `Exercicio` com detalhe:
`duração ≈ séries × (reps × 3 s ou TempoSeg) × (PorLado ? 2 : 1) + (séries − 1) × descanso`; repetição multiplica
pelas voltas como hoje. Distância fica nula. Isso alimenta a duração planejada da carga (§6).

## 4. Telas

Seguir `DESIGN.md` ("A Planilha de Pista") e os tokens `--cn-*`. Exercício deve ser lido como uma linha de planilha.

| Tela | Mudança |
|---|---|
| Criar/editar treino (catálogo `Pages/Catalog/Edit`, prescrição `Pages/Prescription/New|Edit`, treino próprio `MeusTreinosNovo|Editar`, item de plano) | Seletor de **modalidade** no topo (só aparece com mais de uma habilitada). Em Fortalecimento, o tipo filtra para os tipos da seção 2.1 e o editor de passos (`_EditorPassos`) mostra a **linha de exercício**: nome · séries × reps (ou tempo) · carga · descanso · observação, e os botões "Exercício", "Circuito (voltas)", "Aquecimento". Some duração/alvo de zona/pace. |
| Passos iniciais (`TreinoForm.PassosIniciais`) | Em Fortalecimento: Aquecimento (livre) + 1 exercício vazio. |
| Plano rápido (`PlansService` ~358) | Em Fortalecimento, o campo de zona some; cria um passo `Exercicio` livre. |
| Hoje / Calendário / detalhe (`WorkoutStructureView`) | Lista de exercícios em formato de planilha, com circuito agrupado ("3 voltas"). Ícone de modalidade (ex.: `bi-heart-pulse` ou `bi-activity`) além da cor do tipo. |
| Registrar execução (`Pages/Feedback/Workout`) | Em Fortalecimento: **esconde distância e pace**; mantém tempo total, RPE, sensação, dor, comentário, fotos. Fase F2: checklist por exercício com carga/reps feitas (seção 5). |
| Conflito de dia | O aviso já existente ("Já existe Fortalecimento de Fulano neste dia") passa a mostrar a modalidade. |

## 5. Execução

**F1 (sem migration):** `WorkoutExecution` como está. Para Fortalecimento, `ExecutionService.Validar` passa a ignorar
distância/FC e exige só tempo, RPE e sensação. sRPE continua `RPE × minutos`, que é o método validado para força
(Foster) e já soma na carga semanal.

**F2 (migration `Feedback_ExecucaoExercicios`):** nova coluna jsonb `DetalhesExecucao` em `WorkoutExecution`:

```csharp
public class ExecucaoExercicio
{
    public string Caminho { get; set; } = "";       // posição do passo na estrutura ("2" ou "3.1")
    public string Nome { get; set; } = "";
    public bool Feito { get; set; }
    public List<SerieExecutada> Series { get; set; } = [];
}
public class SerieExecutada { public int? Reps { get; set; } public decimal? CargaKg { get; set; } public int? TempoSeg { get; set; } }
```

Não usar `MetricasEspecificas` (só guarda `decimal` por chave). A tela vem pré-preenchida com o prescrito; o atleta só
ajusta o que mudou ("fiz 4 × 8 com 60 kg" vira um toque). Derivado: **volume-load** (Σ reps × kg) por treino.

## 6. Carga e alertas

- **sRPE:** sem mudança; o treino de força já entra na carga semanal total (todas as modalidades, todos os treinadores).
- **Volume em metros:** Fortalecimento não tem distância; garantir que `LoadCalculator` não crie a chave com 0 nem
  `LoadAlertRules` compare volume dessa modalidade (hoje compara por `VolumeRealM.Keys`). Acrescentar
  `NomeModalidade(Fortalecimento) => "fortalecimento"`.
- **Tela de carga:** para Fortalecimento mostrar **sessões e tempo** por semana (e volume-load depois da F2), não km.
- **Alerta de dor:** continua igual (vale para qualquer modalidade).
- **Lembrete diário / lista de registro:** já filtram só `Descanso`; conferir se usam `TipoTreino.Descanso` da
  modalidade nova (mesmo enum, então funciona).

## 7. Vínculo, permissões e treinador

- Perfil do treinador e solicitação (`SolicitacaoTreinadorService`) já aceitam `Modalidades[]` validadas por
  `IModalidades`; com a flag ligada o treinador marca "Fortalecimento".
- Vínculo: `CoachingRelationship.Modalidades[]` passa a poder ter `Fortalecimento`. **Decisão:** a prescrição deve
  exigir que a modalidade do treino esteja no vínculo? Proposta: **sim, mas só avisar na F1** (não bloquear), para
  não quebrar vínculos existentes que só têm Corrida; bloquear depois de migrar os vínculos.
- Autorização: nada muda. `WorkoutOperations`, `CanViewWorkoutSummaryAsync`/`DetailsAsync`, 404 sem permissão e
  treino próprio do atleta (`CoachId == AthleteId`) valem igual para a modalidade nova.
- Zonas (`Features/Zones`): não se aplicam; a tela de zonas não deve oferecer Fortalecimento.

## 8. Biblioteca de exercícios (F3, migration `Catalog_Exercicios`)

Entidade nova `Exercicio : ICoachOwned` (`CoachId` nulo = exercício do sistema): `Nome`, `GrupoMuscular` (enum),
`Equipamento` (enum: Livre, Halter, Barra, Máquina, Elástico, Kettlebell, Peso corporal…), `Instrucoes?`, `VideoUrl?`
(link http/https validado como o `LinkAtividadeExterna`), `Arquivado`.

- Seed de uns 60 exercícios comuns para corredor (agachamento, afundo, stiff, elevação de panturrilha, prancha,
  ponte de glúteo, step-up, nórdico…).
- No editor, o nome vira um autocomplete htmx (sistema + do treinador); o passo guarda `ExercicioId` + snapshot do
  `Nome` (editar a biblioteca não altera treinos já prescritos, mesmo princípio do catálogo).
- Até a F3, o autocomplete pode sugerir nomes já usados pelo treinador (consulta no jsonb dos modelos), sem tabela.
- Vídeo: só link externo no começo; upload para o MinIO fica para depois (custo de armazenamento e moderação).

## 9. Fora do escopo (por enquanto)

- Cálculo de 1RM estimado e progressão automática de carga (% do 1RM calculado a partir das execuções).
- Exportar treino de força para relógio (`.FIT` de treino tem suporte limitado a força; ver
  `docs/PLANO-INTEGRACAO-STRAVA.md`). Na importação futura, atividade Strava `WeightTraining` → Fortalecimento.
- Periodização de força dentro do plano (ondulatória/linear) além do que o plano de N semanas já permite.

## 10. Fases e entregas

Cada fase entra em produção sozinha, com a flag `Modalidades:Habilitadas` desligada até a F1 terminar.

**F1: prescrever e registrar (sem migration)** — implementada. Desvios do plano:
- Não há seletor de modalidade separado: a modalidade é **derivada do tipo** (`TiposTreino.ModalidadeDe`), já que os
  tipos de força só existem em Fortalecimento. O seletor de tipo agrupa as opções por modalidade (`<optgroup>`) e, ao
  trocar de modalidade, o editor re-renderiza (ação htmx `modalidade`) e troca os passos iniciais se ainda não foram editados.
- Descanso continua um tipo só (fica no grupo de Corrida; também é válido em Fortalecimento).
- Execução: só a distância (e o pace) somem; FC média continua opcional.
- `DevSeeder` cria `forca@teste.local` (treinadora de fortalecimento) vinculada ao atleta de teste; a flag fica ligada
  em `appsettings.Development.json` e nos testes, desligada em produção.

1. `Domain`: `Modalidade.Fortalecimento`, tipos novos em `TipoTreino` + `TiposTreino` (rótulo, cor), `ExercicioPrescrito`/`CargaPrescrita` em `Json.cs`.
2. `UnitFormatter`: carga (kg) e texto padrão do exercício. Testes unitários.
3. `EstruturaValidator` + `PassoFormMapper` (form ⇄ domínio do exercício) + `WorkoutEstimator`. Testes unitários.
4. Editor (`_EditorPassos`, `EditorPassosView`, `TreinoForm`) com seletor de modalidade e linha de exercício; catálogo, prescrição, treino próprio e plano.
5. Visualização (`WorkoutStructureView`) em Hoje, Calendário e detalhe.
6. Execução: `ExecutionService.Validar` por modalidade e tela sem distância/pace.
7. Carga: volume só para modalidades com distância; resumo por sessões/tempo.
8. Vínculo/perfil: aviso de modalidade fora do vínculo; `DevSeeder` com um treinador de fortalecimento vinculado ao atleta de teste.
9. Docs: `PLANO.md` §4.0, `PRODUCT.md`, READMEs de Catalog/Prescription/Feedback/Load.

**F2: execução por exercício** (migration `Feedback_ExecucaoExercicios`): checklist com séries/carga, volume-load, exibição para o treinador na avaliação.

**F3: biblioteca de exercícios** (migration `Catalog_Exercicios`): entidade, seed, autocomplete, página de gestão no catálogo.

**F4: limpeza**: tirar `TipoTreino.Fortalecimento` do menu de Corrida (mantendo leitura dos antigos) e passar a exigir a modalidade no vínculo.

## 11. Testes

- **Unitários:** validador do exercício (limites, reps × tempo, carga por tipo), mapper form ⇄ domínio (kg,
  "8-12", circuito), estimador de duração, `TiposTreino.EhValido` da modalidade nova, `LoadCalculator` sem volume
  para força, texto formatado.
- **Integração** (`[Collection(AppCollection.Name)]`, dados únicos com `TestData.Email()`): criar modelo, prescrever,
  copiar semana e aplicar plano de força; registrar execução sem distância; treino próprio de força do atleta;
  serialização jsonb ida e volta com e sem `Exercicio` (treinos antigos continuam abrindo).
- **Acesso indevido** (obrigatório, modelo `CoachingAccessTests.cs`): treinador sem vínculo → 404 no treino de força e
  nos handlers htmx do editor; outro treinador vê só resumo; F2: detalhes de execução só depois de
  `CanViewWorkoutDetailsAsync`.
- **Flag desligada:** com `Habilitadas = ["Corrida"]`, criar treino de Fortalecimento falha com
  "Tipo de treino não disponível para esta modalidade".
- **E2E** (opcional, `CN_E2E=1`): treinador prescreve circuito de força → atleta vê no Hoje no celular → registra.

## 12. Decisões em aberto

1. ~~Lista final de tipos de treino e cores (seção 2.1).~~ **Decidido:** lista completa; cores propostas na seção 2.1.
2. ~~Libras para quem usa milhas, ou kg para todos?~~ **Decidido:** kg para todos.
3. Exigir a modalidade no vínculo para prescrever (aviso na F1 e bloqueio na F4?).
4. A F2 (carga por série) é necessária para o primeiro uso real ou dá para começar só com RPE + tempo + comentário?
5. Seed da biblioteca: quem cura a lista inicial de exercícios e os vídeos?
