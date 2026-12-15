<#
.SYNOPSIS
    Sobe o CN Endurance localmente e expõe para teste na internet via Tailscale Funnel.

.DESCRIPTION
    1. Sobe postgres, minio e mailpit (docker compose) e aplica as migrations.
    2. Inicia a aplicação (perfil "http", porta 5000) em segundo plano, com log em logs/.
    3. Publica com Tailscale Funnel (URL pública https://<maquina>.<tailnet>.ts.net, acessível de qualquer rede):
         /                -> app (http://127.0.0.1:5000)
         /workout-photos  -> MinIO (só URLs pré-assinadas das fotos; o bucket é privado)
    4. Publica o Mailpit (e-mails de confirmação) só dentro da tailnet, em https://<maquina>.<tailnet>.ts.net:8443.

    Segurança: o caminho /workout-photos expõe a API S3 do MinIO. Por isso, se o MinIO ainda usa a senha
    padrão (minioadmin), o script gera uma senha forte, grava no .env, recria o container do MinIO e grava
    as mesmas credenciais nos user-secrets da aplicação. Use -SemFotos para não expor o MinIO.

    Requisitos: Docker Desktop, .NET SDK 10, dotnet-ef, Tailscale logado com Funnel habilitado na tailnet.

.EXAMPLE
    .\scripts\expor-tailscale.ps1              # sobe tudo e mostra a URL pública
    .\scripts\expor-tailscale.ps1 -Reiniciar   # reinicia a app (ex.: depois de atualizar o código)
    .\scripts\expor-tailscale.ps1 -Status      # mostra o que está publicado
    .\scripts\expor-tailscale.ps1 -Parar       # tira do ar (Funnel + app); containers continuam
#>
[CmdletBinding()]
param(
    [int]$Porta = 5000,
    [switch]$Reiniciar,
    [switch]$Parar,
    [switch]$Status,
    [switch]$SemFotos,
    [switch]$SemMailpit
)

$ErrorActionPreference = 'Stop'
$Raiz      = Split-Path -Parent $PSScriptRoot
$Projeto   = Join-Path $Raiz 'BackEnd/src/CnEndurance.Web'
$EnvFile   = Join-Path $Raiz '.env'
$LogDir    = Join-Path $Raiz 'logs'
$PidFile   = Join-Path $LogDir 'app-tailscale.pid'
$LogFile   = Join-Path $LogDir 'app-tailscale.log'
$ErrFile   = Join-Path $LogDir 'app-tailscale.err.log'
$PortaMinio   = 9000
$PortaMailpit = 8025

function Write-Passo($msg) { Write-Host "==> $msg" -ForegroundColor Cyan }
function Write-Ok($msg)    { Write-Host "    $msg" -ForegroundColor Green }
function Write-Aviso($msg) { Write-Host "    $msg" -ForegroundColor Yellow }

function Assert-Comando($nome, $dica) {
    if (-not (Get-Command $nome -ErrorAction SilentlyContinue)) { throw "'$nome' não encontrado. $dica" }
}

function Get-TailscaleHost {
    $st = tailscale status --json | ConvertFrom-Json
    if ($st.BackendState -ne 'Running') { throw "Tailscale não está conectado (estado: $($st.BackendState)). Rode 'tailscale up'." }
    return $st.Self.DNSName.TrimEnd('.')
}

function Get-EnvValue($chave, $padrao) {
    if (Test-Path $EnvFile) {
        $linha = Get-Content $EnvFile | Where-Object { $_ -match "^\s*$chave\s*=" } | Select-Object -Last 1
        if ($linha) { return ($linha -split '=', 2)[1].Trim() }
    }
    return $padrao
}

function Set-EnvValue($chave, $valor) {
    $linhas = if (Test-Path $EnvFile) { @(Get-Content $EnvFile) } else { @() }
    $achou = $false
    $linhas = $linhas | ForEach-Object { if ($_ -match "^\s*$chave\s*=") { $achou = $true; "$chave=$valor" } else { $_ } }
    if (-not $achou) { $linhas += "$chave=$valor" }
    Set-Content -Path $EnvFile -Value $linhas -Encoding utf8
}

function Test-Health {
    try { (Invoke-WebRequest "http://127.0.0.1:$Porta/health" -UseBasicParsing -TimeoutSec 3).StatusCode -eq 200 } catch { $false }
}

function Get-AppPid {
    $conn = Get-NetTCPConnection -LocalPort $Porta -State Listen -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($conn) { return $conn.OwningProcess }
    return $null
}

function Stop-App {
    $ids = @()
    if (Test-Path $PidFile) { $ids += [int](Get-Content $PidFile) }
    $p = Get-AppPid; if ($p) { $ids += $p }
    # o "dotnet run" deixa o CnEndurance.Web.exe como filho; derruba os dois
    $ids += Get-CimInstance Win32_Process -Filter "Name='CnEndurance.Web.exe'" |
        Where-Object { $_.ExecutablePath -and $_.ExecutablePath.StartsWith($Raiz, [StringComparison]::OrdinalIgnoreCase) } |
        ForEach-Object ProcessId
    foreach ($id in ($ids | Sort-Object -Unique)) {
        Stop-Process -Id $id -Force -ErrorAction SilentlyContinue
    }
    Remove-Item $PidFile -ErrorAction SilentlyContinue
}

function Stop-Publicacao {
    tailscale funnel --https=443 off 2>$null | Out-Null
    tailscale serve --https=8443 off 2>$null | Out-Null
}

function Show-Status($hostTs) {
    Write-Passo 'Tailscale'
    tailscale funnel status
    Write-Passo 'Aplicação'
    if (Test-Health) { Write-Ok "rodando em http://127.0.0.1:$Porta (PID $(Get-AppPid))" } else { Write-Aviso 'não está respondendo' }
    Write-Host ''
    Write-Host "URL pública: https://$hostTs" -ForegroundColor Green
}

# ---------------------------------------------------------------------------------------------
Assert-Comando tailscale 'Instale o Tailscale: https://tailscale.com/download'
$hostTs = Get-TailscaleHost
$urlPublica = "https://$hostTs"

if ($Status) { Show-Status $hostTs; return }

if ($Parar) {
    Write-Passo 'Removendo publicação do Tailscale'
    Stop-Publicacao
    Write-Passo 'Parando a aplicação'
    Stop-App
    Write-Ok 'Fora do ar. Os containers (docker compose) continuam rodando; use "docker compose stop" para pará-los.'
    return
}

Assert-Comando docker 'Instale/abra o Docker Desktop.'
Assert-Comando dotnet 'Instale o .NET SDK 10.'
Push-Location $Raiz
try {
    # 1. .env
    if (-not (Test-Path $EnvFile)) {
        Write-Passo 'Criando .env a partir de .env.example'
        Copy-Item (Join-Path $Raiz '.env.example') $EnvFile
    }
    $smtpPorta = [int](Get-EnvValue 'MAILPIT_SMTP_PORT' '1025')
    $ocupada = Get-NetTCPConnection -LocalPort $smtpPorta -State Listen -ErrorAction SilentlyContinue |
        Where-Object { (Get-Process -Id $_.OwningProcess -ErrorAction SilentlyContinue).ProcessName -notmatch 'docker|com.docker|wslrelay|vpnkit' }
    if ($ocupada -and $smtpPorta -eq 1025) {
        Write-Aviso 'Porta 1025 ocupada por outro programa: usando 1026 para o SMTP do Mailpit.'
        Set-EnvValue 'MAILPIT_SMTP_PORT' '1026'; $smtpPorta = 1026
    }

    # 2. Credenciais do MinIO (obrigatório trocar a padrão antes de expor a API S3)
    $minioUser = Get-EnvValue 'MINIO_ROOT_USER' 'minioadmin'
    $minioPass = Get-EnvValue 'MINIO_ROOT_PASSWORD' 'minioadmin'
    $recriarMinio = $false
    if (-not $SemFotos -and ($minioPass -eq 'minioadmin' -or $minioPass.Length -lt 16)) {
        Write-Passo 'Trocando a senha padrão do MinIO (a API S3 vai ficar acessível pela internet)'
        $bytes = New-Object byte[] 24; [Security.Cryptography.RandomNumberGenerator]::Fill($bytes)
        $minioPass = [Convert]::ToBase64String($bytes) -replace '[+/=]', 'x'
        Set-EnvValue 'MINIO_ROOT_USER' $minioUser
        Set-EnvValue 'MINIO_ROOT_PASSWORD' $minioPass
        $recriarMinio = $true
        Write-Ok "Nova credencial gravada no .env (usuário: $minioUser). Console do MinIO: http://localhost:9001"
    }

    # 3. Containers
    Write-Passo 'Subindo postgres, minio e mailpit (docker compose)'
    if ($recriarMinio) { docker compose up -d --force-recreate minio minio-init | Out-Null }
    docker compose up -d postgres minio minio-init mailpit | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'docker compose falhou.' }
    $limite = (Get-Date).AddSeconds(60)
    while ((docker compose ps postgres --format '{{.Health}}') -ne 'healthy') {
        if ((Get-Date) -gt $limite) { throw 'Postgres não ficou saudável em 60 s.' }
        Start-Sleep -Seconds 2
    }
    Write-Ok 'Containers no ar.'

    # 4. Segredos da app alinhados com o .env (vale também para "dotnet run" manual)
    dotnet user-secrets set 'Storage:AccessKey' $minioUser --project $Projeto | Out-Null
    dotnet user-secrets set 'Storage:SecretKey' $minioPass --project $Projeto | Out-Null
    dotnet user-secrets set 'Email:Smtp:Port' "$smtpPorta" --project $Projeto | Out-Null

    # 5. Aplicação
    $rodando = Test-Health
    if ($Reiniciar -or $recriarMinio -or -not $rodando) {
        if (Get-AppPid) { Write-Passo 'Parando a instância atual da aplicação'; Stop-App; Start-Sleep -Seconds 2 }

        Write-Passo 'Aplicando migrations'
        if (-not (Get-Command dotnet-ef -ErrorAction SilentlyContinue)) { dotnet tool install --global dotnet-ef | Out-Null }
        dotnet ef database update --project $Projeto | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'dotnet ef database update falhou.' }

        Write-Passo "Iniciando a aplicação na porta $Porta"
        New-Item -ItemType Directory -Force -Path $LogDir | Out-Null
        # URLs pré-assinadas das fotos apontam para a URL pública (caminho /workout-photos no Funnel)
        $env:Storage__PublicUrl = if ($SemFotos) { $null } else { $urlPublica }
        $env:Storage__AccessKey = $minioUser
        $env:Storage__SecretKey = $minioPass
        $env:Email__Smtp__Port  = "$smtpPorta"
        $proc = Start-Process dotnet -PassThru -WindowStyle Hidden `
            -ArgumentList "run --project `"$Projeto`" --launch-profile http -- --urls http://127.0.0.1:$Porta" `
            -RedirectStandardOutput $LogFile -RedirectStandardError $ErrFile
        Set-Content -Path $PidFile -Value $proc.Id
        $limite = (Get-Date).AddSeconds(180)
        while (-not (Test-Health)) {
            if ($proc.HasExited) { throw "A aplicação encerrou ao iniciar. Veja $LogFile e $ErrFile." }
            if ((Get-Date) -gt $limite) { throw "A aplicação não respondeu em 180 s. Veja $LogFile." }
            Start-Sleep -Seconds 2
        }
        Write-Ok "Aplicação no ar (log: $LogFile)."
    } else {
        Write-Ok "Aplicação já está rodando na porta $Porta (use -Reiniciar para reiniciar)."
        if (-not $SemFotos) { Write-Aviso 'Se ela não foi iniciada por este script, as fotos podem não abrir fora daqui: rode com -Reiniciar.' }
    }

    # 6. Tailscale Funnel (público) e Serve (só tailnet)
    Write-Passo 'Publicando com Tailscale Funnel'
    Stop-Publicacao
    tailscale funnel --bg --https=443 "http://127.0.0.1:$Porta" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'tailscale funnel falhou. Confira se o Funnel está liberado na política da tailnet (admin console > Access controls).' }
    if (-not $SemFotos) {
        tailscale funnel --bg --https=443 --set-path=/workout-photos "http://127.0.0.1:$PortaMinio/workout-photos" | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'Falha ao publicar /workout-photos.' }
    }
    if (-not $SemMailpit) {
        tailscale serve --bg --https=8443 "http://127.0.0.1:$PortaMailpit" | Out-Null
    }

    # 7. Verificação pela URL pública (o DNS/certificado pode levar alguns segundos na primeira vez)
    Write-Passo 'Verificando a URL pública'
    $ok = $false
    for ($i = 0; $i -lt 20 -and -not $ok; $i++) {
        try { $ok = (Invoke-WebRequest "$urlPublica/health" -UseBasicParsing -TimeoutSec 10).StatusCode -eq 200 } catch { Start-Sleep -Seconds 3 }
    }
    if ($ok) { Write-Ok 'Respondendo pela internet.' } else { Write-Aviso 'Ainda não respondeu pela URL pública (pode levar até 1 min na primeira vez). Teste no navegador.' }

    Write-Host ''
    Write-Host '------------------------------------------------------------' -ForegroundColor Green
    Write-Host " CN Endurance publicado para teste" -ForegroundColor Green
    Write-Host " URL pública (qualquer rede):  $urlPublica" -ForegroundColor Green
    if (-not $SemMailpit) { Write-Host " Mailpit (só na tailnet):      https://$($hostTs):8443" -ForegroundColor Green }
    Write-Host " Parar:  .\scripts\expor-tailscale.ps1 -Parar" -ForegroundColor Green
    Write-Host '------------------------------------------------------------' -ForegroundColor Green
    Write-Aviso 'A app roda em modo Development (páginas de erro detalhadas). Use só para teste e tire do ar depois.'
}
finally {
    Pop-Location
}
