## ⚠️ Versão Beta — pode conter bugs

Esta é a primeira versão pública do **ZENTRA Manager**. O aplicativo está em fase **beta** e pode apresentar falhas, comportamentos inesperados ou erros de conexão com provedores de IA.

**Use por sua conta e risco.** O autor e Studio SSQ não se responsabilizam por danos diretos ou indiretos, perda de dados, lucros cessantes ou prejuízos decorrentes do uso ou da incapacidade de usar este aplicativo. O software é distribuído sob a **GNU GPLv3**, sem garantia.

### 🐛 Encontrou um bug?

Reporte em [Issues](https://github.com/StudioSSQ/ZENTRA-Manager-API/issues) usando o formulário de bug. Quanto mais detalhe, melhor:

- passos para reproduzir;
- mensagem de erro exibida;
- versão do Windows;
- provedor usado na hora da falha.

**Nunca cole chave de API, token ou captura com credencial.** Os logs do aplicativo já saem sem segredo e ficam desligados por padrão.

Falha de **segurança** não vai em Issue pública: use [Security](https://github.com/StudioSSQ/ZENTRA-Manager-API/security) → *Report a vulnerability*.

### 📦 O que está incluído

`ZENTRA-Manager-1.0.0-beta.1-portable.zip` contém a pasta `app` pronta para rodar:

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
- O roteador precisa estar no ar para o aplicativo de conversa responder; parar o roteador interrompe as conversas em andamento.
