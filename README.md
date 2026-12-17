# ZENTRA Manager API

**English**: Local AI provider router for OpenAI-compatible chat clients. Keeps an ordered chain of providers with automatic fallback and exposes a single local address (`http://127.0.0.1:8765/v1`) for any chat app that accepts base URL + key. The "API" name is used when the subject is this local endpoint - the program itself is ZENTRA Manager.

**Português (Brasil)**: Gerenciador local de provedores de IA compatíveis com OpenAI. Mantém uma cadeia ordenada de provedores com fallback automático e expõe um único endereço local (`http://127.0.0.1:8765/v1`) para qualquer aplicativo de conversa que aceite base URL + chave.

---

## English

![ZENTRA Manager API - Main screen with provider chain and status](docs/screenshots/main.png)

### Badges

[![Version](https://img.shields.io/badge/v1.0.0.8-latest-blue)](https://github.com/StudioSSQ/ZENTRA-Manager-API/releases)
[![License](https://img.shields.io/badge/license-GPL-3.0-green)](LICENSE)
[![Language](https://img.shields.io/badge/language-C%23%20%7C%20PowerShell-orange)](https://github.com/StudioSSQ/ZENTRA-Manager-API)

### Language selector

**English** | [Português (Brasil)](README.pt-BR.md)

### What it does

ZENTRA Manager is a local router that sits between your chat application (OpenCode, Goose, or any OpenAI-compatible client) and your AI providers (Groq, Gemini, Kilo, NVIDIA, Cloudflare, OpenRouter, Fortytwo, etc.).

- **Ordered chain of AI providers with automatic failover** — if one provider fails, the router tries the next one
- **Test individual providers and the full chain** — shows provider, HTTP status and cause of failure
- **Catalog of models per provider**, with search and capability tags (image, audio, video, PDF, tools)
- **Connects any OpenAI-compatible app** via a local launcher — no dependence on a specific app
- **Terms of use and GPLv3 license** before opening, in Portuguese and English
- **Program update that preserves providers, language, logs and keys**
- **Logs disabled by default**; activated only in Settings → Diagnosis, with manual sending
- **Specialty chains** (code, music, writing…) — create named routes and choose them from your chat client
- **Orchestrator mode** — router picks the provider specialized in what your request needs (image, tools, or the named chain)
- **8-step Diagnosis and Repair** — diagnoses port, token, router, regenerates credentials, and can undo changes
- **Masked API key that reappears when reopening a provider**, with optional "Show key"
- **Context limits per model** — customizable context/output tokens, applicable to all models at once
- **Router lifecycle**: survives app close, auto-restart via watchdog, tray option, auto-start on Windows
- **Key rotation** (in-memory backup, not persisted)
- **GPLv3**

### Features

- Local-only (loopback + Bearer token + Origin/Host validation)
- Automatic provider fallback on 429/5xx/timeout
- OpenAI-compatible endpoint (`/v1/models`, `/v1/chat/completions`, streaming SSE, tool calling)
- Multimodal detection (skips text-only providers when an image is sent)
- Integrations: detects OpenCode / Goose, syncs provider config, supports "view diff / sync / revert"
- Per-model context limits (optional, written to client config on sync)
- Router lifecycle: survives app close, auto-restart via watchdog (scheduled task + guardian), tray option, auto-start on Windows
- Key rotation (in-memory backup, not persisted)
- GPLv3

### Requirements

- Windows 10 or 11 (x64)
- .NET Framework 4 (pre-installed on Windows)
- PowerShell 5.1

### Build

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1 -Test
```

The build generates `app\ZentraManagerAPI.exe` and `app\router\zentra-router.exe`, runs the autotest in an isolated folder (`ZENTRA_HOME`) and fails if any check does not pass. Expected result is `RESULT: PASS`.

To open after build: `build.ps1 -Run`.

### Data location

Outside the program folder, in `%LOCALAPPDATA%\ZENTRA Manager API`:

| Path | Content |
|------|---------|
| `settings.json` | Language, port, logs, terms accepted |
| `data\providers.json` | Provider chain and aliases |
| `data\logs` | Optional logs (only with diagnosis enabled) |
| `data\state` | Router state |

The `ZENTRA_HOME` variable redirects everything to another folder - used by tests and by anyone who wants to carry the configuration in a pendrive.

The `providers.json` is not versioned. The app creates the configuration in `%LOCALAPPDATA%\ZENTRA Manager API\data` on first run. To check the full chain format (with `base_url` and `key_source`), use the template `runtime\router\providers.example.json`: it contains only environment variable names (`env:GROQ_API_KEY`, `env:NVIDIA_API_KEY`, etc.) or `kilo`, never real keys.

### How to connect OpenCode (or another OpenAI-compatible client)

1. Open ZENTRA Manager API → Settings → **API / Integration** tab.
2. Copy the base URL (`http://127.0.0.1:8765/v1`) and the API key.
3. In OpenCode, choose the **ZENTRA Manager** provider and paste the key in the indicated field.
4. (Optional) If `allow_legacy_key` is active in `providers.json`, the `local` key also works.

The router requires `Authorization: Bearer <token>` on all routes (including `/v1/models`, `/v1/chat/completions` and `/admin/reset`) and only accepts `Host: 127.0.0.1:<porta>`. Requests from browsers (with `Origin` or `Sec-Fetch-Site`) are rejected with 403. Without token, `GET /health`, `/` and `/status` return only the minimum (`ok`, `engine`, `porta`); chain details require a token.

The token is in `%LOCALAPPDATA%\ZENTRA Manager API\data\state\router-token.txt`. The app now displays and copies this token in the **API / Integration** tab; no need to open terminal or edit files.

### Screenshots

- **Main screen** — provider chain with status and capabilities
- **API / Integration** — local endpoint, API key, connected apps (OpenCode / Goose), context limits
- **Context limits** — per-model context/output tokens, apply to all at once
- **Specialty chains** — named routes (code, music, writing…) + orchestrator mode
- **Diagnosis & Repair** — 8-step diagnosis and one-click repair

### Privacy

- No telemetry, no automatic sending.
- Log disabled by default; when enabled, never records key, token or URL with credential.
- Reports and logs only leave the computer if you send them.

### License

GNU GPLv3 - see `LICENSE`. Additional Section 7 term: keep the credits, indicate modifications and obtain authorization for commercial use.

Full terms in `src\terms\terms.pt.txt` and `src\terms\terms.en.txt`.