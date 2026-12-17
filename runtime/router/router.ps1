# router.ps1 - roteador local OpenAI-compativel com troca automatica de provedor.
#
# O Goose (ou qualquer cliente OpenAI) aponta para http://127.0.0.1:8765/v1 e usa
# o modelo "auto". O roteador manda o pedido para o primeiro provedor saudavel da
# cadeia. Se o provedor falhar (401/402/403/429/5xx/timeout/rede), ele entra em
# cooldown com escalonamento e o proximo assume - o cliente nem percebe.
#
# Endpoints:
#   POST /v1/chat/completions   proxy com failover (streaming repassado em tempo real)
#   GET  /v1/models             aliases disponiveis
#   GET  /health                estado da cadeia, cooldowns e falhas
#   POST /admin/reset           limpa todos os cooldowns
#   GET  /                      mesma coisa que /health, em texto
#
# Uso:
#   powershell -NoProfile -ExecutionPolicy Bypass -File router.ps1
#   powershell -NoProfile -ExecutionPolicy Bypass -File router.ps1 -Port 8766 -ConfigPath outro.json
#
# Cada requisicao roda em um runspace separado (N em paralelo), entao um pedido
# longo nao trava os outros.

param(
    [int]$Port = 0,
    [string]$ConfigPath = '',
    [string]$DataDir = '',
    # Endereco de escuta. So loopback: o roteador nunca deve ficar visivel na rede.
    [string]$Bind = '127.0.0.1',
    [switch]$EnableLogging,
    [int]$MaxWorkers = 6,
    # PID do dono (o Goose). Quando ele morrer, o roteador encerra sozinho.
    [int]$WatchPid = 0,
    # Encerra apos N minutos sem nenhum pedido e sem worker ativo. 0 = desligado.
    [int]$IdleMinutes = 0
)

$ErrorActionPreference = 'Stop'
$baseDir = Split-Path -Parent $MyInvocation.MyCommand.Path
. (Join-Path $baseDir 'router-common.ps1')

if (-not $ConfigPath) {
    if ($env:ZENTRA_ROUTER_CONFIG) { $ConfigPath = $env:ZENTRA_ROUTER_CONFIG }
    elseif ($DataDir) { $ConfigPath = Join-Path $DataDir 'providers.json' }
    else { $ConfigPath = Join-Path $baseDir 'providers.json' }
}
if (-not $DataDir) { $DataDir = Split-Path -Parent $ConfigPath }
$cfg = Get-RouterConfig $ConfigPath
if (-not $Port) {
    $Port = if ($env:ZENTRA_ROUTER_PORT) { [int]$env:ZENTRA_ROUTER_PORT } else { [int]$cfg.port }
}
$script:RouterLoggingEnabled = [bool]$EnableLogging

# Endereco de escuta: aceita somente loopback literal. Qualquer outra coisa
# (0.0.0.0, +, *, nome de maquina) abriria o roteador para a rede local.
if ($Bind -notin @('127.0.0.1', '::1', 'localhost')) {
    Write-Host "ERRO: bind '$Bind' nao permitido; use 127.0.0.1"
    exit 1
}
if ($Bind -ne '127.0.0.1') { $Bind = '127.0.0.1' }

$script:RouterTokenSecret = Get-RouterToken $DataDir
$allowLegacyKey = $true
if ($null -ne $cfg.allow_legacy_key) { $allowLegacyKey = [bool]$cfg.allow_legacy_key }

$stateDir = Join-Path $DataDir 'state'
$logDir = Join-Path $DataDir 'logs'
New-Item -ItemType Directory -Force $stateDir | Out-Null
if ($EnableLogging) { New-Item -ItemType Directory -Force $logDir | Out-Null }
$statePath = Join-Path $stateDir "state-$Port.json"
$logPath = Join-Path $logDir "router-$Port.log"
$workerPath = Join-Path $baseDir 'router-worker.ps1'
$commonPath = Join-Path $baseDir 'router-common.ps1'
$workerScript = [System.IO.File]::ReadAllText($workerPath, (New-Object System.Text.UTF8Encoding($false)))

[System.Net.ServicePointManager]::SecurityProtocol = [System.Net.SecurityProtocolType]::Tls12
[System.Net.ServicePointManager]::Expect100Continue = $false
[System.Net.ServicePointManager]::DefaultConnectionLimit = 24

