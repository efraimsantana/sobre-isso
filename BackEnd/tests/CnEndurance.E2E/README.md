# Testes E2E (Playwright)

Fluxo do MVP num navegador real, em viewport de celular (Pixel 7): convite do treinador → atleta se cadastra pelo
link, confirma o e-mail e solicita → treinador aceita → define as zonas, cria treino por zona no catálogo e envia →
atleta vê em `/hoje` com o pace convertido → registra o treino com foto → treinador avalia.

Os testes ficam **pulados** no `dotnet test` padrão (atributo `[E2EFact]`): só rodam com `CN_E2E=1`.

## Como rodar

Precisa do Docker (Postgres e MinIO via Testcontainers, como a integração) e de um Chromium para o Playwright.

```bash
dotnet build BackEnd/tests/CnEndurance.E2E
# uma vez: baixa o Chromium da versão do pacote (Microsoft.Playwright 1.63.0)
pwsh BackEnd/tests/CnEndurance.E2E/bin/Debug/net10.0/playwright.ps1 install chromium

CN_E2E=1 dotnet test BackEnd/tests/CnEndurance.E2E          # bash
$env:CN_E2E=1; dotnet test BackEnd/tests/CnEndurance.E2E    # PowerShell
```

- Sem o Chromium do Playwright, o teste tenta o Edge e depois o Chrome instalados (`CN_E2E_CHANNEL=msedge|chrome` força um).
- `CN_E2E_HEADED=1` abre o navegador visível.
- `CN_E2E_BROWSER=webkit` roda no **WebKit**, o motor do Safari (uma vez: `playwright.ps1 install webkit`). Todo
  celular vira "iPhone 13" e as capturas vão para `capturas/webkit/`. Aproxima o Safari, mas **não é o Safari do iOS**
  (sem PWA instalado, Web Push, área segura nem os limites do iOS): aparelho real continua necessário.
  - Sem CDP no WebKit: o gesto de puxar para atualizar usa eventos de toque disparados por JS.
  - A rede desligada do Playwright no WebKit barra o pedido antes do service worker (até asset em cache falha), então as
    cópias do cache offline só são conferidas no Chromium; no WebKit o teste confere a faixa e a volta da conexão.
  - Na captura de página inteira do WebKit, a navegação inferior (fixa) aparece no meio da imagem: artefato da captura.
- Capturas de tela ficam em `BackEnd/tests/CnEndurance.E2E/bin/Debug/net10.0/capturas/`.

A app roda no Kestrel numa porta livre (`WebApplicationFactory.UseKestrel(0)`), ambiente `Testing`, com rate
limiting e lembrete diário desligados e e-mails capturados em memória (`FakeEmailSender`). Não usa o banco de dev.
