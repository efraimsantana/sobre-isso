# Features/Catalog

Catálogo de treinos do treinador (`WorkoutTemplate`) e as peças comuns de **conteúdo de treino** usadas também
pela prescrição (e pelos planos na Fase 3).

## Serviço

`ICatalogService` (scoped) — tudo filtrado pelo treinador dono; de outro treinador → `null`/`NaoEncontrado` (404):
`ListarAsync(coachId, FiltroCatalogo)`, `ObterAsync`, `TagsAsync`, `CriarAsync`, `AtualizarAsync`, `DuplicarAsync`,
`ArquivarAsync`. Ao salvar, calcula `DistanciaEstimadaM`/`DuracaoEstimadaSeg` com limiar de referência 5:00/km.
Editar um modelo **não** altera treinos já prescritos (snapshot).

`Resultado<T>` (`Ok` / `NaoEncontrado` / `Invalido` + `Erros` + `Avisos`) é o retorno padrão de Catalog e Prescription.

## Peças puras (com testes)

| Tipo | Para quê |
|---|---|
| `EstruturaValidator.Validar(estrutura, modalidade)` | Regras da estrutura §4.6 (repetição até 2 níveis, 1–99 vezes, durações, zonas "Z1"/"Z1-Z2", pace/FC/RPE). Em Fortalecimento: sem distância nem zona/pace/FC, passo Exercício exige `ExercicioPrescrito` (nome, séries 1–20, reps 1–100 **ou** tempo, carga coerente com o tipo, descanso até 15 min). Em Ciclismo: ver abaixo. Mensagens com posição ("Passo 2.1: …") |
| `WorkoutEstimator.Estimar(estrutura, zonas?, modelo?, modalidade)` | Distância/duração estimadas. Pace do passo: alvo de pace → zona convertida (zonas do atleta ou limiar 5:00/km) → pace típico do tipo de passo. Exercício de força: `ExercicioPrescrito.DuracaoEstimadaSeg()` (séries × reps × 3 s ou tempo, × 2 por lado, + descansos). Em Fortalecimento a distância é nula; em Ciclismo só existe se todos os passos forem por distância. `Completa=false` se há passo livre |
| `PassoForm` / `PassoFormMapper` | Editor ⇄ domínio na **unidade de quem edita** (UnitFormatter): tempo "10:00", distância "800 m"/"1,5", pace "4:30"; exercício: séries, "8-12" ou tempo, carga em kg ("62,5"), descanso "1:30". Operações `adicionar/remover/subir/descer` por caminho ("1.0") |
| `TreinoForm` / `EditorPassos` | Formulário comum e montagem do editor. `TreinoForm.Modalidade` vem do tipo; só o tipo compartilhado **Descanso** (presente em todas as modalidades) usa a modalidade escolhida no formulário (`TiposTreino.ModalidadeDe(tipo, escolhida)`). O formulário (`_TreinoCampos`) escolhe a **modalidade** (escolha segmentada, some com uma só habilitada) e depois o **tipo** em chips com a cor do calendário, só os da modalidade (os grupos ocultos ficam desabilitados e não são enviados; `site.js` `[data-cn-tipo-escolha]`, também usado no item avulso do plano). Trocar modalidade ou tipo dispara a ação htmx `modalidade`, que troca os passos iniciais quando ainda não foram editados. O filtro de `/catalogo` aceita `?modalidade=` |

## Ciclismo (docs/PLANO-CICLISMO.md §3)

- **Alvos** (`ModalidadeInfo.AlvosPermitidos`): zona de potência (`Zona`, Z1–Z7), potência em % do FTP (`Potencia`, 30–200,
  valor único = min igual ao max), zona de FC (`ZonaFc`, Z1–Z5), FC, RPE e livre. Pace é recusado; nas outras modalidades,
  potência, zona de FC e cadência é que são recusadas.
- **Zona por modalidade:** `EstruturaValidator.ZonaValida(valor, modalidade)` e `ZonaFcValida(valor)`; o plano rápido
  (`PlansService`) usa a mesma regra. Z6 não vale na corrida.
- **Cadência** é campo do passo, junto do alvo: "90" ou "85-95" (30–150 rpm) → `CadenciaMin`/`CadenciaMax`.
- **Indoor/rolo** é do treino: `TreinoForm.Indoor` ⇄ `EstruturaTreino.Indoor` (desmarcado = nulo). Fora do ciclismo é ignorado.
- **Editor** (`EditorPassosView`): `TiposPasso` (sem Exercício), `Alvos` e `OpcoesZona(alvo, atual)`; o passo `Corrida` aparece
  como "Pedal". Passos iniciais: 15 min Z1-Z2, pedal livre e 10 min Z1.
- **Estimativa:** passo por tempo soma só duração. Passo por distância estima o tempo pela velocidade de referência
  (Z1 22 km/h, Z2 27, Z3 30, Z4+ 33; sem zona 27; %FTP usa a zona em que cai o meio da faixa), em `WorkoutEstimator`.

## Editor de passos (htmx)

Partial `Pages/Catalog/_EditorPassos.cshtml` (modelo `EditorPassosView`). A página que o hospeda precisa:

1. de um `<form method="post">` com os campos `Input.*` (o editor posta o formulário inteiro);
2. de um handler `OnPostPassosAsync(string? acao, string? caminho, TipoPasso? tipo)` que chama
   `EditorPassos.Processar(...)` e devolve `Partial("/Pages/Catalog/_EditorPassos.cshtml", view)`.

Exemplos: `Pages/Catalog/Edit.cshtml.cs` (prévia genérica) e `Pages/Prescription/TreinoAtletaPageBase.cs`
(prévia nas zonas do atleta). `_TreinoCampos.cshtml` = nome/tipo/descrição.

## Páginas

`/catalogo` (lista, busca, tipo, tag, arquivados) · `/catalogo/treino` (novo) · `/catalogo/treino/{id}` (editar,
duplicar, arquivar/desarquivar, enviar). Só papel Coach.

Pendência opcional do plano (§4.7 a): "aplicar alterações aos treinos futuros não customizados" — não implementado.
