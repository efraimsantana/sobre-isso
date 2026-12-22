# Features/Zones

Zonas do atleta (`AthleteZones`, uma linha por atleta e modalidade) e modelo de zonas padrão do treinador
(`CoachProfile.ModeloZonasPadrao`). A conversão "Z4" → pace/potência/FC acontece **na exibição** com o
`Domain/Zones/ZoneResolver` (§4.7 b) — nada é recalculado nos treinos ao mudar as zonas.

## Serviço

`IAthleteZonesService` (scoped):

| Método | Uso |
|---|---|
| `ObterAsync(athleteId)` / `ObterVariosAsync(ids)` | Referências atuais (sem checar permissão — autorize antes) |
| `SalvarAsync(athleteId, editorId, ZonasInput)` | Atleta ou treinador **ativo** (§5). Grava `AtualizadoPorId`/`AtualizadoEm`. `Permitido=false` → 404 |
| `ModeloDoTreinadorAsync(coachId)` / `ModelosDosTreinadoresAsync(ids)` | Modelo padrão do treinador (null = `ModeloZonas.Padrao()`) |
| `SalvarModeloAsync(coachId, modelo?)` | null restaura o padrão |
| `ModeloParaAtletaAsync(athleteId)` | Modelo usado em "Minhas zonas": o do treinador se houver exatamente 1 ativo; senão o padrão |

Prioridade do modelo (ZoneResolver): sobrescrita do atleta (`AthleteZones.Zonas`) → modelo do treinador que
prescreveu → padrão. `ZonasValidator` valida referências e modelos (puro, com testes).

## Ciclismo

- Linha própria em `AthleteZones` (`Modalidade.Ciclismo`): FTP (50–600 W), FC de limiar/máx/repouso **da bike** e método
  de FC. Salvar uma modalidade nunca mexe na outra. Pace é recusado no ciclismo e FTP é recusado na corrida.
- 7 zonas Coggan por % do FTP (`ModeloZonas.PadraoCiclismo()`) ou a sobrescrita do atleta. O modelo do treinador
  (`/zonas/modelo`) é só de corrida e é ignorado aqui (`ZoneResolver.ModeloEfetivo`).
- Abas (`ZonasModalidade`, partial `_AbasModalidade`): modalidades habilitadas que têm zonas (Corrida, Ciclismo), só
  quando há mais de uma. URL `?modalidade=ciclismo`; modalidade desconhecida, sem zonas ou desligada → 404.
- Cor do chip: `ZonasModalidade.Css(zona)`. O sistema visual tem cores de Z1 a Z5; Z6 e Z7 usam a da Z5.

## Páginas

| Rota | Quem | |
|---|---|---|
| `/zonas` | atleta | Tabela calculada + editar limiar/FC/método e limites personalizados |
| `/atletas/{athleteId}/zonas` | treinador com vínculo ativo (senão 404) | Mesma tela, com o modelo do treinador |
| `/zonas/modelo` | treinador | Modelo de zonas padrão |

Partials: `_TabelaZonas` (`TabelaZonasView.Montar(...)`), `_ZonasForm`, `_ModeloZonasCampos`.

**Integração:** a ficha do atleta (Coaching) e o perfil (Account) devem linkar para estas rotas.
