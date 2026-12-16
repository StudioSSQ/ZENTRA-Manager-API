# Desenvolvimento

## Estrutura

```
ZENTRA_Manager_API\
├─ build.ps1                  compila app + roteador e roda o autoteste
├─ src\                       código C# 5 (WinForms)
│  ├─ Program.cs              entrada, argumentos (--selftest, --check, --test-all, --apply-update)
│  ├─ App.cs                  caminhos, settings.json, logs, sanitização
│  ├─ Models.cs               provedor, configuração, resultado de teste
│  ├─ I18n.cs                 dicionário PT/EN (273 chaves)
│  ├─ Api.cs                  chamadas HTTP aos provedores, modelos, streaming
│  ├─ Connection.cs           launcher local e custom_router.json
│  ├─ ConnectionRepair.cs     diagnóstico e reparo guiado da conexão
│  ├─ RepairForm.cs           janela "Reparar conexão"
│  ├─ Updates.cs              atualização por manifesto HTTPS + SHA-256
│  ├─ TermsForm.cs            termos + escolha de idioma
│  ├─ MainForm.cs             cadeia, testes, status
│  ├─ ProviderForm.cs         cadastro/edição + catálogo de modelos
│  ├─ SettingsForm.cs         configurações e diagnóstico
│  ├─ ConnectionForm.cs       conexão com app de conversa
│  ├─ UiTheme.cs              aplica o tema, barra/rolagem escuras, abas/listas e diálogo próprio
│  ├─ Screenshots.cs          modo --screenshot: capturas das janelas em pasta temporária
│  ├─ SelfTests.cs            58 provas automáticas
│  └─ router\ZentraRouter.cs  launcher do roteador (--port/--config/--data-dir)
├─ runtime\router\            roteador PowerShell (fonte)
├─ app\                       saída do build (exe, assets, terms, router)
├─ docs\                      regras, chave XYZ, planejamento, ideias
├─ tests\router-access.ps1    teste do porteiro do roteador (porta livre, dados temporários)
└─ tests\artifacts\           provas visuais (não versionado)
```

## Tema

- `src\App.cs` (`Ui` e `AppSettings`) guarda as paletas escura (padrão) e clara, o tema personalizado e as chaves `theme`, `theme_custom_background`, `theme_custom_text` e `theme_custom_accent` em `settings.json`.
- `src\UiTheme.cs` aplica as cores aos controles, usa DWM para a barra de título escura (`DWMWA_USE_IMMERSIVE_DARK_MODE` 20, com reserva 19), `SetWindowTheme` para barras de rolagem escuras e desenha abas, listas e menus. `UiMessageBox` substitui `MessageBox` nas telas comuns.
- O autoteste confere tema escuro sem a chave, ida e volta de `settings.json` e contraste mínimo de 4,5:1 nos pares principais das duas paletas.

## Fluxo de dados

1. O app lê `%LOCALAPPDATA%\ZENTRA Manager API\data\providers.json`.
2. Ao salvar, valida a cadeia e grava de forma atômica (arquivo temporário + troca).
3. O launcher do roteador recebe `--port`, `--config` e `--data-dir` e inicia `router.ps1`.
4. O roteador lê a mesma configuração, tenta os provedores na ordem e faz fallback em 401/403/404/408/409/429/5xx/timeout.
5. Antes de qualquer rota, o roteador aplica `Test-RouterAccess`: exige `Host: 127.0.0.1:<porta>`, recusa `Origin` e `Sec-Fetch-Site` com 403 e exige `Authorization: Bearer <token>`. Sem token, `/health`, `/` e `/status` devolvem só `ok`, `engine` e `porta`; com token válido, o detalhe completo (cadeia, cooldowns). A chave `local` só é aceita com `allow_legacy_key` ativo. Recusas respondem 401/403 com `{"ok":false,"erro":"<rótulo fixo>"}`; o log grava só rótulo e rota.
6. O app de conversa fala apenas com `http://127.0.0.1:8765/v1`.

