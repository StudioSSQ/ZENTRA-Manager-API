# Como contribuir com o ZENTRA Manager

Obrigado pelo interesse. Este documento explica o caminho certo para cada tipo de contribuição.

## Antes de tudo

- O projeto é distribuído sob **GNU GPLv3** com termos adicionais (créditos, indicação de modificações e autorização para uso comercial). Veja `LICENSE` e `src\terms\`.
- Seja objetivo: um relato com passos claros vale mais que dez mensagens vagas.
- **Nunca** publique chave de API, token, captura com credencial ou caminho com seu nome de usuário.

## Encontrei um bug

Abra uma **Issue** (não um Pull Request) escolhendo o formulário **🐛 Relatar bug**. Ele pede:

1. descrição do problema;
2. passos para reproduzir;
3. comportamento esperado;
4. versão (aparece na barra de título);
5. sistema operacional e área afetada;
6. logs, se você tiver ativado Configurações → Diagnóstico.

Antes de abrir, procure nas issues existentes: pode já estar reportado.

## Quero uma funcionalidade

Abra uma **Issue** com o formulário **💡 Sugerir melhoria**. Descreva o problema que a melhoria resolve, não só a solução que você imaginou — isso ajuda a avaliar alternativas.

## Falha de segurança

**Não abra issue pública.** Use a aba **Security** do repositório → *Report a vulnerability*. O relato fica privado até a correção ser publicada.

## Quero enviar código (Pull Request)

1. Abra uma issue antes, para alinhar o escopo. PR grande sem discussão prévia costuma ser recusado.
2. Faça um fork e trabalhe em um branch curto e descritivo (`corrige-timeout-openrouter`).
3. Siga o estilo do projeto:
   - **C# 5** (.NET Framework 4, WinForms). Proibido `$"..."`, `?.`, `nameof`, `async/await`.
   - Todo texto de interface passa por `I18n.T("chave")`, com português e inglês. Nada de string solta na tela.
   - Scripts em PowerShell 5.1.
   - Dados do usuário nunca dentro do programa: tudo em `%LOCALAPPDATA%\ZENTRA Manager API`.
   - Logs desligados por padrão e sem dado sensível.
4. Rode o build com autoteste **antes** de abrir o PR:

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1 -Test
   ```

   O PR só é aceito se terminar com `RESULT: PASS`.
5. Não inclua binários (`*.exe`), dados de máquina, logs ou arquivos de configuração pessoal no commit.
6. Descreva no PR: o que muda, por que muda, como você testou e o que pode quebrar.

## O que não entra no repositório

- Chaves de API, tokens, `.env`, arquivos `providers.json` reais.
- Logs, capturas com dados pessoais, caminhos com nome de usuário.
- `*.exe` e artefatos de build (o binário oficial sai nas Releases).
- Memória interna do projeto e anotações de conversa.

## Dúvidas

Perguntas de uso vão nas Issues com o rótulo de dúvida. Leia antes o `README.md` e a pasta `docs\`.
