# Ideias

Ideias ainda não implementadas. Nenhuma é promessa; servem para não se perderem.

## Interface

- **Modo compacto**: grade só com nome, status e modelo, para caber em tela pequena (1366×768).
- **Tema escuro** seguindo o Windows.
- **Histórico visual de quedas**: gráfico simples por provedor usando os dados de cooldown que o roteador já grava.
- **Arrastar para reordenar** a cadeia, em vez de botões de subir/descer.
- **Duplicar provedor** para criar variação do mesmo provedor com outro modelo.

## Operação

- **Perfil de cadeia**: "rápido" (modelos pequenos primeiro), "qualidade" (modelos grandes), "econômico" (free tier).
- **Teste agendado** diário, opcional, que só registra resultado local.
- **Limite de gasto** por provedor, com aviso ao chegar em 80%.
- **Exportar/importar configuração** sem chave (só estrutura e nomes de variáveis), para levar entre PCs.
- **Modo portátil** completo: `ZENTRA_HOME` em pendrive e nenhuma escrita em `%LOCALAPPDATA%`.

## Diagnóstico

- **Botão "copiar diagnóstico"** que monta um relatório já sanitizado (regra XYZ) para colar em conversa.
- **Explicação em português do erro HTTP**: 401 → "chave inválida ou expirada", 429 → "limite de uso", 5xx → "problema no provedor".
- **Detectar provedor sem `/models`** e avisar em vez de mostrar lista vazia.

## Distribuição

- **Instalador Inno Setup** com atalho opcional na área de trabalho e fixação na barra de tarefas.
- **Release com executável assinado** (quando houver certificado).
- **Verificação de integridade do próprio app** no início (hash do exe).

## Longo prazo

- Suporte a `/embeddings` e `/audio/transcriptions` para os provedores que oferecem.
- Balanceamento ponderado (peso por provedor) em vez de ordem fixa.
- Cache de resposta para testes repetidos, para não gastar cota.
