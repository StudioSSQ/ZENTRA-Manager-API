# Planejamento

## Fase 1 — Base própria (concluída)

- [x] Projeto separado do app antigo, versão própria 1.0.0.1.
- [x] Termos GPLv3 com aceite obrigatório antes da interface.
- [x] PT/EN em toda a interface (182 chaves).
- [x] Dados do usuário em `%LOCALAPPDATA%`, com `ZENTRA_HOME` para testes.
- [x] Build único com autoteste obrigatório.

## Fase 2 — Roteador e conexão (quase concluída)

- [x] Launcher com `--port`, `--config`, `--data-dir`.
- [x] Logs do roteador só com `-EnableLogging`.
- [x] Sincronização falha fechada com cadeia vazia.
- [x] Botão de conexão com nome genérico ("aplicativo de conversa").
- [ ] Corte final na porta 8765 com o app de conversa fechado.
- [ ] Teste de streaming e de queda de provedor no meio da resposta.

## Fase 3 — Atualização (concluída no código)

- [x] Manifesto HTTPS com versão e SHA-256.
- [x] Extração segura e cópia que preserva dados.
- [x] Prova automática de que a atualização não apaga configuração.

## Fase 4 — Publicação (em andamento)

- [x] Git e GitHub CLI instalados.
- [x] Autor de commit sem e-mail pessoal.
- [x] `.gitignore` e auditoria de caminhos locais.
- [ ] Login do `gh`.
- [ ] Confirmar o slug da organização Studio SSQ.
- [ ] Primeiro commit e push.

## Fase 5 — Acabamento

- [ ] Atalho na área de trabalho e fixação na barra de tarefas (opcionais na instalação).
- [ ] Instalador com escolha de pasta de dados.
- [ ] Ícone próprio na janela de termos.
- [ ] Mais idiomas (espanhol primeiro).
- [ ] Tela de histórico de quedas por provedor (usa os dados de cooldown).

## Critério de pronto

1. `build.ps1 -Test` termina em `RESULT: PASS`.
2. App abre, mostra termos, aceita, carrega a cadeia real.
3. Roteador responde `/health` e `/v1/models` na porta configurada.
4. Uma mensagem real atravessa o roteador e volta em streaming.
5. Nenhum segredo e nenhum caminho pessoal no repositório publicado.
