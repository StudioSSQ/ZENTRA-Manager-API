# Teste das cadeias nomeadas e do filtro multimodal do roteador.
# Usa SEMPRE porta livre, upstream morto (127.0.0.1 na porta reservada) e
# pasta de dados temporaria; nunca a 8765 nem os dados reais.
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

function Get-FreePort([int[]]$avoid) {
    for ($try = 0; $try -lt 20; $try++) {
        $l = New-Object System.Net.Sockets.TcpListener([System.Net.IPAddress]::Loopback, 0)
        $l.Start()
        $p = [int]$l.LocalEndpoint.Port
        $l.Stop()
        if ($p -ne 8765 -and ($avoid -notcontains $p)) { return $p }
    }
    throw "nao foi possivel reservar porta livre"
}

$port = Get-FreePort @()
$dead = Get-FreePort @($port)
$dataDir = Join-Path $root ("tests\artifacts\chains-" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force (Join-Path $dataDir 'data') | Out-Null
$config = Join-Path $dataDir 'data\providers.json'
$log = Join-Path $dataDir ("logs\router-" + $port + ".log")

# Upstream "morto": connection refused imediato, sem rede e sem depender de servico externo.
$deadUrl = "http://127.0.0.1:$dead/v1/chat/completions"
$cfg = @{
    port = $port
    chain = @(
        @{ id = 'groq';   base_url = $deadUrl; model = 'm-groq';   key_source = 'env:ZENTRA_CHAIN_TEST_KEY'; supports_images = $false }
        @{ id = 'gemini'; base_url = $deadUrl; model = 'm-gemini'; key_source = 'env:ZENTRA_CHAIN_TEST_KEY'; supports_images = $true  }
        @{ id = 'kilo';   base_url = $deadUrl; model = 'm-kilo';   key_source = 'env:ZENTRA_CHAIN_TEST_KEY'; supports_images = $false }
    )
    chains = @{
        music = @('gemini')
        code  = @('groq', 'kilo')
    }
    allow_legacy_key = $false
    cooldown_seconds = @{ '429' = 300; '401' = 3600; '5xx' = 120; timeout = 120; network = 120 }
    request_timeout_seconds = 30
}
[System.IO.File]::WriteAllText($config, ($cfg | ConvertTo-Json -Depth 8), (New-Object System.Text.UTF8Encoding($false)))

$routerArgs = @(
    '-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-WindowStyle', 'Hidden',
    '-File', "`"$RouterScript`"", '-Port', "$port", '-ConfigPath', "`"$config`"",
    '-DataDir', "`"$dataDir`"", '-WatchPid', '0', '-IdleMinutes', '0', '-EnableLogging'
)
$proc = Start-Process powershell.exe -PassThru -WindowStyle Hidden -ArgumentList $routerArgs
try {
    $up = $false
    for ($i = 0; $i -lt 80; $i++) {
        try {
            $r = Invoke-WebRequest -Uri "http://127.0.0.1:$port/health" -UseBasicParsing -TimeoutSec 1
            if ($r.StatusCode -eq 200) { $up = $true; break }
        } catch { }
        Start-Sleep -Milliseconds 250
    }
    if (-not $up) { throw "roteador nao subiu na porta $port" }
    $token = ([System.IO.File]::ReadAllText((Join-Path $dataDir 'state\router-token.txt'))).Trim()
    $headers = @{ Authorization = "Bearer $token" }

    function Send-Chat([string]$bodyJson) {
        $bytes = [System.Text.Encoding]::UTF8.GetBytes($bodyJson)
        $req = [System.Net.HttpWebRequest]::Create("http://127.0.0.1:$port/v1/chat/completions")
        $req.Method = 'POST'
        $req.ContentType = 'application/json'
        $req.Headers.Add('Authorization', "Bearer $token")
        $req.Proxy = $null
        $req.Timeout = 20000
        $req.ReadWriteTimeout = 20000
        try {
            $s = $req.GetRequestStream(); $s.Write($bytes, 0, $bytes.Length); $s.Close()
            $resp = $req.GetResponse()
            $code = [int]$resp.StatusCode
            $sr = New-Object System.IO.StreamReader($resp.GetResponseStream())
            $text = $sr.ReadToEnd(); $sr.Close(); $resp.Close()
            return @{ Status = $code; Body = $text }
        } catch [System.Net.WebException] {
            $wa = $_.Exception
            if ($wa.Response) {
                $code = [int]$wa.Response.StatusCode
                $sr = New-Object System.IO.StreamReader($wa.Response.GetResponseStream())
                $text = $sr.ReadToEnd(); $sr.Close(); $wa.Response.Close()
                return @{ Status = $code; Body = $text }
            }
            return @{ Status = 0; Body = $wa.Message }
        }
    }

    function Get-HttpCode([hashtable]$res) {
        $m = [regex]::Match([string]$res.Body, 'Tentativas:\s*([^"]*)')
        if ($m.Success) { return $m.Groups[1].Value }
        return [string]$res.Body
    }

    # 1) alias "code" -> somente groq e kilo, nesta ordem.
    $r1 = Send-Chat '{"model":"code","messages":[{"role":"user","content":"oi"}]}'
    $t1 = Get-HttpCode $r1
    Check "chain_code_uses_groq_then_kilo" ($r1.Status -eq 503 -and $t1 -match '^groq:' -and $t1 -match ', kilo:' -and $t1 -notmatch 'gemini') ("status=" + $r1.Status + " tentativas=" + $t1)

    # 2) alias "music" -> somente gemini.
    $r2 = Send-Chat '{"model":"music","messages":[{"role":"user","content":"letra"}]}'
    $t2 = Get-HttpCode $r2
    Check "chain_music_uses_only_gemini" ($r2.Status -eq 503 -and $t2 -match '^gemini:' -and $t2 -notmatch 'groq' -and $t2 -notmatch 'kilo') ("status=" + $r2.Status + " tentativas=" + $t2)

    # 3) alias "zentra/music" (prefixo do cliente) tambem resolve para a cadeia.
    $r3 = Send-Chat '{"model":"zentra/music","messages":[{"role":"user","content":"refrao"}]}'
    $t3 = Get-HttpCode $r3
    Check "chain_prefixed_alias" ($r3.Status -eq 503 -and $t3 -match '^gemini:') ("status=" + $r3.Status + " tentativas=" + $t3)

    # 4) auto com imagem -> filtro multimodal deixa so o provedor com supports_images=true.
    $imgBody = '{"model":"auto","messages":[{"role":"user","content":[{"type":"text","text":"veja"},{"type":"image_url","image_url":{"url":"data:image/png;base64,AAAA"}}]}]}'
    $r4 = Send-Chat $imgBody
    $t4 = Get-HttpCode $r4
    Check "multimodal_filters_to_vision_provider" ($r4.Status -eq 503 -and $t4 -match '^gemini:' -and $t4 -notmatch 'groq' -and $t4 -notmatch 'kilo') ("status=" + $r4.Status + " tentativas=" + $t4)

    # 5) cadeia nomeada sem provedor de imagem, mas cadeia principal com visao:
    #    mesmo com o orquestrador desligado, escolhe o provedor compativel.
    $imgCode = '{"model":"code","messages":[{"role":"user","content":[{"type":"image_url","image_url":{"url":"data:image/png;base64,AAAA"}}]}]}'
    $r5 = Send-Chat $imgCode
    $t5 = Get-HttpCode $r5
    Check "multimodal_chain_falls_back_to_compatible_even_orchestrator_off" ($r5.Status -eq 503 -and $t5 -match '^gemini:' -and $t5 -notmatch 'groq' -and $t5 -notmatch 'kilo') ("status=" + $r5.Status + " tentativas=" + $t5)

    # 5b) nenhum provedor da cadeia inteira aceita imagem -> 400 multimodal_no_provider.
    $savedImages = @{}
    foreach ($p in $cfg.chain) { $savedImages[$p.id] = $p.supports_images; $p.supports_images = $false }
    [System.IO.File]::WriteAllText($config, ($cfg | ConvertTo-Json -Depth 8), (New-Object System.Text.UTF8Encoding($false)))
    $r5b = Send-Chat $imgBody
    Check "multimodal_without_any_vision_provider_400" ($r5b.Status -eq 400 -and $r5b.Body -match 'multimodal_no_provider') ("status=" + $r5b.Status + " body=" + $r5b.Body.Substring(0, [Math]::Min(160, $r5b.Body.Length)))
    foreach ($p in $cfg.chain) { $p.supports_images = $savedImages[$p.id] }
    [System.IO.File]::WriteAllText($config, ($cfg | ConvertTo-Json -Depth 8), (New-Object System.Text.UTF8Encoding($false)))

    # 5c) capabilities.json por modelo prevalece sobre supports_* do provedor.
    $capFile = Join-Path $dataDir 'data\capabilities.json'
    [System.IO.File]::WriteAllText($capFile, '{"models":{"m-groq":{"images":true,"audio":false,"video":false,"pdf":false,"tools":false}}}', (New-Object System.Text.UTF8Encoding($false)))
    $r5c = Send-Chat $imgBody
    $t5c = Get-HttpCode $r5c
    Check "capabilities_store_overrides_provider_flags" ($r5c.Status -eq 503 -and $t5c -match '^groq:' -and $t5c -match 'gemini:') ("status=" + $r5c.Status + " tentativas=" + $t5c)
    Remove-Item $capFile -Force -ErrorAction SilentlyContinue

    # 6) o log registra o alias usado, sem vazar o token.
    $logText = if (Test-Path $log) { [System.IO.File]::ReadAllText($log) } else { '' }
    Check "log_records_aliases" ($logText -match 'alias=code' -and $logText -match 'alias=music') "log sem alias esperado"
    Check "log_no_token" (-not $logText.Contains($token)) "token apareceu no log"

    # 7) /v1/models tambem entra no log e o chat registra o recebimento.
    try {
        $mr = Invoke-WebRequest -Uri "http://127.0.0.1:$port/v1/models" -UseBasicParsing -Headers $headers -TimeoutSec 5
        $modelsBody = [string]$mr.Content
    } catch { $modelsBody = '' }
    Check "models_endpoint_lists_chain" ($modelsBody -match '"auto"' -and $modelsBody -match '"groq"') "lista de modelos veio vazia"
    Start-Sleep -Milliseconds 200
    $logText2 = if (Test-Path $log) { [System.IO.File]::ReadAllText($log) } else { '' }
    Check "log_records_models_and_chat" ($logText2 -match 'MODELOS rota=/v1/models' -and $logText2 -match 'CHAT recebido' -and $logText2 -match 'REQ alias=code') "log nao registrou /v1/models ou o recebimento do chat"

    # 7b) Audio, video e PDF tambem filtram provedor compativel (orquestrador desligado).
    foreach ($p in $cfg.chain) { if ($p.id -eq 'gemini') { $p.supports_audio = $true; $p.supports_video = $true; $p.supports_pdf = $true } }
    [System.IO.File]::WriteAllText($config, ($cfg | ConvertTo-Json -Depth 8), (New-Object System.Text.UTF8Encoding($false)))
    $audioBody = '{"model":"code","messages":[{"role":"user","content":[{"type":"input_audio","input_audio":{"data":"AAAA","format":"wav"}}]}]}'
    $videoBody = '{"model":"code","messages":[{"role":"user","content":[{"type":"video_url","video_url":{"url":"data:video/mp4;base64,AAAA"}}]}]}'
    $pdfBody = '{"model":"code","messages":[{"role":"user","content":[{"type":"file","file":{"filename":"a.pdf","file_data":"data:application/pdf;base64,AAAA"}}]}]}'
    $rAudio = Send-Chat $audioBody; $tAudio = Get-HttpCode $rAudio
    $rVideo = Send-Chat $videoBody; $tVideo = Get-HttpCode $rVideo
    $rPdf = Send-Chat $pdfBody; $tPdf = Get-HttpCode $rPdf
    Check "modality_audio_filters_compatible" ($rAudio.Status -eq 503 -and $tAudio -match '^gemini:' -and $tAudio -notmatch 'groq' -and $tAudio -notmatch 'kilo') ("status=" + $rAudio.Status + " tentativas=" + $tAudio)
    Check "modality_video_filters_compatible" ($rVideo.Status -eq 503 -and $tVideo -match '^gemini:' -and $tVideo -notmatch 'groq' -and $tVideo -notmatch 'kilo') ("status=" + $rVideo.Status + " tentativas=" + $tVideo)
    Check "modality_pdf_filters_compatible" ($rPdf.Status -eq 503 -and $tPdf -match '^gemini:' -and $tPdf -notmatch 'groq' -and $tPdf -notmatch 'kilo') ("status=" + $rPdf.Status + " tentativas=" + $tPdf)

    # 8) Modo orquestrador ligado: cadeia nomeada que esgota cai para outro
    #    provedor que sirva (texto), imagem troca para especialista com visao e
    #    ferramentas priorizam provedor com supports_tools.
    $cfg.orchestrator_enabled = $true
    foreach ($p in $cfg.chain) {
        $p.supports_audio = $false; $p.supports_video = $false; $p.supports_pdf = $false
        if ($p.id -eq 'kilo') { $p.supports_tools = $true }
    }
    [System.IO.File]::WriteAllText($config, ($cfg | ConvertTo-Json -Depth 8), (New-Object System.Text.UTF8Encoding($false)))

    $r7 = Send-Chat '{"model":"code","messages":[{"role":"user","content":"oi"}]}'
    $t7 = Get-HttpCode $r7
    Check "orchestrator_named_chain_fallback" ($r7.Status -eq 503 -and $t7 -match '^groq:' -and $t7 -match 'kilo:' -and $t7 -match 'gemini:') ("status=" + $r7.Status + " tentativas=" + $t7)

    $r8 = Send-Chat $imgCode
    $t8 = Get-HttpCode $r8
    Check "orchestrator_image_switches_to_specialist" ($r8.Status -eq 503 -and $t8 -match '^gemini:' -and $t8 -notmatch 'groq' -and $t8 -notmatch 'kilo') ("status=" + $r8.Status + " tentativas=" + $t8)

    $toolsBody = '{"model":"code","tools":[{"type":"function","function":{"name":"x"}}],"messages":[{"role":"user","content":"oi"}]}'
    $r9 = Send-Chat $toolsBody
    $t9 = Get-HttpCode $r9
    Check "orchestrator_tools_specialist_first" ($r9.Status -eq 503 -and $t9 -match '^kilo:' -and $t9 -match 'groq:' -and $t9 -match 'gemini:') ("status=" + $r9.Status + " tentativas=" + $t9)

    $logText3 = if (Test-Path $log) { [System.IO.File]::ReadAllText($log) } else { '' }
    Check "log_records_orchestrator" ($logText3 -match 'ORQUESTRADOR alias=code' -and $logText3 -match 'imagem=True') "log nao registrou decisao do orquestrador"
    Check "log_no_token_after_orchestrator" (-not $logText3.Contains($token)) "token apareceu no log"

    # 9) Modo orquestrador desligado de novo: volta ao comportamento estrito.
    $cfg.orchestrator_enabled = $false
    [System.IO.File]::WriteAllText($config, ($cfg | ConvertTo-Json -Depth 8), (New-Object System.Text.UTF8Encoding($false)))
    $r10 = Send-Chat '{"model":"code","messages":[{"role":"user","content":"oi"}]}'
    $t10 = Get-HttpCode $r10
    Check "orchestrator_off_keeps_strict_chain" ($r10.Status -eq 503 -and $t10 -match '^groq:' -and $t10 -match 'kilo:' -and $t10 -notmatch 'gemini') ("status=" + $r10.Status + " tentativas=" + $t10)
}
finally {
    try { if ($proc -and -not $proc.HasExited) { Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue } } catch { }
    Start-Sleep -Milliseconds 300
    try { Remove-Item $dataDir -Recurse -Force -ErrorAction SilentlyContinue } catch { }
}

if ($script:failures -gt 0) {
    Write-Host ("RESULT: FAIL (" + $script:failures + ")")
    exit 1
}
Write-Host "RESULT: PASS"
exit 0
