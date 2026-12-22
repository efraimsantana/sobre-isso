# Plano: treinos de ciclismo

> Status: **C1 implementada** (22/12/2026; flag desligada em produção até ser ligada em `Modalidades:Habilitadas`). Planejado em 22/12/2026. Decisões de zonas (7 zonas Coggan), alvo de potência (% do FTP), volume em
> tempo e marcação Indoor fechadas na mesma data. Detalha a **Fase 8** do `PLANO.md` (§4.0, §4.6, §4.7). Leia junto
> com `docs/ARQUITETURA.md`, `docs/PLANO-FORTALECIMENTO.md` (precedente de modalidade nova),
> `Features/Catalog/README.md`, `Features/Zones/README.md` e `Features/Load/README.md`.

## 1. Situação atual

O modelo nasceu multiesporte, então boa parte do ciclismo **já existe** e está só desligada:

| Ponto | Como está | Falta para ciclismo |
|---|---|---|
| `Modalidade.Ciclismo` (`Domain/Enums.cs`) | Existe; `Modalidades:Habilitadas` só liga Corrida (e Fortalecimento em dev) | Ligar a flag |
| `TiposTreino.PorModalidade[Ciclismo]` | Só `Fortalecimento` e `Descanso` (placeholder) | Tipos próprios; `ModalidadeDe` e `Rotulo`/`Cor` |
| `AthleteZones` | Uma linha por atleta e modalidade; coluna `ftp_watts` já criada na `Initial` | Usar `FtpWatts`; FC de bike separada da de corrida (já é: outra linha) |
| `ModeloZonas` / `DefinicaoZona` (jsonb) | 5 zonas por % do pace de limiar e da FC | % do FTP; modelo padrão de 7 zonas |
| `ZoneResolver` | Converte zona em faixa de pace/FC | Faixa de potência (W) |
| `EstruturaValidator` / plano rápido | Zona só `Z1…Z5` (regex fixa) | Zona por modalidade (`Z1…Z7` no ciclismo) |
| `TipoAlvo` (`Domain/Json.cs`) | Já tem `Potencia` e `Cadencia`, não usados | Semântica, editor, validação e exibição |
| `WorkoutEstimator` | Tempo ↔ distância pelo pace | Bike: duração pelo tempo, sem inventar distância |
| `MetricasModalidade` (`ExecutionService.cs`) | Ciclismo já prevê potência média e cadência média | Potência normalizada e ganho de elevação |
| `UnitFormatter` | `FormatarVelocidade` e `FormatarRitmo(Ciclismo)` prontos | Potência, %FTP, cadência, elevação (m/ft) |
| `LoadCalculator` / `LoadAlertRules` | Volume = metros por modalidade com distância | Ciclismo medido em **tempo** |
| `ResumoSemana` (tela Hoje) | Soma a distância de **todas** as modalidades com distância | Separar por modalidade (km de bike não pode somar com km de corrida) |
| Vínculo / perfil do treinador / `ModalidadeProva` | Já aceitam `Ciclismo` via `IModalidades` | Nada além da flag |

O enum é gravado como texto, a estrutura e as zonas são jsonb e a coluna de FTP já existe, então a **C1 não exige
migration**.

## 2. Decisões

1. **Modalidade própria, treino independente**, como no Fortalecimento: liga por `Modalidades:Habilitadas`
   (`["Corrida", "Fortalecimento", "Ciclismo"]`), sem `if` por tipo espalhado. Brick (bike + corrida em sequência) fica
   para a Fase 10.
2. **Zonas: 7 zonas Coggan por % do FTP** (padrão de TrainingPeaks/Zwift), com FC opcional. A validação de zona passa a
   depender da modalidade.
3. **Potência prescrita em % do FTP**; o atleta vê também os watts calculados pelo FTP **atual** dele
   ("88–94% FTP · 220–235 W"), mesmo princípio da zona (§4.7 b). Funciona em envio em massa, planos e catálogo.
   Watts absolutos não entram na C1.
4. **Volume semanal do ciclismo em tempo (horas)**: carga, alerta de aumento de volume e resumo da semana. Km aparece
   só como informação no registro e no histórico.
5. **Indoor/rolo é uma marcação do treino**, não um tipo: `EstruturaTreino.Indoor` (jsonb), combinável com qualquer
   tipo (Sweet Spot no rolo ou na rua).
6. **Modalidade continua derivada do tipo** (`TiposTreino.ModalidadeDe`), como na F1 do Fortalecimento: os tipos de
   ciclismo são valores próprios do enum, então o seletor de tipo (agrupado por modalidade) já basta.