$listener = New-Object System.Net.HttpListener
$listener.Prefixes.Add("http://${Bind}:$Port/")
try {
    $listener.Start()
} catch {
    Write-RouterLog $logPath "ERRO ao abrir $Bind`:$Port : $($_.Exception.Message)"
    Write-Host "ERRO: porta $Port indisponivel (ja existe um roteador rodando?)"
    exit 1
}
if ($listener.Prefixes.Count -ne 1 -or $listener.Prefixes[0] -ne "http://${Bind}:$Port/") {
    Write-Host "ERRO: prefixo de escuta inesperado"
    try { $listener.Stop() } catch { }
    exit 1
}

$pool = [runspacefactory]::CreateRunspacePool(1, $MaxWorkers)
$pool.Open()

$inicioServidor = Get-Date -Format 'dd/MM/yyyy HH:mm:ss'

Write-RouterLog $logPath ("INICIO porta={0} cadeia={1} workers={2}" -f $Port, (($cfg.chain | ForEach-Object { $_.id }) -join '>'), $MaxWorkers)

$running = New-Object System.Collections.ArrayList

# ---------------------------------------------------------------------------
# Vigia de ciclo de vida: o roteador nao e um servico permanente. Ele existe
# enquanto o dono (Goose) existir e morre junto com ele ou apos ociosidade.
# ---------------------------------------------------------------------------
$ultimoUso = Get-Date
if ($WatchPid -gt 0) { Write-RouterLog $logPath "VIGIA dono PID=$WatchPid (encerra quando ele sair)" }
if ($IdleMinutes -gt 0) { Write-RouterLog $logPath "VIGIA ociosidade maxima=${IdleMinutes}min" }

function Get-MotivoEncerramento {
    param([int]$OwnerPid, [int]$Idle, [datetime]$Ultimo, [int]$EmAndamento)
    if ($OwnerPid -gt 0) {
        $dono = Get-Process -Id $OwnerPid -ErrorAction SilentlyContinue
        if (-not $dono) { return 'dono-encerrado' }
    }
    if ($Idle -gt 0 -and $EmAndamento -le 0) {
        if (((Get-Date) - $Ultimo).TotalMinutes -ge $Idle) { return 'ocioso' }
    }
    return ''
}

function Complete-Finished {
    for ($i = $running.Count - 1; $i -ge 0; $i--) {
        $item = $running[$i]
        if ($item.PS.InvocationStateInfo.State -in 'Completed', 'Failed', 'Stopped') {
            try { $item.PS.EndInvoke($item.Handle) } catch {
                Write-RouterLog $logPath ("FALHA no worker: {0}" -f $_.Exception.Message)
            }
            try { $item.PS.Dispose() } catch { }
            $running.RemoveAt($i)
        }
    }
}

