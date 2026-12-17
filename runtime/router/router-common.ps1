# router-common.ps1 - funcoes compartilhadas entre o servidor (router.ps1) e os
# trabalhadores (router-worker.ps1). Nao executar sozinho: e carregado com dot-sourcing.

function Get-RouterConfig([string]$path) {
    if (-not (Test-Path $path)) { throw "Config nao encontrada: $path" }
    return (Get-Content $path -Raw -Encoding UTF8 | ConvertFrom-Json)
}

function Get-NowUnix {
    return [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
}

function Resolve-Url([string]$tpl) {
    return [regex]::Replace($tpl, '\$\{([A-Z0-9_]+)\}', {
        param($m)
        $name = $m.Groups[1].Value
        $v = [Environment]::GetEnvironmentVariable($name, 'Process')
        if (-not $v) { $v = [Environment]::GetEnvironmentVariable($name, 'User') }
        return $v
    })
}

function Get-ApiKey([string]$source) {
    if (-not $source) { return $null }
    if ($source -like 'env:*') {
        $name = $source.Substring(4)
        $v = [Environment]::GetEnvironmentVariable($name, 'Process')
        if (-not $v) { $v = [Environment]::GetEnvironmentVariable($name, 'User') }
        return $v
    }
    if ($source -eq 'kilo') {
        $p = Join-Path $env:USERPROFILE '.local\share\kilo\auth.json'
        if (Test-Path $p) {
            try {
                $a = Get-Content $p -Raw -Encoding UTF8 | ConvertFrom-Json
                return [string]$a.kilo.access
            } catch { return $null }
        }
        return $null
    }
    return $null
}

if (-not (Get-Variable -Name RouterLoggingEnabled -Scope Script -ErrorAction SilentlyContinue)) {
    $script:RouterLoggingEnabled = $false
}

function Protect-RouterLogText([string]$text) {
    if (-not $text) { return '' }
    $safe = $text -replace "`r|`n", ' '
    foreach ($target in @('Process', 'User')) {
        foreach ($name in [Environment]::GetEnvironmentVariables($target).Keys) {
            if ([string]$name -notmatch '(?i)(KEY|TOKEN|SECRET|PASSWORD|ACCOUNT_ID)') { continue }
            $value = [Environment]::GetEnvironmentVariable([string]$name, $target)
            if ($value -and $value.Length -ge 6) { $safe = $safe.Replace($value, '[REDACTED]') }
        }
    }
    $safe = [regex]::Replace($safe, '(?i)\bBearer\s+[^\s,;"]+', 'Bearer [REDACTED]')
    $safe = [regex]::Replace($safe, '(?i)(api[_-]?key|access[_-]?token|token|secret|password|authorization)\s*([:=])\s*[^\s,;}]+', '$1$2[REDACTED]')
    $safe = [regex]::Replace($safe, '(?<=accounts/)[0-9a-fA-F]{16,}(?=/)', '[REDACTED-ACCOUNT]')
    # token do proprio roteador: nunca pode aparecer em log, nem em cauda de erro
    $segredo = $script:RouterTokenSecret
    if ($segredo -and ([string]$segredo).Length -ge 8) { $safe = $safe.Replace([string]$segredo, '[REDACTED-TOKEN]') }
    if ($env:USERPROFILE) { $safe = $safe.Replace($env:USERPROFILE, '<user>') }
    if ($safe.Length -gt 900) { $safe = $safe.Substring(0, 900) + '…' }
    return $safe
}

function Write-RouterLog([string]$logPath, [string]$msg) {
    if (-not $script:RouterLoggingEnabled) { return }
    $msg = Protect-RouterLogText $msg
    $line = "{0} {1}`r`n" -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'), $msg
    $logDir = Split-Path -Parent $logPath
    if (-not (Test-Path $logDir)) { New-Item -ItemType Directory -Force $logDir | Out-Null }
    $enc = New-Object System.Text.UTF8Encoding($false)
    for ($i = 0; $i -lt 5; $i++) {
        try {
            if ((Test-Path $logPath) -and ((Get-Item $logPath).Length -gt 4MB)) {
                Move-Item $logPath "$logPath.old" -Force -ErrorAction SilentlyContinue
            }
            [System.IO.File]::AppendAllText($logPath, $line, $enc)
            return
        } catch {
            Start-Sleep -Milliseconds 60
        }
    }
}

# estado: arquivo JSON com cooldowns e contador de falhas por provedor
function Read-RouterState([string]$statePath) {
    $st = @{}
    if (-not (Test-Path $statePath)) { return $st }
    for ($i = 0; $i -lt 5; $i++) {
        try {
            $j = Get-Content $statePath -Raw -Encoding UTF8 | ConvertFrom-Json
            foreach ($p in $j.cooldowns.PSObject.Properties) {
                $st[$p.Name] = @{
                    until  = [int64]$p.Value.until
                    reason = [string]$p.Value.reason
                    fails  = [int]$p.Value.fails
                }
            }
            return $st
        } catch {
            Start-Sleep -Milliseconds 60
        }
    }
    return $st
}

function Write-RouterState([string]$statePath, $state) {
    $stateDir = Split-Path -Parent $statePath
    if (-not (Test-Path $stateDir)) { New-Item -ItemType Directory -Force $stateDir | Out-Null }
    $now = Get-NowUnix
    $obj = @{ cooldowns = @{} }
    foreach ($k in $state.Keys) {
        $c = $state[$k]
        if ($c.until -gt $now) {
            $obj.cooldowns[$k] = @{ until = $c.until; reason = $c.reason; fails = $c.fails }
        }
    }
    $json = $obj | ConvertTo-Json -Depth 5
    $enc = New-Object System.Text.UTF8Encoding($false)
    for ($i = 0; $i -lt 8; $i++) {
        try {
            [System.IO.File]::WriteAllText($statePath, $json, $enc)
            return
        } catch {
            Start-Sleep -Milliseconds 50
        }
    }
}

function Test-RouterCooldown($state, [string]$id) {
    $c = $state[$id]
    if (-not $c) { return $false }
    return ($c.until -gt (Get-NowUnix))
}

# Registra falha com escalonamento: 1a falha usa o tempo base, depois dobra,
# ate o teto de 6 horas. Assim um provedor sem cota diaria nao e' testado a cada 5 min.
function Set-RouterCooldown([string]$statePath, [string]$id, [int]$seconds, [string]$reason, [switch]$Falhou) {
    $state = Read-RouterState $statePath
    if (-not $Falhou) {
        if ($state.ContainsKey($id)) { $state.Remove($id) }
        Write-RouterState $statePath $state
        return 0
    }
    $fails = 1
    if ($state.ContainsKey($id)) { $fails = [int]$state[$id].fails + 1 }
    $fator = [Math]::Pow(2, [Math]::Min($fails - 1, 6))
    $total = [int]($seconds * $fator)
    $teto = 21600
    if ($total -gt $teto) { $total = $teto }
    $state[$id] = @{
        until  = (Get-NowUnix) + $total
        reason = $reason
        fails  = $fails
    }
    Write-RouterState $statePath $state
    return $total
}

function Get-CooldownSeconds($cfg, [int]$code, [string]$kind) {
    $map = $cfg.cooldown_seconds
    if ($kind -eq 'timeout' -or $kind -eq 'network') {
        if ($map.timeout) { return [int]$map.timeout }
        return 120
    }
    $key = [string]$code
    if ($code -ge 500) { $key = '5xx' }
    $v = $map.$key
    if ($null -eq $v) { return 300 }
    return [int]$v
}

function Split-ModelFromBody([string]$body) {
    $m = [regex]::Match($body, '"model"\s*:\s*"([^"]*)"')
    if ($m.Success) { return $m.Groups[1].Value }
    return ''
}

function Rewrite-Model([string]$body, [string]$target) {
    $rx = New-Object System.Text.RegularExpressions.Regex('"model"\s*:\s*"[^"]*"')
    return $rx.Replace($body, ('"model":"' + $target + '"'), 1)
}

function Is-Multimodal([string]$body) {
    # Detecta formato OpenAI: "content": [{"type": "image_url", "image_url": {"url": "..."}}]
    $hasImageUrl = [regex]::Match($body, '"image_url"')
    if ($hasImageUrl.Success) { return $true }

    # Detecta array 'content' com item que começa com "image" (type="image_url" ou type="image")
    $contentArray = [regex]::Match($body, '"content"\s*:\s*\[')
    if ($contentArray.Success) {
        # Procura por "type": "image_url" ou "type": "image" dentro do array
        $typeImage = [regex]::Match($body, '"type"\s*:\s*"image[^"]*"')
        if ($typeImage.Success) { return $true }
        # Also check for "image_url" as a key in content items
        $imgUrlInContent = [regex]::Match($body, '"image_url"')
        if ($imgUrlInContent.Success) { return $true }
    }
    return $false
}

function Get-RequestCapabilities([string]$body) {
    $caps = @{ images = $false; audio = $false; video = $false; pdf = $false; tools = $false; required = @() }
    if (-not $body) { return $caps }
    $caps.images = [bool](Is-Multimodal $body)
    if (-not $caps.images) {
        $caps.images = [regex]::IsMatch($body, '"type"\s*:\s*"image[^"]*"') -or [regex]::IsMatch($body, '"image_url"\s*:')
    }
    $caps.audio = [regex]::IsMatch($body, '"type"\s*:\s*"(?:input_audio|audio_url|audio)"') -or [regex]::IsMatch($body, '"(?:input_audio|audio_url)"\s*:')
    $caps.video = [regex]::IsMatch($body, '"type"\s*:\s*"(?:video_url|video)"') -or [regex]::IsMatch($body, '"video_url"\s*:')
    $caps.pdf = [regex]::IsMatch($body, '"type"\s*:\s*"(?:file|pdf|document)"') -or [regex]::IsMatch($body, '"(?:file_data|pdf_url)"\s*:')
    $caps.tools = [regex]::IsMatch($body, '"tools"\s*:\s*\[')
    $req = @()
    if ($caps.images) { $req += 'images' }
    if ($caps.audio) { $req += 'audio' }
    if ($caps.video) { $req += 'video' }
    if ($caps.pdf) { $req += 'pdf' }
    $caps.required = $req
    return $caps
}

function Test-OrchestratorEnabled($cfg) {
    if ($null -eq $cfg) { return $false }
    $prop = $cfg.PSObject.Properties['orchestrator_enabled']
    if (-not $prop) { return $false }
    return [bool]$prop.Value
}

# capabilities.json (por modelo, com o id do provedor como chave alternativa).
# Se o modelo tem registro salvo, ele prevalece; senao valem os campos
# supports_* gravados em providers.json.
function Read-CapabilitiesStore([string]$path) {
    $store = @{}
    if (-not $path -or -not (Test-Path $path)) { return $store }
    for ($i = 0; $i -lt 5; $i++) {
        try {
            $j = Get-Content $path -Raw -Encoding UTF8 | ConvertFrom-Json
            if ($j -and $j.models) {
                foreach ($prop in $j.models.PSObject.Properties) {
                    $m = $prop.Value
                    $store[[string]$prop.Name] = @{
                        images = ($m.images -eq $true)
                        audio  = ($m.audio -eq $true)
                        video  = ($m.video -eq $true)
                        pdf    = ($m.pdf -eq $true)
                        tools  = ($m.tools -eq $true)
                    }
                }
            }
            return $store
        } catch {
            Start-Sleep -Milliseconds 60
        }
    }
    return $store
}

function Get-ProviderCapabilities($prov, $store) {
    $caps = @{
        images = ($prov.supports_images -eq $true)
        audio  = ($prov.supports_audio -eq $true)
        video  = ($prov.supports_video -eq $true)
        pdf    = ($prov.supports_pdf -eq $true)
        tools  = ($prov.supports_tools -eq $true)
    }
    if ($store -and $prov) {
        $entry = $null
        if ($prov.model -and $store.ContainsKey([string]$prov.model)) { $entry = $store[[string]$prov.model] }
        elseif ($prov.id -and $store.ContainsKey([string]$prov.id)) { $entry = $store[[string]$prov.id] }
        if ($entry) {
            $caps.images = ($entry.images -eq $true)
            $caps.audio = ($entry.audio -eq $true)
            $caps.video = ($entry.video -eq $true)
            $caps.pdf = ($entry.pdf -eq $true)
            $caps.tools = ($entry.tools -eq $true)
        }
    }
    return $caps
}

function Test-ProviderCapability($prov, [string]$name, $store) {
    $caps = Get-ProviderCapabilities $prov $store
    if ($caps.ContainsKey($name)) { return [bool]$caps[$name] }
    return $false
}

function Test-ProviderCapabilities($prov, $required, $store) {
    foreach ($cap in @($required)) {
        if (-not (Test-ProviderCapability $prov ([string]$cap) $store)) { return $false }
    }
    return $true
}

function Get-ChainOrder($cfg, [string]$alias, [string]$body = '', $capStore = $null) {
    $all = @($cfg.chain)
    $primary = New-Object System.Collections.ArrayList
    $hasNamed = $false
    # Cadeia nomeada por especialidade ("code", "music", ...): usa os provedores
    # listados em cfg.chains.<nome>, na ordem em que foram escritos.
    if ($alias -and $cfg.chains) {
        $prop = $cfg.chains.PSObject.Properties[$alias]
        if ($prop -and $prop.Value) {
            foreach ($wanted in @($prop.Value)) {
                $w = [string]$wanted
                foreach ($p in $all) {
                    if ([string]$p.id -eq $w) { [void]$primary.Add($p) }
                }
            }
            if ($primary.Count -gt 0) { $hasNamed = $true }
        }
    }
    if (-not $hasNamed) {
        # Se o alias for o id de um provedor, comeca nele e gira a cadeia inteira.
        $ids = @($all | ForEach-Object { $_.id })
        $start = 0
        if ($alias -and ($ids -contains $alias)) { $start = [array]::IndexOf($ids, $alias) }
        for ($i = 0; $i -lt $ids.Count; $i++) {
            [void]$primary.Add($all[($start + $i) % $ids.Count])
        }
    }

    $orch = Test-OrchestratorEnabled $cfg
    $caps = Get-RequestCapabilities $body
    $required = @($caps.required)
    $order = New-Object System.Collections.ArrayList
    $seen = @{}

    # Modalidade obrigatoria (imagem/audio/video/PDF): o provedor precisa aceitar
    # TODAS as modalidades pedidas. Isso vale com o orquestrador ligado ou
    # desligado; a ordem da cadeia nomeada tem prioridade e o resto da cadeia
    # entra como fallback compativel (nunca um provedor incompativel).
    if ($required.Count -gt 0) {
        foreach ($p in $primary) {
            if ((Test-ProviderCapabilities $p $required $capStore) -and -not $seen[[string]$p.id]) {
                [void]$order.Add($p); $seen[[string]$p.id] = $true
            }
        }
        foreach ($p in $all) {
            if ((Test-ProviderCapabilities $p $required $capStore) -and -not $seen[[string]$p.id]) {
                [void]$order.Add($p); $seen[[string]$p.id] = $true
            }
        }
        return $order
    }

    # Ferramentas: provedores com suporte a ferramentas vem primeiro, de novo
    # independente do orquestrador; se nenhum declarar suporte, segue a cadeia
    # normal para nao bloquear o pedido.
    if ($caps.tools) {
        foreach ($p in $primary) {
            if ((Test-ProviderCapability $p 'tools' $capStore) -and -not $seen[[string]$p.id]) {
                [void]$order.Add($p); $seen[[string]$p.id] = $true
            }
        }
        foreach ($p in $all) {
            if ((Test-ProviderCapability $p 'tools' $capStore) -and -not $seen[[string]$p.id]) {
                [void]$order.Add($p); $seen[[string]$p.id] = $true
            }
        }
        if ($order.Count -gt 0) {
            foreach ($p in $primary) {
                if (-not $seen[[string]$p.id]) { [void]$order.Add($p); $seen[[string]$p.id] = $true }
            }
            foreach ($p in $all) {
                if (-not $seen[[string]$p.id]) { [void]$order.Add($p); $seen[[string]$p.id] = $true }
            }
            return $order
        }
    }

    # Texto puro: desligado mantem a ordem classica sem completar cadeia nomeada;
    # ligado completa com o resto da cadeia como fallback.
    foreach ($p in $primary) {
        if (-not $seen[[string]$p.id]) { [void]$order.Add($p); $seen[[string]$p.id] = $true }
    }
    if ($orch) {
        foreach ($p in $all) {
            if (-not $seen[[string]$p.id]) { [void]$order.Add($p); $seen[[string]$p.id] = $true }
        }
    }
    return $order
}

function Write-JsonToContext($ctx, [int]$status, $obj) {
    $bytes = [System.Text.Encoding]::UTF8.GetBytes(($obj | ConvertTo-Json -Depth 8))
    $ctx.Response.StatusCode = $status
    $ctx.Response.ContentType = 'application/json; charset=utf-8'
    $ctx.Response.ContentLength64 = $bytes.Length
    $ctx.Response.OutputStream.Write($bytes, 0, $bytes.Length)
    $ctx.Response.OutputStream.Flush()
    $ctx.Response.Close()
}

function Read-RequestBody($ctx) {
    $enc = $null
    $encName = $ctx.Request.Headers['Content-Encoding']
    $stream = $ctx.Request.InputStream
    if ($encName -and $encName.ToLower().Contains('gzip')) {
        $gz = New-Object System.IO.Compression.GZipStream($stream, [System.IO.Compression.CompressionMode]::Decompress)
        $sr = New-Object System.IO.StreamReader($gz, [System.Text.Encoding]::UTF8)
        $txt = $sr.ReadToEnd()
        $sr.Close()
        return $txt
    }
    $sr = New-Object System.IO.StreamReader($stream, [System.Text.Encoding]::UTF8)
    $txt = $sr.ReadToEnd()
    $sr.Close()
    return $txt
}

# ---------------------------------------------------------------------------
# Token local do roteador.
#
# Escutar em 127.0.0.1 nao basta: qualquer pagina aberta no navegador do usuario
# consegue fazer POST para http://127.0.0.1:8765. Por isso toda rota exige
# Authorization: Bearer <token>. O token e' aleatorio (32 bytes), gerado uma vez
# e guardado em <DataDir>\state\router-token.txt, dentro do perfil do usuario.
# O lancador (zentra-router.exe) le o mesmo arquivo e devolve o token ao cliente
# de conversa, entao a chave acompanha o roteador sem o usuario digitar nada.
# ---------------------------------------------------------------------------

function Get-RouterTokenPath([string]$dataDir) {
    return (Join-Path (Join-Path $dataDir 'state') 'router-token.txt')
}

function New-RouterTokenValue {
    $bytes = New-Object byte[] 32
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
    $sb = New-Object System.Text.StringBuilder
    foreach ($b in $bytes) { [void]$sb.Append($b.ToString('x2')) }
    return $sb.ToString()
}

function Read-RouterTokenFile([string]$path) {
    if (-not (Test-Path $path)) { return '' }
    try {
        $t = [string]([System.IO.File]::ReadAllText($path, [System.Text.Encoding]::UTF8))
        $t = [regex]::Replace($t, '\s', '')
        if ($t.Length -ge 32) { return $t }
    } catch { }
    return ''
}

# Le o token do disco; se nao existir (ou estiver corrompido), cria um novo.
function Get-RouterToken([string]$dataDir) {
    $path = Get-RouterTokenPath $dataDir
    $dir = Split-Path -Parent $path
    if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Force $dir | Out-Null }
    for ($i = 0; $i -lt 6; $i++) {
        $atual = Read-RouterTokenFile $path
        if ($atual) { return $atual }
        $novo = New-RouterTokenValue
        try {
            $enc = New-Object System.Text.UTF8Encoding($false)
            [System.IO.File]::WriteAllText($path, $novo, $enc)
            return $novo
        } catch {
            Start-Sleep -Milliseconds 60
        }
    }
    $final = Read-RouterTokenFile $path
    if ($final) { return $final }
    throw "Nao foi possivel criar o token do roteador em $path"
}

