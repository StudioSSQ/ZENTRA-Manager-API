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

function Get-ChainOrder($cfg, [string]$alias) {
    $ids = @($cfg.chain | ForEach-Object { $_.id })
    $start = 0
    if ($alias -and ($ids -contains $alias)) { $start = [array]::IndexOf($ids, $alias) }
    $order = New-Object System.Collections.ArrayList
    for ($i = 0; $i -lt $ids.Count; $i++) {
        [void]$order.Add($cfg.chain[($start + $i) % $ids.Count])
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