$motivoFim = ''
while ($listener.IsListening) {
    # espera nao bloqueante: a cada 1s confere dono e ociosidade
    $espera = $listener.GetContextAsync()
    $motivoFim = ''
    while (-not $espera.AsyncWaitHandle.WaitOne(1000)) {
        Complete-Finished
        $motivoFim = Get-MotivoEncerramento -OwnerPid $WatchPid -Idle $IdleMinutes -Ultimo $ultimoUso -EmAndamento $running.Count
        if ($motivoFim) { break }
    }
    if ($motivoFim) {
        Write-RouterLog $logPath "ENCERRANDO ($motivoFim): dono=$WatchPid ocioso=${IdleMinutes}min"
        break
    }

    try {
        $ctx = $espera.GetAwaiter().GetResult()
        $ultimoUso = Get-Date
    } catch {
        if (-not $listener.IsListening) { break }
        Write-RouterLog $logPath "GetContext falhou: $($_.Exception.Message)"
        Start-Sleep -Milliseconds 250
        continue
    }

    try {
        $path = $ctx.Request.Url.AbsolutePath
        $method = $ctx.Request.HttpMethod

        # Porteiro aplicado a TODAS as rotas antes do despacho: Host, Origin/
        # Sec-Fetch-Site e token. O log registra so rotulo e rota.
        $acesso = Test-RouterAccess $ctx $Port $script:RouterTokenSecret $allowLegacyKey
        $rotaPublica = ($method -eq 'GET' -and ($path -eq '/health' -or $path -eq '/' -or $path -eq '/status'))
        if (-not $acesso.ok) {
            if ($rotaPublica -and $acesso.motivo -eq 'token-ausente') {
                Write-RouterLog $logPath ("ACESSO minimo rota={0} {1}" -f $method, $path)
                Write-JsonToContext $ctx 200 @{
                    ok     = $true
                    engine = 'zentra-manager-router'
                    porta  = $Port
                }
                continue
            }
            Write-RouterLog $logPath ("ACESSO negado status={0} motivo={1} rota={2} {3}" -f $acesso.status, $acesso.motivo, $method, $path)
            Write-JsonToContext $ctx $acesso.status @{ ok = $false; erro = $acesso.motivo }
            continue
        }
        if ($acesso.legado) {
            Write-RouterLog $logPath ("ACESSO legado rota={0} {1}" -f $method, $path)
        }

        # rotas administrativas e de status: atendidas aqui mesmo, rapidas
        if ($rotaPublica) {
            Complete-Finished
            $state = Read-RouterState $statePath
            $now = Get-NowUnix
            $linhas = foreach ($p in $cfg.chain) {
                $c = $state[$p.id]
                $ativo = [bool]($c -and $c.until -gt $now)
                [pscustomobject]@{
                    id          = $p.id
                    modelo      = $p.model
                    estado      = if ($ativo) { 'cooldown' } else { 'pronto' }
                    faltam_seg  = if ($ativo) { $c.until - $now } else { 0 }
                    falhas      = if ($c) { $c.fails } else { 0 }
                    motivo      = if ($c) { $c.reason } else { '' }
                }
            }
            Write-JsonToContext $ctx 200 @{
                ok            = $true
                engine        = 'zentra-manager-router'
                porta         = $Port
                workers       = "$($running.Count)/$MaxWorkers"
                inicio        = $inicioServidor
                agora         = (Get-Date -Format 'dd/MM/yyyy HH:mm:ss')
                cadeia        = @($linhas)
            }
            continue
        }

        if ($method -eq 'POST' -and $path -eq '/admin/reset') {
            Write-RouterState $statePath @{}
            Write-RouterLog $logPath "ADMIN reset de cooldowns solicitado"
            Write-JsonToContext $ctx 200 @{ ok = $true; mensagem = 'Cooldowns limpos.' }
            continue
        }

        if ($method -eq 'GET' -and ($path -eq '/v1/models' -or $path -eq '/models')) {
            $ids = @('auto') + @($cfg.chain | ForEach-Object { $_.id })
            $data = foreach ($id in $ids) { @{ id = $id; object = 'model'; owned_by = 'zentra-router' } }
            Write-RouterLog $logPath ("MODELOS rota={0} itens={1}" -f $path, $ids.Count)
            Write-JsonToContext $ctx 200 @{ object = 'list'; data = @($data) }
            continue
        }

        if ($method -eq 'POST' -and ($path -eq '/v1/chat/completions' -or $path -eq '/chat/completions')) {
            Complete-Finished
            Write-RouterLog $logPath ("CHAT recebido rota={0} workers={1}/{2}" -f $path, $running.Count, $MaxWorkers)
            $ps = [powershell]::Create()
            $ps.RunspacePool = $pool
            [void]$ps.AddScript($workerScript).AddArgument($ctx).AddArgument($ConfigPath).AddArgument($statePath).AddArgument($logPath).AddArgument($Port).AddArgument($commonPath).AddArgument([bool]$EnableLogging)
            $handle = $ps.BeginInvoke()
            [void]$running.Add([pscustomobject]@{ PS = $ps; Handle = $handle })
            continue
        }

        Write-RouterLog $logPath ("NAO_ENCONTRADA rota={0} {1}" -f $method, $path)
        Write-JsonToContext $ctx 404 @{ error = @{ message = "Rota nao encontrada: $method $path" } }
    } catch {
        Write-RouterLog $logPath "ERRO no atendimento: $($_.Exception.Message)"
        try { Write-JsonToContext $ctx 500 @{ error = @{ message = $_.Exception.Message } } } catch { }
    }
}

try { $pool.Close(); $pool.Dispose() } catch { }
$listener.Stop()
Write-RouterLog $logPath "FIM do roteador na porta $Port"