# ---------------------------------------------------------------------------
# Porteiro aplicado a TODAS as rotas, antes de qualquer despacho.
#
#   1. Host   - aceita somente "127.0.0.1:<porta>". Bloqueia DNS rebinding: um
#               site externo que resolve para 127.0.0.1 chega com outro Host.
#   2. Origem - rejeita requisicao de navegador (cabecalhos Origin ou
#               Sec-Fetch-Site). Cliente OpenAI legitimo nao envia esses campos.
#   3. Token  - exige "Authorization: Bearer <token do arquivo>".
#
# Devolve @{ ok = $true } ou @{ ok = $false; status = 401|403; motivo = '...' }.
# O motivo e' um rotulo fixo: o token nunca entra na resposta nem no log.
# ---------------------------------------------------------------------------

function Test-RouterAccess($ctx, [int]$port, [string]$token, [bool]$allowLegacy) {
    $hostRecebido = ''
    try { $hostRecebido = [string]$ctx.Request.Headers['Host'] } catch { }
    if (-not $hostRecebido) { return @{ ok = $false; status = 403; motivo = 'host-ausente' } }
    if ($hostRecebido.Trim().ToLowerInvariant() -ne "127.0.0.1:$port") {
        return @{ ok = $false; status = 403; motivo = 'host-invalido' }
    }

    $origem = ''
    try { $origem = [string]$ctx.Request.Headers['Origin'] } catch { }
    if ($origem) { return @{ ok = $false; status = 403; motivo = 'origem-navegador' } }
    $fetchSite = ''
    try { $fetchSite = [string]$ctx.Request.Headers['Sec-Fetch-Site'] } catch { }
    if ($fetchSite) { return @{ ok = $false; status = 403; motivo = 'requisicao-de-navegador' } }

    $auth = ''
    try { $auth = [string]$ctx.Request.Headers['Authorization'] } catch { }
    if (-not $auth) { return @{ ok = $false; status = 401; motivo = 'token-ausente' } }
    if (-not ($auth -match '^(?i)Bearer\s+(\S+)\s*$')) {
        return @{ ok = $false; status = 401; motivo = 'esquema-invalido' }
    }
    $enviado = $Matches[1]
    if ($token -and [string]::Equals($enviado, $token, [System.StringComparison]::Ordinal)) {
        return @{ ok = $true; legado = $false }
    }
    if ($allowLegacy -and [string]::Equals($enviado, 'local', [System.StringComparison]::Ordinal)) {
        return @{ ok = $true; legado = $true }
    }
    return @{ ok = $false; status = 401; motivo = 'token-invalido' }
}
