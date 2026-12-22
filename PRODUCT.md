# Product

<!-- impeccable:product-schema 1 -->

## Platform

web

PWA instalável (Android e iOS) sem passar pelas lojas; uso principal no celular, treinador também no desktop.

## Users

- **Primário: a assessoria CN e seus alunos.** O produto nasce para uma assessoria específica; abrir para outros treinadores é secundário (o cadastro de treinador já é livre, mas não é o foco).
- **Treinador:** prescreve treinos para vários atletas (individualmente, em lote ou por grupo), monta planos de semanas, acompanha execução, carga e alertas de dor; avalia e comenta cada treino. Trabalha no celular e no desktop (calendário com arrastar-e-soltar).
- **Atleta:** abre o app no celular para ver o treino do dia já convertido para o seu pace/FC, executa e registra (status, distância, tempo, RPE, sensação, dor, comentário, até 5 fotos). Não cria treinos próprios. Pode ter mais de um treinador (ex.: corrida + fortalecimento).
- Um mesmo usuário pode ter os dois papéis e alterna entre "Modo Atleta" e "Modo Treinador".

## Product Purpose

Plataforma de prescrição de treinos de endurance: do plano do treinador à execução registrada pelo atleta e de volta à avaliação. O MVP entrega **corrida**; **ciclismo** (prescrição por potência ou zona de FC, zonas por FTP, carga em horas) já está pronto atrás da flag `Modalidades:Habilitadas`; natação e triathlon vêm depois sobre o mesmo modelo multiesporte. Sucesso: o treinador para de mandar treino por mensagem/planilha e passa a prescrever, acompanhar e avaliar tudo num lugar; o atleta sabe exatamente o que fazer hoje, no seu ritmo.

## Positioning

Substitui três coisas: **planilha + WhatsApp** (treino solto em mensagem/PDF, feedback perdido no chat), **TrainingPeaks e similares** (caros, em inglês, centrados no relógio) e **apps brasileiros de assessoria**. O que o diferencia:

- Treino prescrito **por zona** e resolvido na exibição para o pace/FC atual de cada atleta ("Z4 · 4:35–4:50/km · 162–171 bpm"); atualizou o limiar, todos os treinos futuros acompanham.
- Prescrição em lote (vários atletas/grupos) com cópia por atleta que pode ser customizada sem tocar no modelo.
- Circuito fechado treino → execução com fotos e sensação → avaliação do treinador, com alertas de carga e dor.
- Português do Brasil, km ou milhas por usuário, instalável sem loja, feito para a rotina de uma assessoria.

## Operating Context

- Atleta: celular, muitas vezes na rua ou com sinal fraco (cache offline de "Hoje" e "Calendário"); fotos tiradas na hora do treino.
- Treinador: celular entre um atendimento e outro; desktop para montar planos e mexer no calendário.
- Convite por link/QR compartilhado em WhatsApp, Instagram ou impresso.
- Notificações por Web Push (no iOS só com o app instalado, iOS ≥ 16.4) e e-mail de fallback.

## Capabilities and Constraints

- Stack existente: .NET 10, Razor Pages + htmx, Bootstrap 5 customizado por variáveis CSS, FullCalendar, Bootstrap Icons, PostgreSQL, MinIO (S3), Docker. Sem pipeline Node.
- Terminologia do domínio: catálogo (modelos de treino), prescrever/enviar, plano de N semanas, copiar semana, grupos, zonas Z1–Z5, limiar, RPE, sRPE, carga e volume semanais, provas/objetivos, vínculo atleta ↔ treinador, convite.
- Tipos de treino de corrida: Regenerativo, Rodagem, Longão, Tempo Run, Intervalado, Fartlek, Subida, Prova, Fortalecimento, Descanso.
- Tipos de treino de fortalecimento (modalidade própria, ligada por `Modalidades:Habilitadas`): Força, Hipertrofia, Resistência muscular, Potência, Core, Mobilidade, Funcional / Circuito, Prevenção. Cada exercício tem séries, repetições ou tempo, carga em kg (ou % RM, RPE, RIR, peso corporal) e descanso; circuitos em voltas.
- Status de treino: Planejado, Concluído, Parcial, Não realizado.
- Regras: só treinador prescreve; detalhes do treino visíveis só para o atleta e o treinador que prescreveu; fotos sempre privadas (URL pré-assinada); encerrar vínculo tira todo o acesso do treinador.
- Alertas de carga são apoio à decisão, **não diagnóstico**.
- Ícones de uma modalidade (natação, ciclismo) aparecem como funcionalidade só quando ela estiver habilitada; antes disso, só no logo completo.
- Fora do MVP (não prometer): Strava, exportação para relógio, monetização, natação, triathlon; ciclismo só depois de ligado em produção.

## Brand Commitments

- Nome: **CN Endurance** na interface; "CN ENDURANCE" em itálico em logotipo e títulos de impacto.
- Logo e ícones em `design/brand/` (derivados de `design/logo1.jpg`, monograma "CN" inclinado com traços de velocidade). `design/logo.jpg` ("CANAR ENDURANCE") não é usado. Ainda não há logo vetorial.
- Cores da marca: laranja `#FD5602` e preto `#0A0A0A`; tema escuro é o padrão. Detalhes visuais em PLANO.md §11.
- Tom de voz: português do Brasil, direto, próximo e motivador sem exagero. Ex.: "Treino de hoje: 8 km leves. Bora?", "Treino registrado! Seu treinador vai ver em breve."
- Slogan provisório: "Seu treino, do plano à linha de chegada."

## Evidence on Hand

Nenhuma ainda: sem usuários ativos, depoimentos, números, fotos de treinos ou da equipe. **Não fabricar** depoimentos, métricas, contagem de atletas, prêmios ou parcerias. Únicos assets reais: logo e ícones em `design/brand/`.

## Product Principles

1. **O treino do dia vem primeiro.** O atleta abre o app e sabe o que fazer, no seu ritmo, em segundos.
2. **O treinador prescreve uma vez e alcança muitos**, sem perder a individualidade de cada atleta.
3. **Fechar o circuito.** Todo treino prescrito volta como execução registrada e avaliação; nada se perde em chat.
4. **Privacidade por padrão.** Dados de saúde e fotos só para quem precisa ver; o atleta é dono do histórico.
5. **Funcionar na rua.** Celular, sinal fraco, uma mão, pouco tempo.

## Accessibility & Inclusion

- Meta: WCAG 2.1 AA. Texto sobre o laranja é preto (branco não passa); zonas sempre com rótulo "Z1…Z5" e status sempre com ícone + cor, nunca só cor. Alvos de toque com no mínimo 44 px.
- Pendente: auditoria de acessibilidade e testes em aparelhos reais (Android Chrome, iPhone Safari).
