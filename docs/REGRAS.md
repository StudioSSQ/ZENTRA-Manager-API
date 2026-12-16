# Regras do projeto

Regras que valem para qualquer alteração neste repositório. Foram aprendidas na prática; cada uma existe por causa de um problema real.

## 1. Linguagem e compilador

- **C# 5**, compilado por `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe` (.NET Framework 4) e WinForms.
- Proibido: interpolação `$"..."`, `?.`, `nameof`, `async/await`, expressões de corpo (`=>`) em propriedades.
- Scripts em **PowerShell 5.1** (nada de `pwsh` 7 como dependência).
- Fonte em **UTF-8**; `build.ps1` compila com `/codepage:65001`.

## 2. Build e prova

- Só existe uma forma de gerar o executável: `build.ps1`.
- `build.ps1 -Test` compila, roda o autoteste em pasta isolada e **falha o build** se o autoteste falhar.
- Antes de qualquer entrega: `RESULT: PASS`.
- Nunca reaproveitar `.exe` antigo, nunca compilar à mão.

## 3. Interface

- Todo texto visível passa por `I18n.T("chave")`, com português e inglês obrigatórios.
- Nenhuma string solta na tela.
- Idioma escolhido na primeira tela (termos) e guardado em `settings.json`.

## 4. Dados do usuário

- Dados ficam em `%LOCALAPPDATA%\ZENTRA Manager API`, **nunca** dentro da pasta do programa.
- `ZENTRA_HOME` redireciona a raiz (testes isolados).
- Nunca apagar ou sobrescrever configuração do usuário sem pedido explícito.
- Antes de alterar um arquivo existente, gerar cópia `.bak`.

## 5. Chaves

- Chave nunca aparece na tela depois de salva; o campo de edição abre vazio.
- Editar um provedor sem digitar chave **não regrava** o `KeySource` original.
- Chave nunca vai para log, relatório, captura de tela ou Git.

## 6. Logs

- Desligados por padrão (`logs_enabled = false`).
- Só ligam em Configurações → Diagnóstico, por decisão do usuário.
- Quando ligados, registram região, ação, provedor, HTTP e causa — nunca segredo.
- Envio de log/relatório é sempre manual.

## 7. Roteador

- Porta padrão 8765; o launcher recebe `--port`, `--config` e `--data-dir` explicitamente.
- Sincronização com o app de conversa **falha fechada** quando a cadeia está vazia (protege aliases existentes).
- Identidade pública `ZENTRA API`; o nome interno `custom_router` é mantido por compatibilidade com sessões já criadas.
- Toda rota passa por `Test-RouterAccess` antes do despacho: aceita só `Host: 127.0.0.1:<porta>` (não `localhost`), recusa `Origin` e `Sec-Fetch-Site` com 403 e exige `Authorization: Bearer <token>` (de `data\state\router-token.txt`). A chave `local` só vale com `allow_legacy_key` ativo.
- `GET /health`, `/` e `/status` sem token devolvem só o mínimo (`ok`, `engine`, `porta`), para confirmar que o roteador está no ar; o detalhe completo exige token.
- Recusa responde 401/403 com `{"ok":false,"erro":"<rótulo fixo>"}`. O log registra só rótulo e rota — nunca cabeçalho, token ou segredo.

## 8. Escopo

- Não alterar o **ZENTRA Browser** a partir deste projeto.
- Cadeia real de provedores e chaves nunca são publicadas.
- Caminhos com nome de usuário não entram em arquivo versionado.