## Guardião e watchdog

- Com "Iniciar o roteador com o Windows" ligado, a tarefa agendada `ZENTRA Router` executa o guardião `state\router-task.ps1`, que recria o `router.ps1` oculto quando `/health` não responde 200.
- Com "Manter na bandeja" ligado, o app consulta `/health` a cada 30 s e pede um novo start ao launcher se o roteador não responder em 2 s.
- `tests\router-access.ps1` sobe o roteador em porta livre com pasta de dados temporária (nunca a 8765 nem os dados reais) e cobre Host, Origin, Sec-Fetch-Site, token, chave legada e log sem token. O `build.ps1 -Test` roda esse teste depois do autoteste.

## Reparar conexão

- `ConnectionDoctor.Diagnose` faz 8 verificações somente leitura: processo do `router.ps1` e porta em escuta, porta ocupada por outro programa (só o nome, nunca encerra), `/health` sem token, token do roteador, provedor com chave, cliente de conversa, persistência (iniciar com o Windows + guardião) e explicação de 401/403.
- `ConnectionRepairer` só age com confirmação na janela `RepairForm`: inicia o roteador, troca para porta livre (registra `.bak` do `providers.json` e ressincroniza o cliente), gera token novo, força a ressincronização do cliente (`baseURL` e `apiKey` só do provedor `zentra`, com `.bak`) e ativa "manter sempre no ar". Tudo pode ser desfeito.
- O autoteste cobre diagnóstico sem alterar disco, roteador parado, porta ocupada por processo de teste, token ausente, cliente com porta errada, ressincronização forçada e desfazer, em pasta temporária e porta livre.

## Onde cada coisa é decidida

| Assunto | Arquivo |
|---|---|
| Onde ficam os dados | `src\App.cs` (`AppPaths`) |
| Textos e idiomas | `src\I18n.cs` |
| Regras de fallback e cooldown | `runtime\router\router.ps1` |
| Formato do `custom_router.json` | `src\Connection.cs` |
| Atualização segura | `src\Updates.cs` |
| Porteiro do roteador (Host/Origin/token) | `runtime\router\router-common.ps1` (`Test-RouterAccess`) |
| O que é considerado pronto | `src\SelfTests.cs` |

## Como acrescentar um texto novo

1. Adicione a chave em `src\I18n.cs` com PT e EN.
2. Use `I18n.T("chave")` na tela.
3. Rode `build.ps1 -Test`: a prova `translation_catalog` falha se faltar tradução ou se houver chave duplicada.

## Como acrescentar um provedor

1. O provedor precisa ser compatível com OpenAI (`/chat/completions` e `/models`).
2. Cadastre pela interface: nome, base URL, modelo, chave.
3. A chave pode vir de variável de ambiente (recomendado) — o app guarda apenas o **nome** da variável.
4. Teste com "Testar provedor" e depois "Testar todos".

## Atualização

- Manifesto HTTPS com `version` e `sha256` do pacote.
- Extração em pasta temporária, conferência do hash, cópia que ignora `data\`, `logs\`, `state\`, `updates\`, `providers.json`, `settings.json`, `*.log` e `*.bak`.
- O autoteste cobre três casos: troca o programa, preserva configuração legada, preserva dados do usuário.

## Depuração

- `--selftest`: roda as 58 provas em pasta isolada e grava `selftest.txt`.
- `--screenshot <pasta>`: gera as capturas das seis janelas com o tema atual usando `ZENTRA_HOME` temporário (nunca os dados reais).
- `--check`: lê a configuração real, regrava e compara byte a byte (ida e volta exata).
- `--test-all`: testa todos os provedores da cadeia e mostra provedor/HTTP/causa.

Nunca depure com log ligado em produção: ligue em Configurações → Diagnóstico, reproduza, desligue.
