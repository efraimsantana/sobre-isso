# Changelog

Versões do CN Endurance seguem [SemVer](https://semver.org/lang/pt-BR/) (`MAJOR.MINOR.PATCH`). Enquanto o produto
estiver em `0.x`, **MINOR** marca um conjunto de funcionalidades novas e **PATCH**, correções.

## Como lançar uma versão

1. Atualize `<Version>` em `BackEnd/src/CnEndurance.Web/CnEndurance.Web.csproj` (fonte única; o app exibe o valor
   no rodapé do perfil e na tela de login via `Infrastructure/AppVersion`).
2. Registre as mudanças abaixo, numa seção nova `## [x.y.z] - AAAA-MM-DD`.
3. Commit (`chore: versão x.y.z`) e tag: `git tag vx.y.z && git push origin vx.y.z` — o CI publica também a imagem
   `ghcr.io/<owner>/cnendurance-web:x.y.z`.

## [Não lançado]

## [0.10.2] - 2026-12-22

- Corrigido o erro "HTTP ERROR 400" ao salvar as zonas (corrida e ciclismo), tanto pelo atleta quanto pelo treinador.

## [0.10.1] - 2026-12-22

- Cadastro de treino mais enxuto: primeiro você escolhe a modalidade (Corrida, Força, Ciclismo) e depois o tipo, em botões com a cor do calendário, só com os tipos daquela modalidade.
- Descanso agora existe em todas as modalidades e fica registrado na modalidade escolhida.
- O catálogo ganhou filtro por modalidade.

## [0.10.0] - 2026-12-22

- Treinos de ciclismo: o treinador prescreve Recuperação, Endurance, Longo, Tempo, Sweet Spot, Limiar, VO2máx, Sprint e Prova, com marcação de treino no rolo (indoor). Liberado quando a modalidade for ligada.
- Cada passo de bike pode ser prescrito por potência (zona de potência Z1–Z7 ou % do FTP) ou por zona de FC, com cadência opcional; o atleta vê os watts calculados pelo FTP dele.
- Zonas de ciclismo: aba própria com FTP, FC da bike e tabela de 7 zonas, separada das zonas de corrida.
- Registro de pedal com velocidade média, potência média e normalizada, cadência e ganho de elevação (m ou ft).
- Carga e alerta de volume do ciclismo em horas; o resumo da semana mostra cada modalidade separada ("Corrida 32/40 km · Ciclismo 3:10/4:00").

## [0.9.3] - 2026-12-21

- Página inicial mais limpa: a logo aparece sozinha, sem a faixa laranja ao lado, no mesmo tamanho da tela de login.

## [0.9.2] - 2026-12-21

- Tela de login mais limpa: saiu o título "Entrar" abaixo da logo, que repetia o texto do botão.

## [0.9.1] - 2026-12-21

- Os limites personalizados das zonas (pace e FC) ficaram fáceis de preencher no celular: cada zona mostra suas faixas "de – até" em linhas, com campos do tamanho certo.

## [0.9.0] - 2026-12-20

- Ao enviar um comentário, adicionar um atleta ao grupo, incluir um treino no plano ou remarcar um treino no calendário, o item novo acende por um instante para você ver onde ele foi parar.
- "Editar grupo", "Treino prescrito", "Ver números" e outros blocos que abrem e fecham agora deslizam em vez de pular.
- A troca entre telas ficou mais suave, com as barras de cima e de baixo paradas no lugar.
- Com "reduzir movimento" ligado no celular, nada disso anima.
- Sem internet, uma faixa no topo avisa "Você está offline — mostrando dados salvos."; quando a conexão volta, ela some e aparece "Conexão de volta.".
- O Calendário aberto sem internet mostra os treinos que você já tinha visto, não só a página vazia.
- No app instalado, puxar a tela Hoje ou o Calendário para baixo, no topo, atualiza os dados.

## [0.8.0] - 2026-12-20

- Tela Hoje do atleta mostra o resumo da semana numa barra simples: treinos feitos de quantos planejados e quilômetros feitos do total (ex.: "3 de 5 treinos · 24/40 km").
- Dia sem treino mostra o próximo treino e atalhos para o calendário e para adicionar um treino, em vez de só uma frase.
- Sem prova cadastrada, a tela Hoje convida a cadastrar uma para acompanhar a contagem regressiva.
- Tela Hoje mais limpa: o laranja fica só no botão "Registrar treino"; "Adicionar treino" virou um botão discreto com "+".
- Nova página inicial: mostra, com telas reais do app, o treino por zona já no seu pace e o caminho treino → registro → avaliação.
- Botão "Instalar" na página inicial: no Android abre a instalação do navegador; no iPhone mostra o passo a passo do Safari.
- Segurando o ícone do app instalado aparecem os atalhos "Hoje" e "Registrar".
- A instalação no Android mostra capturas de tela do app.

## [0.7.0] - 2026-12-20

- Ao tocar em salvar, enviar ou registrar, o botão mostra que está carregando e fica travado até a resposta: sem envio duplo com internet ruim.
- Confirmações curtas (ex.: "Treino registrado! Seu treinador vai ver em breve.") aparecem num aviso no pé da tela, que some sozinho.
- Sem conexão ou com erro numa ação, aparece o aviso "Sem conexão. Tente de novo." em vez de nada acontecer.
- Envio de fotos do treino e remarcação no calendário mostram que estão em andamento.
- Conteúdo atualizado na tela entra com uma transição curta (desligada para quem reduz animações no aparelho).

## [0.6.1] - 2026-12-18

- Hoje, calendário e treinos: depois das 21h o app não mostra mais os treinos de amanhã como se fossem de hoje.
- Datas e horários de convites, envios, aprovações e zonas seguem o horário de Brasília.

## [0.6.0] - 2026-12-17

- Treinos de fortalecimento/musculação (modalidade Fortalecimento, ligada por `Modalidades:Habilitadas`): tipos Força,
  Hipertrofia, Resistência muscular, Potência, Core, Mobilidade, Funcional / Circuito e Prevenção.
- Exercícios com séries, repetições ou tempo, carga em kg (ou % RM, RPE, RIR, peso corporal), descanso, cadência e
  "cada lado"; circuitos em voltas; duração estimada pelas séries e descansos.
- Registro de treino de força sem distância nem pace; entra na carga semanal (sRPE), fora do volume em km.
- Aviso ao prescrever uma modalidade que não está no vínculo com o atleta.

## [0.5.11] - 2026-12-17

- Hoje: status do treino em etiqueta; nos próximos treinos, data e dia da semana abaixo do título e sem o nome do treinador.

## [0.5.10] - 2026-12-17

- Calendário em lista: status do treino em etiqueta com texto (antes só o ícone) e sem o nome do treinador.
- Destaque nos cabeçalhos de dia da lista do calendário.
- Desfazer o registro de execução do treino.
- Pace e tempo digitáveis no teclado numérico do celular.
- Fontes de títulos e números sem itálico.
- Distância em km com duas casas quando a dezena de metros importa.

## [0.5.0] - 2026-12-16

- Acesso a "Meu progresso" pelo perfil do atleta.
- Acesso aos alertas de carga e dor pelo perfil do treinador e pelos atalhos de "Meus atletas" (antes só aparecia
  na tela Hoje quando havia alerta aberto).

## [0.3.1] - 2026-12-16

- Acesso aos planos de treino pelos atalhos de "Meus atletas" e pelo perfil do treinador.

## [0.3.0] - 2026-12-16

- Início do controle de versão: versão exibida no app (perfil e login).
