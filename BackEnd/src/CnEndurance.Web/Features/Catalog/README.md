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
| `EstruturaValidator` | Regras da estrutura §4.6 (repetição até 2 níveis, 1–99 vezes, durações, zonas "Z1"/"Z1-Z2", pace/FC/RPE). Mensagens com posição ("Passo 2.1: …") |
| `WorkoutEstimator.Estimar(estrutura, zonas?, modelo?)` | Distância/duração estimadas. Pace do passo: alvo de pace → zona convertida (zonas do atleta ou limiar 5:00/km) → pace típico do tipo de passo. `Completa=false` se há passo livre |
| `PassoForm` / `PassoFormMapper` | Editor ⇄ domínio na **unidade de quem edita** (UnitFormatter): tempo "10:00", distância "800 m"/"1,5", pace "4:30". Operações `adicionar/remover/subir/descer` por caminho ("1.0") |
| `TreinoForm` / `EditorPassos` | Formulário comum e montagem do editor |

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