### 2.1 Tipos de treino

Acrescentar em `TipoTreino` e em `TiposTreino.PorModalidade[Ciclismo]` (tirar o `Fortalecimento` placeholder de lá;
`Descanso` continua compartilhado e fica no grupo de Corrida do seletor):

| Enum | Rótulo | Zona típica | Uso |
|---|---|---|---|
| `Recuperacao` | Recuperação | Z1 | Giro leve |
| `Endurance` | Endurance | Z2 | Base aeróbica |
| `PedalLongo` | Longo | Z2 | Longão de bike |
| `PedalTempo` | Tempo | Z3 | Ritmo sustentado |
| `SweetSpot` | Sweet Spot | Z3–Z4 (88–94%) | Blocos longos abaixo do limiar |
| `Limiar` | Limiar | Z4 | Intervalos no FTP |
| `Vo2Max` | VO2máx | Z5 | Intervalos de 3–8 min |
| `Sprint` | Sprint / Anaeróbico | Z6–Z7 | Tiros curtos, força explosiva |
| `ProvaCiclismo` | Prova | — | Prova ou simulado |

Nomes com prefixo onde colidiriam com tipos de corrida (`Prova`, `Longao`, `TempoRun`). Cores numa família
**rosa/magenta/fúcsia**, para a bike ser reconhecida de longe sem colidir com corrida (azul, roxo, âmbar, vermelho,
amarelo, marrom, laranja, cinza) nem com força (verde-água/verde/ciano). Valores a fechar com o `DESIGN.md` (contraste
nos dois temas, Rótulo Sempre Rule) e registrar lá. **Atenção:** o `DESIGN.md` reserva `#3B82F6` como cor da modalidade
Ciclismo, mas ela já é a cor de Rodagem: trocar a cor da modalidade para a família nova. Ícone da modalidade:
`bi-bicycle`.

> Validar a lista com o treinador antes de codar (é a etiqueta do calendário).

## 3. Estrutura do treino (jsonb, sem migration)

Reaproveitar `EstruturaTreino` → `PassoTreino`. Catálogo → plano → prescrição, copiar semana, envio em massa e desfazer
lote passam a funcionar sem mudança.

```csharp
public class EstruturaTreino
{
    // ... campos atuais
    /// <summary>Ciclismo: treino no rolo/indoor. Nulo = não informado (rua).</summary>
    public bool? Indoor { get; set; }
}

public class PassoTreino
{
    // ... campos atuais
    /// <summary>Ciclismo: faixa de cadência em rpm, além do alvo principal (ex.: Z4 @ 85–95 rpm).</summary>
    public int? CadenciaMin { get; set; }
    public int? CadenciaMax { get; set; }
}
```

- **Alvo `Potencia`**: `Min`/`Max` em **% do FTP** (inteiros, 30–200). Faixa obrigatória ou valor único (`Min == Max`).
- **Cadência como campo próprio**, não como alvo: no ciclismo é comum prescrever potência **e** cadência no mesmo
  passo, e `AlvoPasso` é um só. `TipoAlvo.Cadencia` continua reservado e não aparece no editor.
