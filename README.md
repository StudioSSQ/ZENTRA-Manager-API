# ZENTRA Manager

Gerenciador local de provedores de IA compatíveis com OpenAI. Ele mantém uma cadeia ordenada de provedores com fallback automático e expõe **um único endereço local** (`http://127.0.0.1:8765/v1`) para qualquer aplicativo de conversa que aceite base URL + chave. O nome "API" é usado quando o assunto é esse endpoint local — o programa em si é o ZENTRA Manager.

Versão própria: **1.0.0.4** — o projeto é independente do ZENTRA Browser. Baixe o binário na página de [Releases](https://github.com/StudioSSQ/ZENTRA-Manager-API/releases).

## O que faz

- Cadastro, edição, reordenação e ativação/desativação de provedores.
- Teste de um provedor e teste da cadeia inteira, mostrando provedor, HTTP e causa da falha.
- Catálogo de modelos por provedor, com busca.
- Conexão com qualquer app compatível com OpenAI através de um launcher local (sem depender de um app específico).
- Termos de uso e licença GPLv3 antes de abrir, em português e inglês.
- Atualização do programa que preserva provedores, idioma, logs e chaves.
- Logs **desligados por padrão**, ativados só em Configurações → Diagnóstico, com envio manual.
- **Reparar conexão:** verifica roteador, porta, token, provedores e cliente de conversa, explica o que encontrou e corrige com confirmação o que for seguro (iniciar o roteador, trocar para uma porta livre, gerar token novo, ressincronizar o cliente e manter o roteador sempre no ar).

## Requisitos

- Windows 10 ou 11 (x64).
- .NET Framework 4 (já presente no Windows).
- PowerShell 5.1.

## Compilar

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1 -Test
```

O build gera `app\ZentraManagerAPI.exe` e `app\router\zentra-router.exe`, roda o autoteste em uma pasta isolada (`ZENTRA_HOME`) e falha se qualquer verificação não passar. O resultado esperado é `RESULT: PASS`.

Para abrir depois do build: `build.ps1 -Run`.

## Onde ficam os dados

Fora da pasta do programa, em `%LOCALAPPDATA%\ZENTRA Manager API`:

| Caminho | Conteúdo |
|---|---|
| `settings.json` | idioma, porta, logs, termos aceitos |
| `data\providers.json` | cadeia de provedores e aliases |
| `data\logs` | logs opcionais (só com diagnóstico ativado) |
| `data\state` | estado do roteador |

A variável `ZENTRA_HOME` redireciona tudo para outra pasta — usada pelos testes e por quem quiser levar a configuração em pendrive.

O `providers.json` não é versionado. O app cria a configuração em `%LOCALAPPDATA%\ZENTRA Manager API\data` na primeira execução. Para consultar o formato completo da cadeia (com `base_url` e `key_source`), use o template `runtime\router\providers.example.json`: ele contém apenas nomes de variáveis de ambiente (`env:GROQ_API_KEY`, `env:NVIDIA_API_KEY`, etc.) ou `kilo`, nunca chaves reais.

## Como conectar o OpenCode (ou outro cliente OpenAI-compatible)

1. Abra o ZENTRA Manager API → Configurações → aba **API / Integração**.
2. Copie a URL base (`http://127.0.0.1:8765/v1`) e a chave de API.
3. No OpenCode, escolha o provider **ZENTRA Manager** e cole a chave no campo indicado.
4. (Opcional) Se `allow_legacy_key` estiver ativo no `providers.json`, a chave `local` também funciona.

O roteador exige `Authorization: Bearer <token>` em todas as rotas (inclusive `/v1/models`, `/v1/chat/completions` e `/admin/reset`) e só aceita `Host: 127.0.0.1:<porta>`. Pedidos de navegador (com `Origin` ou `Sec-Fetch-Site`) são recusados com 403. Sem token, `GET /health`, `/` e `/status` devolvem apenas o mínimo (`ok`, `engine`, `porta`); o detalhe da cadeia exige o token.

O token fica em `%LOCALAPPDATA%\ZENTRA Manager API\data\state\router-token.txt`. O app agora exibe e copia esse token na aba **API / Integração**; não é preciso abrir terminal nem editar arquivos.

## Privacidade

- Nenhuma telemetria, nenhum envio automático.
- Log desligado por padrão; quando ligado, nunca grava chave, token ou URL com credencial.
- Relatórios e logs só saem do computador se você mandar.

## Licença

GNU GPLv3 — veja `LICENSE`. Créditos: **Studio SSQ**. Termo adicional da seção 7: manter os créditos, indicar modificações e obter autorização para uso comercial.

Termos completos em `src\terms\terms.pt.txt` e `src\terms\terms.en.txt`.
