## ⚠️ Versão Beta — pode conter bugs

Esta é uma versão pública em **beta** do **ZENTRA Manager**. O aplicativo está em fase **beta** e pode apresentar falhas, comportamentos inesperados ou erros de conexão com provedores de IA.

**Use por sua conta e risco.** O autor e Studio SSQ não se responsabilizam por danos diretos ou indiretos, perda de dados, lucros cessantes ou prejuízos decorrentes do uso ou da incapacidade de usar este aplicativo. O software é distribuído sob a **GNU GPLv3**, sem garantia.

### 🆕 Novidades da versão 1.0.0.5

- **Tema escuro por padrão:** todas as janelas usam a paleta escura, sem preto ou branco puros. Quem já tem `settings.json` sem a chave `theme` também passa a ver o tema escuro.
- **Aparência personalizável:** nova aba **Configurações → Aparência** com os temas Escuro (padrão), Claro e Personalizado. No personalizado, você escolhe as cores de fundo, texto e destaque, com botão **Restaurar padrão**. Um aviso aparece quando o contraste fica abaixo de 4,5:1.
- **Janelas e avisos escuros:** barra de título escura no Windows 10/11, barras de rolagem escuras, abas, listas e caixas de seleção desenhadas no tema e um diálogo próprio no lugar das caixas de mensagem do sistema (os erros fatais de início ainda usam a caixa do sistema).
- **Legibilidade:** os pares principais das paletas escura e clara têm contraste de pelo menos 4,5:1, conferido pelo autoteste.
- **Versão anterior preservada:** a versão 1.0.0.4 continua nas notas de versão abaixo e seu executável foi guardado em cópia de backup.

### 🆕 Novidades da versão 1.0.0.4

- **Acesso protegido no roteador:** todas as rotas exigem `Authorization: Bearer <token>` e `Host: 127.0.0.1:<porta>`. Pedidos de navegador (`Origin` ou `Sec-Fetch-Site`) são recusados com 403. Sem token, `/health`, `/` e `/status` devolvem só `ok`, `engine` e `porta`; com token, o detalhe completo. A chave legada `local` só funciona com `allow_legacy_key` ativo no `providers.json`.
- **Reparar conexão:** botão novo no rodapé e em Configurações → Diagnóstico. Verifica roteador, porta ocupada por outro programa (mostra só o nome, não encerra), resposta de `/health`, token, provedores com chave, cliente de conversa e a opção de manter o roteador sempre no ar. Cada reparo pede confirmação, guarda cópia `.bak` e pode ser desfeito.
- **Cliente de conversa conferido de verdade:** a conexão compara a porta da URL com a porta configurada. A ressincronização forçada reescreve somente `baseURL` e `apiKey` do provedor ZENTRA; outros provedores não são alterados.
- **Diagnóstico legível:** as verificações do reparo aparecem com ✔ ou ✖ e uma frase simples, em português e inglês.
- **Avisos claros no reparo:** trocar de porta é a última opção e avisa que outros programas configurados com a porta antiga deixarão de conectar. A ressincronização e a chave nova avisam que o token do roteador será gravado em texto simples no `opencode.json` do cliente.

### 🆕 Novidades da versão 1.0.0.3

- **Roteador com vida própria:** o roteador continua no ar depois de fechar o ZENTRA Manager. Antes ele era encerrado 60 minutos depois de aberto pelo app.
- **Subida automática:** ao abrir, o app confere o roteador e sobe de novo se estiver parado. O cabeçalho mostra "rodando (porta X)" ou "parado — clique em Conectar".
- **Opções novas em Configurações → Geral** (todas desligadas por padrão):
  - *Encerrar o roteador ao fechar o app* — para o roteador junto com o app;
  - *Manter na bandeja ao fechar a janela* — o X esconde a janela e deixa o ícone na bandeja, com "Abrir ZENTRA Manager", "Parar roteador" e "Sair completamente";
  - *Iniciar o roteador com o Windows* — cria `zentra-router.bat` na pasta Startup (inicia oculto) e `ZENTRA - Parar tudo.bat` na área de trabalho.
- **Parar tudo sem abrir o app:** `ZENTRA - Parar tudo.bat` encerra o roteador pela linha de comando do processo do `router.ps1` na porta configurada.
- **Aba API / Integração:** mostra o endpoint local e a chave de API, com botão de copiar.
- **OpenCode:** sincronização de modelos no perfil do cliente e botões de administração em Configurações.

### 🐛 Encontrou um bug?

Reporte em [Issues](https://github.com/StudioSSQ/ZENTRA-Manager-API/issues) usando o formulário de bug. Quanto mais detalhe, melhor:

- passos para reproduzir;
- mensagem de erro exibida;
- versão do Windows;
- provedor usado na hora da falha.

**Nunca cole chave de API, token ou captura com credencial.** Os logs do aplicativo já saem sem segredo e ficam desligados por padrão.

Falha de **segurança** não vai em Issue pública: use [Security](https://github.com/StudioSSQ/ZENTRA-Manager-API/security) → *Report a vulnerability*.

### 📦 O que está incluído

`ZENTRA-Manager-1.0.0.5-beta-portable.zip` contém a pasta `app` pronta para rodar:

- `ZentraManagerAPI.exe` — interface (gerenciador de provedores);
- `router\zentra-router.exe` — launcher do roteador local;
- `router\router.ps1`, `router\router-common.ps1`, `router\router-worker.ps1` — motor do roteador;
- `terms\terms.pt.txt`, `terms\terms.en.txt` — termos de uso (GPLv3 + termos adicionais);
- `assets\logo.png`, `assets\zentra.ico` — identidade visual.

### 🔧 Como instalar

1. Baixe o `.zip` abaixo.
2. Extraia para uma pasta de sua preferência (não precisa de instalador).
3. Execute `ZentraManagerAPI.exe`.
4. Leia e aceite os termos na primeira abertura.
5. Escolha o idioma (português ou inglês) na primeira abertura.

### 📋 Requisitos

- Windows 10 ou 11 (64 bits);
- PowerShell 5.1 (já vem no Windows);
- .NET Framework 4 (já vem no Windows).

### 🗂️ Onde ficam seus dados

Fora da pasta do programa, em `%LOCALAPPDATA%\ZENTRA Manager API`:

- `settings.json` — idioma, porta e preferências;
- `data\providers.json` — sua cadeia de provedores e chaves;
- `data\logs` e `data\state` — só existem se você ativar o diagnóstico.

Atualizar o aplicativo não apaga provedores, chaves, idioma nem logs.

### 🔌 Como conectar no aplicativo de conversa

O roteador sobe em `http://127.0.0.1:8765/v1` e aceita qualquer cliente compatível com a API da OpenAI:

- **URL base:** `http://127.0.0.1:8765/v1`
- **Modelo:** `auto` (ou o nome do provedor: `groq`, `gemini`, `kilo`, `cloudflare`, `nvidia`, `openrouter`, `fortytwo`)
- **Chave:** `local`

O gerenciador também preenche automaticamente o perfil de cliente compatível que encontrar na máquina.

### ⚠️ Limitações conhecidas desta versão

- Sem instalador: atalhos na área de trabalho e fixação na barra de tarefas ficam por sua conta.
- Interface em português e inglês; outros idiomas ainda não.
- Catálogo dinâmico de modelos do Cloudflare depende da chave da conta.
- O roteador só sobe sozinho no login do Windows se a opção *Iniciar o roteador com o Windows* estiver marcada em Configurações → Geral.
- Parar o roteador interrompe as conversas em andamento.
