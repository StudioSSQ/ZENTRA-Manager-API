# ZENTRA Manager API

English: Local AI provider router for OpenAI-compatible chat clients. Keeps an ordered chain of providers with automatic fallback and exposes a single local address (`http://127.0.0.1:8765/v1`) for any chat app that accepts base URL + key. The "API" name is used when the subject is this local endpoint - the program itself is ZENTRA API.

Português (Brasil): Gerenciador local de provedores de IA compatíveis com OpenAI. Mantém uma cadeia ordenada de provedores com fallback automático e expõe um único endereço local (`http://127.0.0.1:8765/v1`) para qualquer aplicativo de conversa que aceite base URL + chave.

---

## English

![Main screen](docs/screenshots/main.png)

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

![API / Integration tab](docs/screenshots/api-integration.png)

![Context limits - apply to all](docs/screenshots/limits.png)

![Specialty chains + orchestrator](docs/screenshots/chains.png)

![Diagnosis - 8 steps](docs/screenshots/diagnosis.png)

![Repair connection](docs/screenshots/autorepair.png)

### Privacy

- No telemetry, no automatic sending.
- Log disabled by default; when enabled, never records key, token or URL with credential.
- Reports and logs only leave the computer if you send them.

### License

GNU GPLv3 - see `LICENSE`.

---

## Português (Brasil)

![Tela principal](docs/screenshots/main.png)

### Badges

[![Versão](https://img.shields.io/badge/v1.0.0.8-latest-blue)](https://github.com/StudioSSQ/ZENTRA-Manager-API/releases)
[![Licença](https://img.shields.io/badge/licença-GPL-3.0-green)](LICENSE)
[![Linguagem](https://img.shields.io/badge/linguagem-C%23%20%7C%20PowerShell-orange)](https://github.com/StudioSSQ/ZENTRA-Manager-API)

### Seletor de idioma

[English](README.md) | **Português (Brasil)**

### O que faz

ZENTRA Manager é um roteador local que fica entre o seu aplicativo de conversa (OpenCode, Goose ou qualquer cliente compatível com OpenAI) e seus provedores de IA (Groq, Gemini, Kilo, NVIDIA, Cloudflare, OpenRouter, Fortytwo, etc.).

- **Cadeia ordenada de provedores de IA com fallback automático** — se um provedor falha, o roteador tenta o próximo
- **Teste de provedor individual e da cadeia inteira** — mostra provedor, HTTP e causa da falha
- **Catálogo de modelos por provedor**, com busca e tags de capacidade (imagem, áudio, vídeo, PDF, ferramentas)
- **Conecta qualquer aplicativo compatível com OpenAI** via launcher local — sem depender de um app específico
- **Termos de uso e licença GPLv3** antes de abrir, em português e inglês
- **Atualização do programa que preserva provedores, idioma, logs e chaves**
- **Logs desligados por padrão**; ativados só em Configurações → Diagnóstico, com envio manual
- **Cadeias por especialidade** (código, música, redação…) — crie rotas nomeadas e escolha pelo cliente de conversa
- **Modo orquestrador** — o roteador escolhe o provedor especializado no que o pedido precisa (imagem, ferramentas ou a cadeia nomeada)
- **Diagnóstico e Reparo de 8 etapas** — diagnostica porta, token, roteador, regenera credenciais e pode desfazer alterações
- **Chave de API mascarada que reaparece ao reabrir o provedor**, com opção "Mostrar chave"
- **Limites de contexto por modelo** — contexto/saída personalizáveis, aplicáveis a todos de uma vez
- **Ciclo de vida do roteador**: sobrevive ao fechamento do app, reinício automático via watchdog, opção bandeja, auto-start no Windows
- **Rotação de chaves** (backup em memória, não persistido)
- **GPLv3**

### Features

- Local-only (loopback + Bearer token + Origin/Host validation)
- Fallback automático de provedores em 429/5xx/timeout
- Endpoint OpenAI-compatível (`/v1/models`, `/v1/chat/completions`, streaming SSE, tool calling)
- Detecção multimodal (ignora provedores apenas-texto quando uma imagem é enviada)
- Integrações: detecta OpenCode / Goose, sincroniza configuração de provedores, suporta "view diff / sync / revert"
- Limites de contexto por modelo (opcional, escrito na config do cliente na sincronia)
- Ciclo de vida do roteador: sobrevive ao fechamento do app, reinício automático via watchdog (tarefa agendada + guardian), opção bandeja, auto-start no Windows
- Rotação de chaves (backup em memória, não persistido)
- GPLv3

### Requisitos

- Windows 10 ou 11 (x64)
- .NET Framework 4 (já presente no Windows)
- PowerShell 5.1

### Compilar

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1 -Test
```

O build gera `app\ZentraManagerAPI.exe` e `app\router\zentra-router.exe`, roda o autoteste em uma pasta isolada (`ZENTRA_HOME`) e falha se alguma verificação não passar. O resultado esperado é `RESULT: PASS`.

Para abrir depois do build: `build.ps1 -Run`.

### Onde ficam os dados

Fora da pasta do programa, em `%LOCALAPPDATA%\ZENTRA Manager API`:

| Caminho | Conteúdo |
|---------|----------|
| `settings.json` | Idioma, porta, logs, termos aceitos |
| `data\providers.json` | Cadeia de provedores e aliases |
| `data\logs` | Logs opcionais (só com diagnóstico ativado) |
| `data\state` | Estado do roteador |

A variável `ZENTRA_HOME` redireciona tudo para outra pasta — usada pelos testes e por quem quiser levar a configuração em pendrive.

O `providers.json` não é versionado. O app cria a configuração em `%LOCALAPPDATA%\ZENTRA Manager API\data` na primeira execução. Para consultar o formato completo da cadeia (com `base_url` e `key_source`), use o template `runtime\router\providers.example.json`: ele contém apenas nomes de variáveis de ambiente (`env:GROQ_API_KEY`, `env:NVIDIA_API_KEY`, etc.) ou `kilo`, nunca chaves reais.

### Como conectar o OpenCode (ou outro cliente OpenAI-compatível)

1. Abra o ZENTRA Manager API → Configurações → aba **API / Integração**.
2. Copie a URL base (`http://127.0.0.1:8765/v1`) e a chave de API.
3. No OpenCode, escolha o provider **ZENTRA Manager** e cole a chave no campo indicado.
4. (Opcional) Se `allow_legacy_key` estiver ativo no `providers.json`, a chave `local` também funciona.

O roteador exige `Authorization: Bearer <token>` em todas as rotas (inclusive `/v1/models`, `/v1/chat/completions` e `/admin/reset`) e só aceita `Host: 127.0.0.1:<porta>`. Pedidos de navegador (com `Origin` ou `Sec-Fetch-Site`) são recusados com 403. Sem token, `GET /health`, `/` e `/status` devolvem apenas o mínimo (`ok`, `engine`, `porta`); o detalhe da cadeia exige o token.

O token fica em `%LOCALAPPDATA%\ZENTRA Manager API\data\state\router-token.txt`. O app agora exibe e copia esse token na aba **API / Integração**; não é preciso abrir terminal nem editar arquivos.

### Privacidade

- Nenhuma telemetria, nenhum envio automático.
- Log desligado por padrão; quando ligado, nunca grava chave, token ou URL com credencial.
- Relatórios e logs só saem do computador se você mandar.

### Licença

GNU GPLv3 — veja `LICENSE`. Créditos: **Studio SSQ**.