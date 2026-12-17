# router-worker.ps1 - atende UMA requisicao de chat. Executado dentro de um runspace
# do pool criado por router.ps1 (varios em paralelo).
param(
    $ctx,
    [string]$ConfigPath,
    [string]$StatePath,
    [string]$LogPath,
    [int]$Port,
    [string]$CommonPath,
    [bool]$EnableLogging = $false
)

$ErrorActionPreference = 'Stop'

# log de emergencia: funciona mesmo se o arquivo comum nao carregar
function Write-EmergencyLog([string]$msg) {
    if (-not $EnableLogging) { return }
    try {
        [System.IO.File]::AppendAllText($LogPath, ("{0} EMERGENCIA {1}`r`n" -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'), $msg), (New-Object System.Text.UTF8Encoding($false)))
    } catch { }
}

try {
    if (-not $CommonPath) { $CommonPath = Join-Path (Split-Path -Parent $ConfigPath) 'router-common.ps1' }
    . $CommonPath
    $script:RouterLoggingEnabled = $EnableLogging
} catch {
    Write-EmergencyLog "falha ao carregar router-common.ps1: $($_.Exception.Message)"
    throw
}

function Invoke-Upstream($prov, [byte[]]$bytes, [bool]$stream, [int]$timeoutMs) {
    $url = Resolve-Url $prov.base_url
    $key = Get-ApiKey $prov.key_source
    $req = [System.Net.HttpWebRequest]::Create($url)
    $req.Method = 'POST'
    $req.ContentType = 'application/json'
    $req.Accept = if ($stream) { 'text/event-stream' } else { 'application/json' }
    if ($key) { $req.Headers.Add('Authorization', "Bearer $key") }
    if ($prov.id -eq 'openrouter') {
        $req.Headers.Add('HTTP-Referer', 'https://zentra.local')
        $req.Headers.Add('X-Title', 'EcoMatriz')
    }
    $req.Proxy = $null
    $req.Timeout = $timeoutMs
    $req.ReadWriteTimeout = $timeoutMs
    $req.ServicePoint.Expect100Continue = $false
    $req.UserAgent = 'ZENTRA-Router/2.0'
    $s = $req.GetRequestStream()
    $s.Write($bytes, 0, $bytes.Length)
    $s.Close()
    return $req.GetResponse()
}

try {
    $cfg = Get-RouterConfig $ConfigPath
    $timeoutMs = if ($cfg.request_timeout_seconds) { [int]$cfg.request_timeout_seconds * 1000 } else { 180000 }

    $body = Read-RequestBody $ctx
    $alias = Split-ModelFromBody $body
    # Cliente pode mandar "zentra/code"; a parte depois do provedor e' o alias.
    if ($alias -match '^zentra/(.+)$') { $alias = $Matches[1] }
    $stream = $body -match '"stream"\s*:\s*true'

    $faltas = New-Object System.Collections.ArrayList
    $swAll = [Diagnostics.Stopwatch]::StartNew()
    $caps = Get-RequestCapabilities $body
    $isMultimodal = $caps.images
    $capStore = Read-CapabilitiesStore (Join-Path (Split-Path -Parent $ConfigPath) 'capabilities.json')
    $required = @($caps.required)
    $order = @(Get-ChainOrder $cfg $alias $body $capStore)
    if ($required.Count -gt 0) {
        # Filtro defensivo: nunca manda imagem/audio/video/PDF para provedor incompativel.
        $order = @($order | Where-Object { Test-ProviderCapabilities $_ $required $capStore })
        if ($order.Count -eq 0) {
            $labelMap = @{ images = 'imagem'; audio = 'audio'; video = 'video'; pdf = 'PDF' }
            $labels = @($required | ForEach-Object { $labelMap[[string]$_] })
            $falta = ($labels -join ', ')
            Write-RouterLog $LogPath ("MULTIMODAL alias={0} :: nenhum provedor suporta {1}" -f $alias, $falta)
            Write-JsonToContext $ctx 400 @{ error = @{ message = "Roteador: nenhum provedor da cadeia suporta $falta"; type = 'multimodal_no_provider' } }
            return
        }
        $ordemIds = (@($order) | ForEach-Object { [string]$_.id }) -join '>'
        Write-RouterLog $LogPath ("MULTIMODAL alias={0} :: {1} provedores suportam {2} ordem={3}" -f $alias, $order.Count, ($required -join ','), $ordemIds)
    }
    $ordemIds = (@($order) | ForEach-Object { [string]$_.id }) -join '>'
    Write-RouterLog $LogPath ("REQ alias={0} stream={1} imagem={2} audio={3} video={4} pdf={5} ferramentas={6} bytes={7} ordem={8}" -f $alias, $stream, $isMultimodal, $caps.audio, $caps.video, $caps.pdf, $caps.tools, $body.Length, $ordemIds)
    if (Test-OrchestratorEnabled $cfg) {
        Write-RouterLog $LogPath ("ORQUESTRADOR alias={0} imagem={1} ferramentas={2} ordem={3}" -f $alias, $isMultimodal, $caps.tools, $ordemIds)
    }

    # 1a passada: so provedores fora de cooldown. Se todos estiverem em cooldown,
    # tenta a cadeia inteira (melhor tentar do que falhar de imediato).
    $state = Read-RouterState $StatePath
    $tentativas = @($order | Where-Object { -not (Test-RouterCooldown $state $_.id) })
    if ($tentativas.Count -eq 0) {
        $tentativas = $order
        Write-RouterLog $LogPath "TODOS em cooldown; tentando a cadeia completa (alias=$alias)"
    }

    foreach ($prov in $tentativas) {
        $sw = [Diagnostics.Stopwatch]::StartNew()
        $novoBody = Rewrite-Model $body $prov.model
        $bytes = [System.Text.Encoding]::UTF8.GetBytes($novoBody)
        try {
            $resp = Invoke-Upstream $prov $bytes $stream $timeoutMs
            $code = [int]$resp.StatusCode

            if ($code -ge 200 -and $code -lt 300) {
                $ctx.Response.StatusCode = $code
                $ctx.Response.ContentType = $resp.ContentType
                $ctx.Response.Headers.Add('Cache-Control', 'no-cache')
                $ctx.Response.SendChunked = $true
                $rs = $resp.GetResponseStream()
                $buf = New-Object byte[] 16384
                while (($n = $rs.Read($buf, 0, $buf.Length)) -gt 0) {
                    $ctx.Response.OutputStream.Write($buf, 0, $n)
                    $ctx.Response.OutputStream.Flush()
                }
                $ctx.Response.Close()
                $resp.Close()
                $sw.Stop()
                Set-RouterCooldown $StatePath $prov.id 0 '' | Out-Null
                Write-RouterLog $LogPath ("OK    alias={0} prov={1} modelo={2} duracao={3}ms total={4}ms" -f $alias, $prov.id, $prov.model, $sw.ElapsedMilliseconds, $swAll.ElapsedMilliseconds)
                return
            }
            $resp.Close()
            [void]$faltas.Add("$($prov.id):HTTP$code")
        } catch [System.Net.WebException] {
            $sw.Stop()
            $wa = $_.Exception
            $code = 0
            $errBody = ''
            $kind = 'network'
            if ($wa.Status -eq [System.Net.WebExceptionStatus]::Timeout) { $kind = 'timeout' }
            if ($wa.Response) {
                $code = [int]$wa.Response.StatusCode
                $kind = 'http'
                try {
                    $sr = New-Object System.IO.StreamReader($wa.Response.GetResponseStream())
                    $errBody = $sr.ReadToEnd()
                    $sr.Close()
                } catch { }
                $wa.Response.Close()
            }
            $secs = Get-CooldownSeconds $cfg $code $kind
            $total = Set-RouterCooldown $StatePath $prov.id $secs ("$kind/$code") -Falhou
            $motivo = if ($errBody) { ($errBody -replace '\s+', ' ') } else { $wa.Message }
            if ($motivo.Length -gt 180) { $motivo = $motivo.Substring(0, 180) }
            [void]$faltas.Add("$($prov.id):$kind/$code")
            Write-RouterLog $LogPath ("FALHA prov={0} kind={1} code={2} cooldown={3}s {4}ms :: {5}" -f $prov.id, $kind, $code, $total, $sw.ElapsedMilliseconds, $motivo)
        } catch {
            $sw.Stop()
            $total = Set-RouterCooldown $StatePath $prov.id 120 'exception' -Falhou
            [void]$faltas.Add("$($prov.id):exception")
            Write-RouterLog $LogPath ("EXCECAO prov={0} {1}ms cooldown={2}s :: {3}" -f $prov.id, $sw.ElapsedMilliseconds, $total, $_.Exception.Message)
        }
    }

    $detalhe = ($faltas -join ', ')
    Write-RouterLog $LogPath ("ESGOTADO alias={0} :: {1}" -f $alias, $detalhe)
    Write-JsonToContext $ctx 503 @{ error = @{ message = "Roteador: nenhum provedor respondeu. Tentativas: $detalhe"; type = 'router_exhausted' } }
} catch {
    Write-EmergencyLog ("ERRO no trabalhador: {0} | {1}" -f $_.Exception.Message, $_.ScriptStackTrace)
    try {
        if (Get-Command Write-RouterLog -ErrorAction SilentlyContinue) { Write-RouterLog $LogPath ("ERRO no trabalhador: {0}" -f $_.Exception.Message) }
        Write-JsonToContext $ctx 500 @{ error = @{ message = $_.Exception.Message; type = 'router_error' } }
    } catch { }
}
