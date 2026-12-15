# Chave XYZ — como relatar erro sem vazar segredo

"Chave XYZ" é a regra de diagnóstico do ZENTRA Manager API. Ela existe para que um erro possa ser entendido e corrigido sem que ninguém precise pedir a mesma explicação duas vezes.

## A regra

| Letra | Significa | O que entra no log/relatório |
|---|---|---|
| **X** | **O quê e onde** | região do app (`provider`, `router`, `connection`, `update`), ação executada e provedor pelo **nome** |
| **Y** | **Por quê** | HTTP recebido, mensagem de causa (timeout, DNS, 401, 429, corpo do erro do provedor) e o que o app fez em seguida (tentou o próximo da cadeia?) |
| **Z** | **Zero segredo** | nenhuma chave, token, header `Authorization`, URL com credencial ou caminho com nome de usuário |

Resumo: **X = onde quebrou, Y = por que quebrou, Z = nada de segredo.**

## Exemplo de linha boa

```
2026-12-14 10:31:02 provider | test | groq | HTTP 429 | rate limit | fallback -> gemini
```

O que se sabe só com essa linha: qual região (provider), qual ação (test), qual provedor (groq), o status (429), a causa (rate limit) e o comportamento (foi para o próximo).

## Exemplo de linha ruim

```
erro na API
```

Não diz onde, não diz por quê, não permite corrigir.

## Exemplo de linha proibida

```
GET https://api.cloudflare.com/.../ai/v1 com Authorization: Bearer abc123...
```

Vaza credencial. O sanitizador transforma em:

```
GET https://api.cloudflare.com/client/v4/accounts/[REDACTED-ACCOUNT]/ai/v1 com Authorization: Bearer [REDACTED]
```

## Como isso é aplicado no código

- `Log.Sanitize` (em `src\App.cs`) remove `Bearer ...`, `token=...`, `key=...`, `api_key`, `Authorization` e o ID de conta da Cloudflare antes de gravar.
- O roteador PowerShell usa a mesma ideia em `Protect-RouterLogText` (`runtime\router\router-common.ps1`).
- O autoteste tem duas provas obrigatórias: `logs_names_and_errors` (X e Y presentes) e `logs_no_sensitive_data` (Z garantido).

## Quando pedir ajuda

Ao relatar um problema, mande apenas: a linha do log (já sanitizada), o provedor e o horário. Não mande o `providers.json` e não mande print da tela de chave.