- **Prescrição por potência ou por zona de FC** (confirmado em 22/12/2026): cada passo de bike escolhe a base.
  - Por potência: alvo `Zona` = **zona de potência** (Coggan Z1–Z7, exibe "Z4 · 228–263 W"; sem FTP, "Z4 · 91–105%
    FTP") ou alvo `Potencia` (% do FTP).
  - Por FC: alvo novo `TipoAlvo.ZonaFc` = **zona de FC** (Z1–Z5, exibe só bpm: "Z2 · 114–137 bpm"), para quem não tem
    potenciômetro; ou `Fc` em bpm.
  - `ZoneResolver.Resolver(..., modalidade, BaseZona.Potencia | Fc | Completa)` monta o texto de cada caso.
- **Alvos permitidos no ciclismo** (`ModalidadeInfo.AlvosPermitidos`): Zona de potência, Potência (%FTP), Zona de FC,
  FC, RPE, Livre. **Pace não se aplica** (validador recusa).
- **Tipos de passo:** os mesmos; só o rótulo muda por modalidade (`TipoPasso.Corrida` aparece como **"Pedal"** no
  ciclismo, igual ao "Circuito" do Fortalecimento em `PassoForm.Tipo(modalidade, t)`). `Exercicio` some do editor de bike.
- **`EstruturaValidator`**: zona `Z1…Z7` (ou faixa crescente) quando a modalidade é Ciclismo, `Z1…Z5` nas demais;
  potência 30–200% e min ≤ max; cadência 30–150 rpm e min ≤ max; pace proibido. Treinos antigos não são afetados.
- Mesma regra de zona no **plano rápido** (`PlansService`, regex `^Z[1-5]...` hoje fixa): extrair um
  `EstruturaValidator.ZonaValida(valor, modalidade)` e usar nos dois lugares.

### 3.1 Zonas (Coggan) e FTP

`DefinicaoZona` ganha `PotenciaPctMin`/`PotenciaPctMax` (% do FTP; nulo = aberto) e `ModeloZonas.PadraoCiclismo()`:

| Zona | Nome | % FTP | % FC de limiar |
|---|---|---|---|
| Z1 | Recuperação ativa | < 56 | < 69 |
| Z2 | Endurance | 56–75 | 69–83 |
| Z3 | Tempo | 76–90 | 84–94 |
| Z4 | Limiar | 91–105 | 95–105 |
| Z5 | VO2máx | 106–120 | > 105 |
| Z6 | Capacidade anaeróbica | 121–150 | — |
| Z7 | Neuromuscular | > 150 | — |

- `ZoneResolver`: com `FtpWatts`, calcula a faixa em W; `ZonaResolvida` ganha `PotenciaMinW`/`PotenciaMaxW`; o texto
  vira `Z4 · 228–263 W · 158–174 bpm`. `SemReferencias` passa a considerar potência.
- **Modelo efetivo por modalidade:** hoje `ModeloDoTreinadorAsync` devolve um único modelo (de corrida, em
  `CoachProfile.ModeloZonasPadrao`). Na C1, ciclismo usa a sobrescrita do atleta (`AthleteZones.Zonas` da linha de
  ciclismo) ou `PadraoCiclismo()`, **ignorando o modelo do treinador**. Centralizar num
  `ZoneResolver.ModeloEfetivo(zonas, modeloTreinador, modalidade)` e trocar as chamadas em
  `WorkoutStructureViewService`, `PrescriptionService` e `WorkoutEstimator`. Modelo de ciclismo do treinador fica para a C2.
- **Tela de zonas** (`Pages/Zones`): abas por modalidade quando houver mais de uma com zonas (Fortalecimento não tem).
  Ciclismo pede FTP (W), FC de limiar/máx/repouso da bike e método de FC. Ajuda de cálculo: "teste de 20 min: média ×
  0,95". `AthleteZonesService.SalvarAsync` já recebe `modalidade` e valida `IModalidades`; validar FTP 50–600 W.

### 3.2 Unidades

Tudo pelo `UnitFormatter`: `FormatarPotencia(w)` ("235 W"), `FormatarFaixaPotenciaPct(min, max)` ("88–94% FTP"),
`FormatarCadencia(min, max)` ("85–95 rpm"), `FormatarElevacao(m, unidade)` / `TryParseElevacao` (m ou ft). Velocidade
já existe (`FormatarVelocidade`, km/h ou mph). Banco sempre métrico (W, rpm, m, s/km).

### 3.3 Estimativa

`WorkoutEstimator` com `modalidade == Ciclismo`:
- Passo por **tempo** soma duração e **não** estima distância (velocidade de bike depende de terreno, vento e rolo).
- Passo por **distância** soma a distância e estima o tempo por uma velocidade de referência por zona/tipo de passo
  (ex.: Z1 22 km/h, Z2 27, Z3 30, Z4+ 33; constantes num só lugar).
- Distância estimada só aparece se **todos** os passos forem por distância. O que alimenta a carga é a duração.

## 4. Telas

Seguir `DESIGN.md` ("A Planilha de Pista") e os tokens `--cn-*`.

| Tela | Mudança |
|---|---|
| Criar/editar treino (catálogo, prescrição, treino próprio, item de plano) | Grupo "Ciclismo" no seletor de tipo; ao trocar para ciclismo, a ação htmx `modalidade` re-renderiza o editor. Alvo com Potência (%FTP) e sem Pace; campo de cadência opcional no passo; interruptor **Indoor/rolo** no treino. |
| Passos iniciais (`TreinoForm.PassosIniciais`) | Ciclismo: Aquecimento 15 min Z1–Z2 + Pedal livre + Desaquecimento 10 min Z1. |
| Plano rápido | Zona `Z1…Z7`; um passo `Corrida` ("Pedal") com duração/zona. |
| Hoje / Calendário / detalhe (`WorkoutStructureView`) | Faixa de potência em W e %FTP, cadência, etiqueta "Indoor". Aviso quando o atleta não tem FTP ("cadastre o FTP para ver os watts"), como já existe para zonas sem referência. |
| Registrar execução (`Pages/Feedback/Workout`) | Distância opcional, tempo, **velocidade média** no lugar do pace (`FormatarRitmo`), FC, potência média, potência normalizada, cadência média, ganho de elevação, RPE, sensação, dor, fotos. |
| Detalhe/avaliação do treinador (`Pages/Feedback/Detail`) | Mesmas métricas; IF/TSS na C2. |
| Tela de carga (`Pages/Load`) | Ciclismo em horas por semana (planejado × realizado); km só informativo. |
| Hoje: resumo da semana | Uma linha por modalidade: "Corrida 32/40 km · Ciclismo 3:10/4:00". |

## 5. Execução

- `WorkoutExecution` como está: distância, duração e `PaceMedioSegKm` (s/km) continuam gravados; a tela de ciclismo
  mostra velocidade. Sem migration.
- `MetricasModalidade[Ciclismo]` acrescenta `potenciaNormalizada` (W, 0–2500) e `elevacaoGanhoM` (m, 0–10000). A tela
  converte elevação para ft quando a unidade é milha (pelo `UnitFormatter`) e grava em metros.
- sRPE continua `RPE × minutos` e entra na carga semanal total, como as outras modalidades.

## 6. Carga e alertas

- Introduzir `ModalidadeInfo.Volume(m)` → `Distancia` (Corrida, e Natação no futuro), `Tempo` (Ciclismo), `Nenhum`
  (Fortalecimento, que mantém o comportamento atual: só sessões, tempo e sRPE).
- `LoadCalculator`: além de `VolumePlanejadoM`/`VolumeRealM`, devolver `DuracaoPlanejadaSeg`/`DuracaoRealSeg` por
  modalidade; volume em metros só para modalidades `Distancia`.
- `LoadAlertRules`: alerta de aumento de volume passa a comparar **tempo** para modalidades `Tempo` ("Volume de
  ciclismo da semana está 22% acima..."). Mesmos parâmetros (`PercentualAumento`, `SemanasBase`, `MinimoSemanasComDados`).
- `ResumoSemanaRegras`: distância só de modalidades `Distancia`, agrupada por modalidade; tempo para `Tempo`.
- Alerta de dor e sequência: sem mudança.

## 7. Vínculo, permissões e treinador

- Perfil e solicitação de treinador já aceitam `Modalidades[]` validadas por `IModalidades`: com a flag ligada o
  treinador marca "Ciclismo".
- Prescrição fora do vínculo: mantém o **aviso** que já existe (não bloqueia).
- Autorização: nada muda. `WorkoutOperations`, `CanViewWorkoutSummaryAsync`/`DetailsAsync`, 404 sem permissão e treino
  próprio (`CoachId == AthleteId`) valem igual. Zonas de ciclismo: mesma regra de edição das de corrida (atleta e
  treinador com vínculo ativo).
- Objetivos/provas: `ModalidadeProva.Ciclismo` já existe; conferir se o formulário filtra pelas habilitadas.
- `DevSeeder`: vínculo `treinador@teste.local` ↔ `atleta@teste.local` com `[Corrida, Ciclismo]` e zonas de ciclismo do
  atleta (FTP 250 W, FC de limiar 165). Flag ligada em `appsettings.Development.json` e nos testes, desligada em produção
  até a C1 terminar.

## 8. Fora do escopo (por enquanto)

- Brick e planos multiesporte consolidados (Fase 10).
- Watts absolutos no alvo, W/kg (exige peso do atleta), curva de potência.
- Carga por TSS (CTL/ATL/TSB, PMC); a carga do app continua sRPE.
- Exportar treino para rolo/relógio (`.zwo` para Zwift, `.fit` de treino). Bom candidato para depois: a estrutura em
  %FTP mapeia direto para `.zwo`.
- Importação do Strava (`docs/PLANO-INTEGRACAO-STRAVA.md`): quando entrar, mapear `Ride`, `GravelRide`,
  `MountainBikeRide` → Ciclismo e `VirtualRide` → Ciclismo com `Indoor`; métricas `average_watts`,
  `weighted_average_watts`, `average_cadence`, `total_elevation_gain`.

## 9. Fases e entregas

Cada fase entra em produção sozinha; a flag fica desligada em produção até a C1 terminar.

**C1: prescrever, ver, registrar e contar carga (sem migration)**

1. `Domain`: tipos novos em `TipoTreino` + `TiposTreino` (`PorModalidade`, `ModalidadeDe`, `Rotulo`, `Cor`);
   `ModalidadeInfo.Volume`; `EstruturaTreino.Indoor`; `PassoTreino.CadenciaMin/Max`; `DefinicaoZona.PotenciaPct*` e
   `ModeloZonas.PadraoCiclismo()`.
2. `UnitFormatter`: potência, %FTP, cadência, elevação. Testes unitários.
3. `ZoneResolver`: faixa de potência e modelo efetivo por modalidade. Testes unitários.
4. `EstruturaValidator` (zona por modalidade, potência, cadência, sem pace) + plano rápido + `PassoFormMapper` +
   `WorkoutEstimator`. Testes unitários.
5. Editor (`_EditorPassos`, `EditorPassosView`, `TreinoForm`, `PassoForm`): alvo Potência, cadência, Indoor, rótulo
   "Pedal", passos iniciais; catálogo, prescrição, treino próprio e plano.
6. Visualização (`WorkoutStructureView`/`Renderer`) em Hoje, Calendário e detalhe.
7. Zonas: abas por modalidade, FTP, validação.
8. Execução: métricas novas, velocidade no lugar do pace, elevação em m/ft.
9. Carga: volume por tempo no `LoadCalculator`, `LoadAlertRules`, tela de carga e `ResumoSemanaRegras`.
10. `DevSeeder`, `DESIGN.md` (cores e ícone), docs: `PLANO.md` Fase 8, `PRODUCT.md`, READMEs de Catalog, Prescription,
    Zones, Feedback, Load e Calendar.
11. Versão MINOR no fim (funcionalidade nova).

**C2: refinamentos (migration `Zones_ModeloCiclismo`)**: modelo de zonas de ciclismo do treinador (coluna jsonb nova
em `CoachProfile`, já que `ModeloZonasPadrao` é de corrida); IF e TSS exibidos no registro quando há potência
normalizada e FTP; filtro de modalidade na busca de treinador, se ainda não existir.

**C3: integrações**: exportar `.zwo`/`.fit`; mapeamento de ciclismo na importação do Strava.

## 10. Testes

- **Unitários:** `TiposTreino.EhValido`/`ModalidadeDe` dos tipos novos; `ZoneResolver` com FTP (zonas abertas Z1 e
  Z7, sem FTP, FC sem Z6/Z7); validador (Z6 válido só no ciclismo, Z6 inválido na corrida, potência fora da faixa,
  cadência min > max, pace recusado no ciclismo); mapper form ⇄ domínio (%FTP, rpm, Indoor); estimador (tempo sem
  distância, distância com velocidade de referência); `LoadCalculator`/`LoadAlertRules` com volume em tempo;
  `ResumoSemanaRegras` sem somar km de bike e corrida; formatação de potência e elevação em m/ft.
- **Integração** (`[Collection(AppCollection.Name)]`, dados únicos com `TestData.Email()`): criar modelo de ciclismo,
  prescrever, copiar semana e aplicar plano; registrar execução com métricas; salvar zonas de ciclismo sem afetar as de
  corrida; treino próprio de ciclismo do atleta; jsonb ida e volta com e sem `Indoor`/cadência (treinos antigos abrem).
- **Acesso indevido** (obrigatório, modelo `CoachingAccessTests.cs`): treinador sem vínculo → 404 no treino de
  ciclismo, nas zonas de ciclismo do atleta e nos handlers htmx do editor; outro treinador vê só resumo.
- **Flag desligada:** com `Habilitadas = ["Corrida"]`, criar treino de ciclismo ou salvar zonas de ciclismo falha.
- **E2E** (opcional, `CN_E2E=1`): treinador prescreve 3 × 10 min Sweet Spot no rolo → atleta vê os watts no Hoje →
  registra com potência.

## 11. Decisões em aberto

1. Lista final de tipos e cores (seção 2.1): validar com o treinador.
2. Velocidades de referência da estimativa por zona (seção 3.3).
3. Prova de ciclismo entra como `ProvaCiclismo` ou vale unificar "Prova" entre modalidades quando a natação chegar
   (exigiria escolher a modalidade explicitamente no formulário, em vez de derivar do tipo)?
4. A C2 (modelo de zonas do treinador) é necessária para o primeiro uso real, ou o padrão Coggan basta?
