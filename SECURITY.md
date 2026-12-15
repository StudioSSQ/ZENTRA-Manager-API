# Política de segurança

## Como relatar uma vulnerabilidade

**Não abra issue pública** para falha de segurança. Use o canal privado do GitHub:

1. Abra https://github.com/StudioSSQ/ZENTRA-Manager-API/security/advisories/new
2. Descreva o problema, o impacto e os passos para reproduzir.
3. Se possível, informe a versão (barra de título) e o sistema operacional.

O relato fica visível apenas para os mantenedores até a correção ser publicada. Você será creditado na divulgação, se quiser.

## O que esperar

- Confirmação de recebimento assim que possível.
- Avaliação do impacto e prazo estimado de correção.
- Aviso antes da divulgação pública, para você validar a correção.

## Escopo

Fazem parte do escopo:

- execução de código ou escalada de privilégio pelo aplicativo ou pelo roteador local;
- exposição de chave de API, token ou conteúdo de conversa (em log, arquivo, tela ou resposta HTTP);
- falha de autenticação no roteador local (`http://127.0.0.1:8765`);
- injeção em arquivos de configuração, termos ou atualização;
- qualquer caminho que grave dado sensível fora de `%LOCALAPPDATA%\ZENTRA Manager API`.

Fora do escopo:

- falhas que exigem acesso físico ou já administrador na máquina;
- indisponibilidade de provedor de IA terceiro (isso é bug funcional: use Issues);
- relatos sem reprodução ou apenas teóricos;
- engenharia social contra o usuário.

## O que o projeto já faz

- O roteador escuta apenas em `127.0.0.1`.
- Logs ficam desligados por padrão e são filtrados: nunca gravam chave, token ou URL com credencial.
- Nenhuma telemetria; nada sai da máquina sem ação do usuário.
- A atualização preserva provedores, chaves, idioma e logs.

## Versões com suporte

Apenas a versão mais recente publicada nas Releases recebe correção de segurança. Versões beta são suportadas até a próxima publicação.
