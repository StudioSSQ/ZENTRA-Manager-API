# Teste do porteiro do roteador (Host, Origin, Sec-Fetch-Site e token).
# Usa SEMPRE porta livre e pasta de dados temporaria; nunca a 8765 nem os dados reais.
# Nunca imprime o token do roteador.
param(
    [string]$RouterScript = ''
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
if (-not $RouterScript) { $RouterScript = Join-Path $root 'runtime\router\router.ps1' }
if (-not (Test-Path $RouterScript)) { throw "router.ps1 nao encontrado: $RouterScript" }

$script:failures = 0
function Check([string]$name, [bool]$condition, [string]$detail) {
    if ($condition) { Write-Host "[PASS] $name" }
    else { $script:failures++; Write-Host "[FAIL] $name | $detail" }
}

function Get-FreePort([int]$avoid) {
    for ($try = 0; $try -lt 10; $try++) {
        $l = New-Object System.Net.Sockets.TcpListener([System.Net.IPAddress]::Loopback, 0)
        $l.Start()
        $p = [int]$l.LocalEndpoint.Port
        $l.Stop()
        if ($p -ne $avoid -and $p -ne 8765) { return $p }
    }
    throw "nao foi possivel reservar porta livre"
}

function Write-TestConfig([string]$path, [int]$port, [bool]$allowLegacy) {
    $obj = @{
        port = $port
        chain = @(@{
            id = 'teste'
            base_url = 'https://example.com/v1/chat/completions'
            model = 'modelo-teste'
            key_source = 'env:ZENTRA_ACCESS_TEST_KEY'
        })
        allow_legacy_key = $allowLegacy
        cooldown_seconds = @{ '429' = 300; '401' = 3600; '5xx' = 120; timeout = 120; network = 120 }
        request_timeout_seconds = 30
    }
    $json = $obj | ConvertTo-Json -Depth 6
    [System.IO.File]::WriteAllText($path, $json, (New-Object System.Text.UTF8Encoding($false)))
}

function Start-TestRouter([int]$port, [string]$dataDir, [string]$configPath, [bool]$logging) {
    $routerArgs = @(
        '-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-WindowStyle', 'Hidden',
        '-File', "`"$RouterScript`"", '-Port', "$port", '-ConfigPath', "`"$configPath`"",
        '-DataDir', "`"$dataDir`"", '-WatchPid', '0', '-IdleMinutes', '0'
    )
    if ($logging) { $routerArgs += '-EnableLogging' }
    $p = Start-Process powershell.exe -PassThru -WindowStyle Hidden -ArgumentList $routerArgs
    for ($i = 0; $i -lt 80; $i++) {
        try {
            $r = Invoke-WebRequest -Uri "http://127.0.0.1:$port/health" -UseBasicParsing -TimeoutSec 1
            if ($r.StatusCode -eq 200) { return $p }
        } catch { }
        Start-Sleep -Milliseconds 250
    }
    try { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue } catch { }
    throw "roteador nao subiu na porta $port"
}

function Wait-RouterToken([string]$dataDir) {
    $path = Join-Path (Join-Path $dataDir 'state') 'router-token.txt'
    for ($i = 0; $i -lt 60; $i++) {
        if (Test-Path $path) {
            try {
                $t = [string]([System.IO.File]::ReadAllText($path, [System.Text.Encoding]::UTF8))
                $t = [regex]::Replace($t, '\s', '')
                if ($t.Length -ge 32) { return $t }
            } catch { }
        }
        Start-Sleep -Milliseconds 100
    }
    throw "arquivo de token nao foi criado"
}

function Invoke-RouterHttp([string]$method, [int]$port, [string]$path, [string]$token, [string]$origin, [string]$fetchSite, [string]$body) {
    $req = [System.Net.HttpWebRequest][System.Net.WebRequest]::Create("http://127.0.0.1:$port$path")
    $req.Method = $method
    $req.Proxy = $null
    $req.Timeout = 5000
    $req.ReadWriteTimeout = 5000
    $req.KeepAlive = $false
    if ($token) { $req.Headers.Add('Authorization', "Bearer $token") }
    if ($origin) { $req.Headers.Add('Origin', $origin) }
    if ($fetchSite) { $req.Headers.Add('Sec-Fetch-Site', $fetchSite) }
    if ($method -eq 'POST') {
        $bytes = [System.Text.Encoding]::UTF8.GetBytes([string]$body)
        $req.ContentType = 'application/json'
        $req.ContentLength = $bytes.Length
        $s = $req.GetRequestStream()
        if ($bytes.Length -gt 0) { $s.Write($bytes, 0, $bytes.Length) }
        $s.Close()
    }
    $resp = $null
    try { $resp = $req.GetResponse() }
    catch [System.Net.WebException] { $resp = $_.Exception.Response }
    if (-not $resp) { return @{ Status = 0; Body = '' } }
    $code = [int]$resp.StatusCode
    $sr = New-Object System.IO.StreamReader($resp.GetResponseStream(), [System.Text.Encoding]::UTF8)
    $text = $sr.ReadToEnd()
    $sr.Close(); $resp.Close()
    return @{ Status = $code; Body = $text }
}

# Requisicao crua para controlar o cabecalho Host (HttpWebRequest ignora Host alternativo no .NET 4).
function Invoke-RouterRaw([string]$method, [int]$port, [string]$path, [string]$hostHeader, [string]$token) {
    $client = New-Object System.Net.Sockets.TcpClient
    try {
        $client.Connect('127.0.0.1', $port)
        $stream = $client.GetStream()
        $sb = New-Object System.Text.StringBuilder
        [void]$sb.Append("$method $path HTTP/1.1`r`n")
        [void]$sb.Append("Host: $hostHeader`r`n")
        if ($token) { [void]$sb.Append("Authorization: Bearer $token`r`n") }
        [void]$sb.Append("Connection: close`r`n`r`n")
        $bytes = [System.Text.Encoding]::ASCII.GetBytes($sb.ToString())
        $stream.Write($bytes, 0, $bytes.Length)
        $stream.Flush()
        $reader = New-Object System.IO.StreamReader($stream, [System.Text.Encoding]::UTF8)
        $raw = $reader.ReadToEnd()
        $reader.Close()
    } finally { $client.Close() }
    $m = [regex]::Match($raw, '^HTTP/1\.\d\s+(\d+)')
    $status = if ($m.Success) { [int]$m.Groups[1].Value } else { 0 }
    $idx = $raw.IndexOf("`r`n`r`n")
    $respBody = if ($idx -ge 0) { $raw.Substring($idx + 4) } else { '' }
    return @{ Status = $status; Body = $respBody }
}

function Convert-JsonOrNull([string]$text) {
    try { return ($text | ConvertFrom-Json) } catch { return $null }
}

$workRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("zentra-router-access-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $workRoot | Out-Null
$procs = New-Object System.Collections.ArrayList

try {
    $wrongToken = 'token-errado-de-teste-00000000000000000000'

    # ------------------------- roteador 1: allow_legacy_key = true, log ligado
    $port = Get-FreePort 0
    $dataDir = Join-Path $workRoot 'dados1'
    New-Item -ItemType Directory -Force $dataDir | Out-Null
    $configPath = Join-Path $dataDir 'providers.json'
    Write-TestConfig $configPath $port $true
    $proc = Start-TestRouter $port $dataDir $configPath $true
    [void]$procs.Add($proc)
    $token = Wait-RouterToken $dataDir
    Check 'token_generated' ($token.Length -ge 32) 'token file has at least 32 chars'

    # /health sem token: minimo
    $r = Invoke-RouterHttp 'GET' $port '/health' ''
    $j = Convert-JsonOrNull $r.Body
    $keys = @()
    if ($j) { $keys = @($j.PSObject.Properties | ForEach-Object { $_.Name } | Sort-Object) }
    Check 'health_no_token_minimal' ($r.Status -eq 200 -and $j -and $j.ok -eq $true -and $j.engine -eq 'zentra-manager-router' -and [int]$j.porta -eq $port -and ($keys -join ',') -eq 'engine,ok,porta') ("status=$($r.Status) keys=$($keys -join ',')")

    # /health com token: detalhe completo
    $r = Invoke-RouterHttp 'GET' $port '/health' $token
    $j = Convert-JsonOrNull $r.Body
    Check 'health_with_token_detail' ($r.Status -eq 200 -and $j -and $j.cadeia -and @($j.cadeia).Count -eq 1 -and $j.workers) ("status=$($r.Status)")

    # / e /status
    $r = Invoke-RouterHttp 'GET' $port '/' ''
    $j = Convert-JsonOrNull $r.Body
    Check 'root_no_token_minimal' ($r.Status -eq 200 -and $j -and $j.ok -eq $true -and $j.engine -eq 'zentra-manager-router' -and -not $j.PSObject.Properties['cadeia']) ("status=$($r.Status)")
    $r = Invoke-RouterHttp 'GET' $port '/' $token
    $j = Convert-JsonOrNull $r.Body
    Check 'root_with_token_detail' ($r.Status -eq 200 -and $j -and $j.cadeia) ("status=$($r.Status)")
    $r = Invoke-RouterHttp 'GET' $port '/status' ''
    $j = Convert-JsonOrNull $r.Body
    Check 'status_no_token_minimal' ($r.Status -eq 200 -and $j -and $j.ok -eq $true -and $j.engine -eq 'zentra-manager-router' -and [int]$j.porta -eq $port -and -not $j.PSObject.Properties['cadeia']) ("status=$($r.Status)")
    $r = Invoke-RouterHttp 'GET' $port '/status' $token
    $j = Convert-JsonOrNull $r.Body
    Check 'status_with_token_detail' ($r.Status -eq 200 -and $j -and $j.cadeia) ("status=$($r.Status)")

    # token errado no /health: 401
    $r = Invoke-RouterHttp 'GET' $port '/health' $wrongToken
    $j = Convert-JsonOrNull $r.Body
    Check 'health_wrong_token_401' ($r.Status -eq 401 -and $j -and $j.ok -eq $false -and $j.erro -eq 'token-invalido') ("status=$($r.Status)")

    # /v1/models
    $r = Invoke-RouterHttp 'GET' $port '/v1/models' ''
    $j = Convert-JsonOrNull $r.Body
    Check 'models_no_token_401' ($r.Status -eq 401 -and $j -and $j.ok -eq $false -and $j.erro -eq 'token-ausente') ("status=$($r.Status)")
    $r = Invoke-RouterHttp 'GET' $port '/v1/models' $wrongToken
    $j = Convert-JsonOrNull $r.Body
    Check 'models_wrong_token_401' ($r.Status -eq 401 -and $j -and $j.ok -eq $false -and $j.erro -eq 'token-invalido') ("status=$($r.Status)")
    $r = Invoke-RouterHttp 'GET' $port '/v1/models' $token
    $j = Convert-JsonOrNull $r.Body
    $ids = @()
    if ($j -and $j.data) { $ids = @($j.data | ForEach-Object { $_.id }) }
    Check 'models_valid_token_200' ($r.Status -eq 200 -and ($ids -contains 'auto')) ("status=$($r.Status)")

    # /chat/completions sem token: 401 sem chegar ao worker
    $r = Invoke-RouterHttp 'POST' $port '/v1/chat/completions' '' $null $null '{"model":"auto","messages":[]}'
    $j = Convert-JsonOrNull $r.Body
    Check 'chat_no_token_401' ($r.Status -eq 401 -and $j -and $j.erro -eq 'token-ausente') ("status=$($r.Status)")

    # /admin/reset sem token: 401 e cooldowns intactos
    $statePath = Join-Path (Join-Path $dataDir 'state') "state-$port.json"
    $until = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds() + 3600
    $seed = @{ cooldowns = @{ teste = @{ until = $until; reason = 'teste'; fails = 2 } } } | ConvertTo-Json -Depth 5
    [System.IO.File]::WriteAllText($statePath, $seed, (New-Object System.Text.UTF8Encoding($false)))
    $r = Invoke-RouterHttp 'POST' $port '/admin/reset' ''
    $j = Convert-JsonOrNull $r.Body
    $stateAfter = Convert-JsonOrNull ([System.IO.File]::ReadAllText($statePath, [System.Text.Encoding]::UTF8))
    $kept = ($stateAfter -and $stateAfter.cooldowns -and $stateAfter.cooldowns.teste -and [int64]$stateAfter.cooldowns.teste.until -eq $until)
    Check 'admin_reset_no_token_401_keeps_cooldowns' ($r.Status -eq 401 -and $j -and $j.ok -eq $false -and $kept) ("status=$($r.Status) cooldown_kept=$kept")

    # /admin/reset com token: 200 e limpa
    $r = Invoke-RouterHttp 'POST' $port '/admin/reset' $token
    $j = Convert-JsonOrNull $r.Body
    $stateAfter = Convert-JsonOrNull ([System.IO.File]::ReadAllText($statePath, [System.Text.Encoding]::UTF8))
    $cleared = ($stateAfter -and $stateAfter.cooldowns -and -not $stateAfter.cooldowns.PSObject.Properties['teste'])
    Check 'admin_reset_with_token_200_clears' ($r.Status -eq 200 -and $j -and $j.ok -eq $true -and $cleared) ("status=$($r.Status) cleared=$cleared")

    # Origin / Sec-Fetch-Site
    $r = Invoke-RouterHttp 'GET' $port '/health' $token 'http://exemplo.invalido'
    $j = Convert-JsonOrNull $r.Body
    Check 'origin_403' ($r.Status -eq 403 -and $j -and $j.ok -eq $false -and $j.erro -eq 'origem-navegador') ("status=$($r.Status)")
    $r = Invoke-RouterHttp 'GET' $port '/health' $token $null 'cross-site'
    $j = Convert-JsonOrNull $r.Body
    Check 'sec_fetch_site_403' ($r.Status -eq 403 -and $j -and $j.ok -eq $false -and $j.erro -eq 'requisicao-de-navegador') ("status=$($r.Status)")

    # Host diferente de 127.0.0.1:<porta>
    $r = Invoke-RouterRaw 'GET' $port '/health' "exemplo.invalido:$port" $token
    $j = Convert-JsonOrNull $r.Body
    Check 'host_invalid_403' ($r.Status -eq 403 -and $j -and $j.ok -eq $false -and $j.erro -eq 'host-invalido') ("status=$($r.Status)")
    $r = Invoke-RouterRaw 'GET' $port '/health' "localhost:$port" $token
    $j = Convert-JsonOrNull $r.Body
    Check 'host_localhost_403' ($r.Status -eq 403 -and $j -and $j.ok -eq $false -and $j.erro -eq 'host-invalido') ("status=$($r.Status)")
    $r = Invoke-RouterRaw 'GET' $port '/health' '127.0.0.1' $token
    $j = Convert-JsonOrNull $r.Body
    Check 'host_without_port_403' ($r.Status -eq 403 -and $j -and $j.ok -eq $false -and $j.erro -eq 'host-invalido') ("status=$($r.Status)")

    # chave legada "local" aceita com allow_legacy_key = true
    $r = Invoke-RouterHttp 'GET' $port '/v1/models' 'local'
    Check 'legacy_key_allowed_200' ($r.Status -eq 200) ("status=$($r.Status)")

    # log: token (real ou errado) nunca aparece
    $logPath = Join-Path (Join-Path $dataDir 'logs') "router-$port.log"
    $logText = if (Test-Path $logPath) { [System.IO.File]::ReadAllText($logPath, [System.Text.Encoding]::UTF8) } else { '' }
    Check 'log_has_access_labels' ($logText.Contains('ACESSO negado') -and $logText.Contains('motivo=token-invalido') -and $logText.Contains('rota=GET /v1/models')) 'log records only label and route'
    Check 'log_no_token' ($logText.Length -gt 0 -and -not $logText.Contains($token) -and -not $logText.Contains($wrongToken)) 'token never written to router log'

    try { Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue } catch { }
    Start-Sleep -Milliseconds 500

    # ------------------------- roteador 2: allow_legacy_key = false
    $port2 = Get-FreePort $port
    $dataDir2 = Join-Path $workRoot 'dados2'
    New-Item -ItemType Directory -Force $dataDir2 | Out-Null
    $configPath2 = Join-Path $dataDir2 'providers.json'
    Write-TestConfig $configPath2 $port2 $false
    $proc2 = Start-TestRouter $port2 $dataDir2 $configPath2 $false
    [void]$procs.Add($proc2)
    $token2 = Wait-RouterToken $dataDir2

    $r = Invoke-RouterHttp 'GET' $port2 '/v1/models' 'local'
    $j = Convert-JsonOrNull $r.Body
    Check 'legacy_key_disabled_401' ($r.Status -eq 401 -and $j -and $j.erro -eq 'token-invalido') ("status=$($r.Status)")
    $r = Invoke-RouterHttp 'GET' $port2 '/v1/models' $token2
    Check 'token_works_without_legacy' ($r.Status -eq 200) ("status=$($r.Status)")

    try { Stop-Process -Id $proc2.Id -Force -ErrorAction SilentlyContinue } catch { }
} catch {
    Write-Host "[FAIL] execucao | $($_.Exception.Message)"
    $script:failures++
} finally {
    foreach ($p in $procs) {
        try { if ($p -and -not $p.HasExited) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue } } catch { }
    }
    Start-Sleep -Milliseconds 400
    try { Remove-Item $workRoot -Recurse -Force -ErrorAction SilentlyContinue } catch { }
}

if ($script:failures -eq 0) {
    Write-Host 'RESULT: PASS'
    exit 0
} else {
    Write-Host ("FAILURES: " + $script:failures)
    Write-Host 'RESULT: FAIL'
    exit 1
}
