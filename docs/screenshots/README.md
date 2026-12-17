# Estrutura de screenshots do ZENTRA Manager

Esta pasta contém prints de tela (PNG/GIF) usados na documentação do README e em outros locais. Os arquivos são referenciados pelos caminhos relativos:

- `docs/screenshots/main.png` — tela principal do ZENTRA Manager (tabela de provedores, tema escuro). Tamanho recomendado: 1366x768 ou 1280x720 pixels, PNG.
- `docs/screenshots/settings-api.png` — Configurações → API / Integração (aba unificada com as seções). Tamanho recomendado: 1366x768 ou 1280x720 pixels, PNG.
- `docs/screenshots/opencode-connected.png` — opcional: OpenCode usando o ZENTRA (captura de tela da interface). Tamanho recomendado: 1366x768 ou 1280x720 pixels, PNG.
- `docs/demo.gif` — opcional: animação curta (20-30 segundos) mostrando o failover funcionando. Frame rate baixo (~10-15 fps) é aceitável.

## Como capturar

- Printscreen (Win+Shift+S) → recortar a área da aplicação → salvar como PNG no caminho acima.
- Para o GIF (demo), capturar o uso real do roteador com vários provedores, usando a ferramenta de captura de tela do Windows ou ffmpeg a partir de vídeos locais.

## Se a imagem ainda não existir

Se o arquivo PNG/GIF não existir no caminho indicado, o Markdown exibirá o texto do `alt` (definido no próprio README.md) — não quebra a página, apenas mostra o placeholders.

## Tamanhos recomendados

- 1366x768 pixels (compatível com maioria das telas Windows)
- 1280x720 pixels (HD)
- Mantrarel proporção 16:9 quando possível

## Nomes de arquivos

Use apenas letras minúsculas, números, hífen e ponto (.png, .gif). Não use espaços ou acentos nos nomes.