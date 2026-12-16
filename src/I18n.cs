// Catalogo central de traducoes. Toda frase visivel da interface passa por aqui.
using System;
using System.Collections.Generic;

namespace ZentraManager
{
    public static class I18n
    {
        private static readonly Dictionary<string, string> Pt = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> En = new Dictionary<string, string>(StringComparer.Ordinal);

        static I18n()
        {
            Add("subtitle", "Gerenciador de provedores de IA para aplicativos de conversa", "AI provider manager for chat applications");
            Add("version_line", "Versão {0}  ·  A ordem da lista é a ordem de tentativa. Se um falhar, o próximo assume sozinho.", "Version {0}  ·  The list order is the attempt order. If one fails, the next one takes over.");
            Add("language", "Idioma:", "Language:");
            Add("more_languages", "Português e inglês disponíveis. Em breve, outros idiomas.", "Portuguese and English available. More languages coming soon.");
            Add("terms_title", AppInfo.Nome + " — Termos de uso e licença", AppInfo.Nome + " — Terms of use and license");
            Add("accept_label", "Li e concordo com os termos de uso e a licença acima.", "I have read and agree to the terms of use and license above.");
            Add("agree", "Concordar", "Agree");
            Add("exit", "Sair", "Exit");
            Add("setup_options", "Opções de instalação (opcionais)", "Setup options (optional)");
            Add("desktop_shortcut", "Criar atalho na área de trabalho", "Create a desktop shortcut");
            Add("pin_taskbar", "Fixar aplicativo na barra de tarefas", "Pin the application to the taskbar");
            Add("terms_missing", "Os arquivos de termos não foram encontrados. Reinstale o pacote completo; o aplicativo não abrirá sem apresentar os termos.", "The terms files were not found. Reinstall the complete package; the application will not open without displaying the terms.");
            Add("view_terms", "Ler termos e licença", "Read terms and license");
            Add("close", "Fechar", "Close");

            Add("col_provider", "Provedor", "Provider");
            Add("col_model", "Modelo", "Model");
            Add("col_server", "Servidor", "Server");
            Add("col_key", "Chave", "Key");
            Add("col_status", "Estado", "Status");
            Add("add", "Adicionar", "Add");
            Add("edit", "Editar", "Edit");
            Add("remove", "Remover", "Remove");
            Add("move_up", "Mover para cima", "Move up");
            Add("move_down", "Mover para baixo", "Move down");
            Add("test_this", "Testar este", "Test this");
            Add("test_all", "Testar todos", "Test all");
            Add("save", "Salvar", "Save");
            Add("settings", "Configurações", "Settings");
            Add("refresh", "Atualizar estado", "Refresh status");
            Add("clear_cooldowns", "Limpar esperas", "Clear cooldowns");
            Add("connect", "Conectar ao aplicativo de conversa", "Connect to chat application");
            Add("stop_router", "Parar roteador", "Stop router");
            Add("open_folder", "Abrir pasta de dados", "Open data folder");
            Add("export_report", "Exportar relatório", "Export report");
            Add("unsaved", "alterações não salvas", "unsaved changes");
            Add("cooldown", "espera {0}", "cooldown {0}");
            Add("minutes_short", "{0} min", "{0} min");
            Add("seconds_short", "{0} s", "{0} s");
            Add("ready", "pronto", "ready");
            Add("not_checked", "não verificado", "not checked");
            Add("not_available", "indisponível", "unavailable");

            Add("tip_grid", "A ordem desta lista é a ordem em que o roteador tenta. Duplo clique edita o provedor.", "This list order is the router attempt order. Double-click to edit a provider.");
            Add("tip_add", "Cadastra um provedor no fim da cadeia. O catálogo preenche URL e modelo; você informa a chave.", "Adds a provider at the end of the chain. The catalog fills URL and model; you provide the key.");
            Add("tip_edit", "Altera o provedor selecionado sem regravar a credencial, a menos que você informe uma nova.", "Edits the selected provider without rewriting its credential unless you enter a new one.");
            Add("tip_remove", "Tira o provedor da cadeia e guarda em disabled. A credencial não é apagada.", "Removes the provider from the chain and keeps it under disabled. The credential is not erased.");
            Add("tip_up", "Sobe uma posição na ordem de tentativa.", "Moves up one position in the attempt order.");
            Add("tip_down", "Desce uma posição na ordem de tentativa.", "Moves down one position in the attempt order.");
            Add("tip_test", "Faz uma chamada real curta e mostra HTTP, tempo e causa da falha. Não registra o conteúdo da conversa.", "Makes a short real request and shows HTTP, timing, and failure cause. Conversation content is not logged.");
            Add("tip_test_all", "Testa toda a cadeia, um provedor por vez.", "Tests the whole chain, one provider at a time.");
            Add("tip_save", "Grava providers.json na pasta de dados e sincroniza a conexão compatível. Credenciais ficam fora do JSON.", "Saves providers.json in the data folder and synchronizes the compatible connection. Credentials stay out of JSON.");
            Add("tip_refresh", "Consulta o roteador e mostra provedores em espera e o tempo restante.", "Queries the router and shows providers in cooldown and the remaining time.");
            Add("tip_clear", "Devolve todos os provedores à fila agora.", "Returns all providers to the queue now.");
            Add("tip_connect", "Configura o cliente compatível detectado ou fornece os dados para qualquer aplicativo com API OpenAI.", "Configures a detected compatible client or provides details for any OpenAI API application.");
            Add("tip_stop", "Encerra o roteador. A próxima conexão o inicia novamente com a configuração salva. Para parar sem abrir o app, use \"ZENTRA - Parar tudo.bat\" na área de trabalho.", "Stops the router. The next connection starts it again with the saved configuration. To stop without opening the app, use \"ZENTRA - Parar tudo.bat\" on the desktop.");
            Add("tip_settings", "Idioma, pasta de dados, atalhos, logs opcionais, atualizações e dados de conexão da API.", "Language, data folder, shortcuts, optional logs, updates, and API connection details.");
            Add("tip_copy_url", "Copia o endereço local que os clientes usam (http://127.0.0.1:8765/v1).", "Copies the local address that clients use (http://127.0.0.1:8765/v1).");
            Add("tip_copy_key", "Copia o token do roteador. Cole no campo de chave de API do cliente.", "Copies the router token. Paste it into the client's API key field.");
            Add("tip_rotate_key", "Gera uma nova chave do roteador e invalida a antiga. A chave antiga fica apenas na memória durante a rotação.", "Generates a new router key and invalidates the old one. The old key stays in memory only during rotation.");
            Add("tip_sync_models", "Sincroniza no cliente a lista de provedores da cadeia atual.", "Syncs the current chain's provider list to the client.");
            Add("tip_export", "Cria um relatório filtrado para você revisar e enviar. Nada é transmitido automaticamente.", "Creates a filtered report for you to review and send. Nothing is transmitted automatically.");
            Add("tip_browse_data", "Escolhe outra pasta para dados, logs e estado.", "Choose another folder for data, logs, and state.");
            Add("tip_open_data_folder", "Abre o Explorer na pasta de dados do app.", "Opens Explorer in the app's data folder.");
            Add("tip_view_terms", "Mostra o texto dos termos e da licença GPLv3.", "Shows the terms and GPLv3 license text.");
            Add("tip_settings_save", "Aplica e fecha.", "Applies and closes.");
            Add("tip_connect_auto", "Aplica a configuração no cliente detectado. Se não for detectado, use 'Copiar dados de conexão'.", "Applies the configuration to the detected client. If not detected, use 'Copy connection details'.");
            Add("tip_start_router", "Sobe o roteador local (porta configurada).", "Starts the local router (configured port).");
            Add("tip_copy_connection", "Copia URL, modelo e chave para configurar manualmente qualquer cliente compatível com OpenAI.", "Copies URL, model, and key to manually configure any OpenAI-compatible client.");
            Add("tip_agree_terms", "Aceita os termos e libera o uso do app. A recusa fecha o app.", "Accepts the terms and unlocks the app. Refusing closes the app.");

            Add("router_online", "roteador rodando (porta {0})", "router running (port {0})");
            Add("router_offline", "roteador parado — clique em Conectar", "router stopped — click Connect");
            Add("router_starting", "iniciando roteador…", "starting router…");
            Add("router_auto_failed", "Não consegui iniciar o roteador automaticamente: {0}", "Could not start the router automatically: {0}");
            Add("close_router_on_exit", "Encerrar roteador ao fechar o app", "Stop router when the app closes");
            Add("keep_in_tray", "Manter na bandeja ao fechar a janela", "Keep in tray when closing the window");
            Add("start_with_windows", "Iniciar o roteador com o Windows", "Start the router with Windows");
            Add("tray_open", "Abrir ZENTRA Manager", "Open ZENTRA Manager");
            Add("tray_stop_router", "Parar roteador", "Stop router");
            Add("tray_exit", "Sair completamente", "Exit completely");
            Add("chat_checking", "App de conversa: verificando…", "Chat app: checking…");
            Add("chat_not_found", "App de conversa: conexão manual disponível", "Chat app: manual connection available");
            Add("chat_connected", "App de conversa: ZENTRA API conectado", "Chat app: ZENTRA API connected");
            Add("chat_not_connected", "App de conversa: não conectado", "Chat app: not connected");
            Add("key_none", "não usa", "not used");
            Add("key_kilo", "login automático", "automatic login");
            Add("key_missing", "FALTA", "MISSING");
            Add("key_configured", "configurada", "configured");

            Add("add_provider", "Adicionar provedor", "Add provider");
            Add("edit_provider", "Editar provedor", "Edit provider");
            Add("preset", "Provedor pronto", "Provider preset");
            Add("choose_preset", "Escolher um provedor…", "Choose a provider…");
            Add("identifier", "Identificador", "Identifier");
            Add("model", "Modelo", "Model");
            Add("browse_models", "Buscar modelos…", "Browse models…");
            Add("api_url", "URL (OpenAI)", "URL (OpenAI)");
            Add("api_key", "Chave da API", "API key");
            Add("cancel", "Cancelar", "Cancel");
            Add("test_now", "Testar agora", "Test now");
            Add("tip_preset", "Escolha um provedor para preencher identificador, URL e modelo. Depois informe a chave.", "Choose a provider to fill identifier, URL, and model. Then enter the key.");
            Add("tip_identifier", "Apelido curto usado pelo roteador: letras minúsculas, números, hífen e underline. Ex.: gemini, zai.", "Short router alias: lowercase letters, numbers, hyphen, and underscore. E.g.: gemini, zai.");
            Add("tip_model", "Nome exato do modelo. Use Buscar modelos para escolher da lista real, sem adivinhar.", "Exact model name. Use Browse models to choose from the real list without guessing.");
            Add("tip_browse_models", "Baixa o catálogo do provedor usando sua credencial e abre uma lista pesquisável.", "Downloads the provider catalog using your credential and opens a searchable list.");
            Add("tip_url", "Endereço compatível com OpenAI, normalmente terminado em /chat/completions. Variáveis de ambiente são permitidas.", "OpenAI-compatible address, usually ending in /chat/completions. Environment variables are supported.");
            Add("tip_key", "Credencial da sua conta. Fica na variável de ambiente do usuário, nunca no JSON nem nos logs. Ao editar, deixe vazia para manter a atual.", "Your account credential. It is stored in a user environment variable, never in JSON or logs. When editing, leave blank to keep the current one.");
            Add("tip_provider_save", "Confirma este formulário. Depois use Salvar na janela principal.", "Confirms this form. Then use Save in the main window.");
            Add("key_saved_env", "Chave disponível em {0}. Ao salvar sem alterá-la, ela não será regravada.", "Key available in {0}. Saving without changing it will not rewrite it.");
            Add("key_kilo_login", "Usa o login do Kilo já existente no PC; não precisa colar chave.", "Uses the existing Kilo login on this PC; no key paste is needed.");
            Add("key_not_needed", "Este provedor não usa chave.", "This provider does not use a key.");
            Add("key_missing_source", "Falta a chave ({0}).", "Key is missing ({0}).");
            Add("key_paste_env", "Cole a chave. Ela ficará em {0}, fora do JSON.", "Paste the key. It will be stored in {0}, outside JSON.");
            Add("missing_info", "Falta informação", "Missing information");
            Add("invalid_id_empty", "O identificador não pode ficar vazio.", "The identifier cannot be empty.");
            Add("invalid_id_chars", "Use somente letras minúsculas, números, hífen e underline. Ex.: gemini, zai, meu-provedor.", "Use only lowercase letters, numbers, hyphen, and underscore. E.g.: gemini, zai, my-provider.");
            Add("invalid_model", "Informe o nome do modelo.", "Enter the model name.");
            Add("invalid_url", "A URL precisa começar com http:// ou https://.", "The URL must start with http:// or https://.");
            Add("invalid_key", "Falta a chave. Cole a chave da API ou escolha um provedor sem chave.", "The key is missing. Paste the API key or choose a provider without a key.");
            Add("need_url_models", "Preencha a URL antes de buscar os modelos.", "Enter the URL before browsing models.");
            Add("need_fields_test", "Preencha identificador, modelo e URL antes de testar.", "Fill in identifier, model, and URL before testing.");
            Add("searching_models", "Buscando a lista de modelos…", "Downloading the model list…");
            Add("list_failed", "Não consegui listar. {0}", "Could not list models. {0}");
            Add("models_found", "{0} modelos{1}. Escolha na lista.", "{0} models{1}. Choose from the list.");
            Add("local_catalog", " (lista local; o provedor não liberou o catálogo)", " (local list; the provider did not expose its catalog)");
            Add("model_chosen", "Modelo escolhido: {0}", "Selected model: {0}");
            Add("testing", "Testando…", "Testing…");
            Add("test_pass", "Funcionou. {0}", "It worked. {0}");
            Add("test_fail", "Falhou. {0}", "Failed. {0}");
            Add("models_title", "Modelos — {0}", "Models — {0}");
            Add("search_model", "Buscar modelo:", "Search model:");
            Add("use_this", "Usar este", "Use this");
            Add("models_count", "{0} de {1} modelos", "{0} of {1} models");
            Add("empty_url", "URL vazia.", "Empty URL.");
            Add("unresolved_url", "A URL tem variável não preenchida.", "The URL contains an unresolved variable.");
            Add("http_ms", "HTTP {0} em {1} ms", "HTTP {0} in {1} ms");
            Add("network_ms", "Erro de rede em {0} ms", "Network error in {0} ms");

            Add("duplicate_id", "Já existe um provedor com o identificador \"{0}\".", "A provider with identifier \"{0}\" already exists.");
            Add("duplicate_title", "Identificador repetido", "Duplicate identifier");
            Add("added", "Adicionado: {0} ({1}). Clique em Salvar para gravar.", "Added: {0} ({1}). Click Save to record.");
            Add("edited", "Editado: {0}. Clique em Salvar para gravar.", "Edited: {0}. Click Save to record.");
            Add("key_saved", "Chave gravada na variável de ambiente {0}; o valor nunca entra no JSON.", "Key saved in environment variable {0}; its value never enters JSON.");
            Add("remove_confirm", "Remover \"{0}\" da cadeia?\n\nA credencial não será apagada e o provedor ficará em disabled.", "Remove \"{0}\" from the chain?\n\nThe credential will not be erased and the provider will remain under disabled.");
            Add("remove_title", "Remover provedor", "Remove provider");
            Add("removed", "Removido: {0}. Guardado em disabled para poder voltar.", "Removed: {0}. Kept under disabled so it can be restored.");
            Add("order_changed", "Ordem alterada: {0} agora está na posição {1}.", "Order changed: {0} is now in position {1}.");
            Add("empty_provider", "Há provedor com campo vazio. Corrija antes de salvar.", "A provider has an empty field. Fix it before saving.");
            Add("not_saved", "Não salvo", "Not saved");
            Add("saved", "providers.json gravado: {0} provedor(es) na cadeia, {1} desativado(s).", "providers.json saved: {0} provider(s) in the chain, {1} disabled.");
            Add("save_effective", "Para valer agora, pare o roteador e envie uma nova mensagem no aplicativo de conversa.", "To take effect now, stop the router and send a new message in the chat application.");
            Add("save_failed", "Não consegui gravar: {0}", "Could not save: {0}");
            Add("error", "Erro", "Error");
            Add("testing_count", "Testando {0} provedor(es)…", "Testing {0} provider(s)…");
            Add("status_updated", "Estado atualizado. Cadeia: {0} provedor(es).", "Status updated. Chain: {0} provider(s).");
            Add("router_closed_normal", "Roteador parado. Para um cliente compatível, inicie pela janela de conexão.", "Router offline. For a compatible client, start it from the connection window.");
            Add("cooldowns_cleared", "Esperas limpas. Todos os provedores voltam a ser tentados.", "Cooldowns cleared. All providers will be tried again.");
            Add("clear_failed", "Não deu para limpar: roteador parado ({0}).", "Could not clear: router offline ({0}).");
            Add("stop_confirm", "Isso encerra o roteador agora. Se um aplicativo de conversa estiver usando a conexão, feche e reabra esse aplicativo depois de parar.\n\nNa próxima mensagem, o roteador iniciará com a configuração nova.\n\nContinuar?", "This stops the router now. If a chat application is using the connection, close and reopen that application after stopping.\n\nOn the next message, the router will start with the new configuration.\n\nContinue?");
            Add("router_exe_missing", "O lançador do roteador não foi encontrado no pacote.", "The router launcher was not found in the package.");
            Add("router_stopped", "Roteador parado. A próxima conexão usará a configuração nova.", "Router stopped. The next connection will use the new configuration.");
            Add("stop_failed", "Falha ao parar: {0}", "Failed to stop: {0}");
            Add("folder_failed", "Não abriu a pasta: {0}", "Could not open folder: {0}");

            Add("settings_general", "Geral", "General");
            Add("settings_diagnostics", "Diagnóstico", "Diagnostics");
            Add("settings_updates", "Atualizações", "Updates");
            Add("settings_api", "API / Integração", "API / Integration");
            Add("api_endpoint_label", "Endpoint local (OpenAI-compatible):", "Local endpoint (OpenAI-compatible):");
            Add("api_copy_url", "Copiar URL", "Copy URL");
            Add("api_key_label", "Chave de API (token do roteador):", "API key (router token):");
            Add("api_show_key", "Mostrar chave", "Show key");
            Add("api_copy_key", "Copiar chave", "Copy key");
            Add("api_rotate_key", "Gerar nova chave", "Generate new key");
            Add("api_token_missing", "(token não encontrado — inicie o roteador primeiro)", "(token not found — start the router first)");
            Add("api_help_opencode", "No aplicativo de conversa, escolha o provedor ZENTRA Manager e cole esta chave no campo 'Chave de API do ZENTRA Manager'.", "In the chat application, choose the ZENTRA Manager provider and paste this key into the 'ZENTRA Manager API key' field.");
            Add("api_help_legacy", "Se allow_legacy_key estiver ativo no providers.json, a chave 'local' também funciona, mas o token acima é o recomendado.", "If allow_legacy_key is enabled in providers.json, the 'local' key also works, but the token above is recommended.");
            Add("api_copy_failed", "Não consegui copiar para a área de transferência.", "Could not copy to the clipboard.");
            Add("api_rotate_confirm", "Isso vai gerar uma nova chave e invalidar a antiga. Seus clientes (OpenCode, Goose, Cline, etc.) vão precisar da nova chave para continuar funcionando. A chave antiga fica apenas na memória e não é gravada em disco. Continuar?", "This will generate a new key and invalidate the old one. Your clients (OpenCode, Goose, Cline, etc.) will need the new key to keep working. The old key stays in memory only and is not written to disk. Continue?");
            Add("api_rotate_success", "Nova chave gerada. A chave antiga foi descartada da memória. Atualize a chave de API nos clientes que você usa (OpenCode, Goose, Cline, etc.) ou use Sincronizar.", "New key generated. The old key was discarded from memory. Update the API key in the clients you use (OpenCode, Goose, Cline, etc.) or use Sync.");
            Add("api_rotate_router_fail", "Falha ao reiniciar o roteador. A chave antiga foi restaurada. Use 'Reparar conexão' para tentar de novo.", "Failed to restart the router. The old key was restored. Use 'Repair connection' to try again.");
            Add("api_sync_opencode", "Atualizar lista de modelos no aplicativo de conversa", "Update model list in chat application");
            Add("api_sync_ok", "Lista atualizada ({0} modelos). Chave atualizada para o token atual do roteador. Reinicie o aplicativo de conversa para ver.", "List updated ({0} models). Key updated to the router's current token. Restart the chat application to see it.");
            Add("api_sync_failed", "Não foi possível atualizar a lista do aplicativo de conversa: {0}", "Could not update the chat application list: {0}");
            Add("data_folder", "Pasta de dados:", "Data folder:");
            Add("browse", "Procurar…", "Browse…");
            Add("data_folder_help", "Guarda provedores, estado e logs. Atualizações do aplicativo nunca apagam essa pasta.", "Stores providers, state, and logs. Application updates never erase this folder.");
            Add("logs_enabled", "Ativar logs de diagnóstico neste computador", "Enable diagnostic logs on this computer");
            Add("logs_help", "Desativado por padrão. Registra região, ação, nome do provedor, HTTP e causa. Nunca grava chaves, tokens ou conversas. O envio é sempre manual.", "Disabled by default. Records area, action, provider name, HTTP, and cause. Never stores keys, tokens, or conversations. Sending is always manual.");
            Add("open_logs", "Abrir pasta de logs", "Open logs folder");
            Add("clear_session", "Limpar eventos desta sessão", "Clear this session's events");
            Add("auto_update", "Buscar e instalar atualizações automaticamente", "Check for and install updates automatically");
            Add("updates_help", "Pacotes exigem versão, HTTPS e SHA-256. A atualização substitui somente o programa; provedores, chaves, idioma e logs são preservados.", "Packages require a version, HTTPS, and SHA-256. Updates replace only the program; providers, keys, language, and logs are preserved.");
            Add("check_now", "Verificar agora", "Check now");
            Add("update_not_configured", "O canal de atualização será ativado quando o repositório oficial for publicado.", "The update channel will be enabled when the official repository is published.");
            Add("update_latest", "Você já está na versão mais recente ({0}).", "You are already on the latest version ({0}).");
            Add("update_found", "Nova versão {0} encontrada. O pacote será verificado e instalado; o aplicativo reabrirá.", "New version {0} found. The package will be verified and installed; the application will reopen.");
            Add("update_downloading", "Baixando e verificando a atualização {0}…", "Downloading and verifying update {0}…");
            Add("update_failed", "Atualização não instalada: {0}", "Update not installed: {0}");
            Add("update_ready", "Atualização verificada. O aplicativo será reiniciado para concluir.", "Update verified. The application will restart to finish.");
            Add("settings_saved", "Configurações salvas.", "Settings saved.");
            Add("data_migrated", "Dados copiados para a nova pasta. O arquivo anterior foi preservado.", "Data copied to the new folder. The previous file was preserved.");
            Add("shortcut_desktop_ok", "Atalho da área de trabalho criado.", "Desktop shortcut created.");
            Add("shortcut_desktop_off", "Atalho da área de trabalho removido.", "Desktop shortcut removed.");
            Add("shortcut_taskbar_ok", "Pedido de fixação enviado ao Windows.", "Taskbar pin request sent to Windows.");
            Add("shortcut_taskbar_failed", "O Windows não permitiu fixar automaticamente. Você pode usar o menu do aplicativo e escolher Fixar na barra de tarefas.", "Windows did not allow automatic pinning. You can use the application menu and choose Pin to taskbar.");
            Add("report_saved", "Relatório filtrado salvo em: {0}", "Filtered report saved to: {0}");
            Add("report_title", "Salvar relatório de diagnóstico", "Save diagnostic report");

            Add("connection_title", "Conectar ao aplicativo de conversa", "Connect to chat application");
            Add("connection_intro", "Escolha a configuração automática de um cliente detectado ou use os dados universais de API OpenAI.", "Choose automatic configuration for a detected client or use the universal OpenAI API details.");
            Add("goose_auto", "Configuração automática — cliente detectado: Goose", "Automatic configuration — client detected: Goose");
            Add("goose_auto_legacy", "Configuração automática — cliente compatível detectado", "Automatic configuration — compatible client detected");
            Add("no_client_detected", "Nenhum cliente conhecido detectado", "No known client detected");
            Add("no_client_help", "Use o botão abaixo para copiar os dados de conexão e colar manualmente em qualquer aplicativo com API OpenAI.", "Use the button below to copy the connection details and paste them manually into any OpenAI API application.");
            Add("generic_openai", "Outro aplicativo compatível com API OpenAI", "Another OpenAI API-compatible application");
            Add("api_reserve_route", "Rota direta de reserva", "Direct reserve route");
            Add("api_reserve_route_btn", "Adicionar rota direta de reserva", "Add direct reserve route");
            Add("api_reserve_route_help", "Adiciona um provedor direto no aplicativo de conversa como reserva se o ZENTRA router quebrar. Só provedores com chave em variável de ambiente são suportados.", "Adds a direct provider in the chat application as a backup if the ZENTRA router fails. Only providers with key in environment variable are supported.");
            Add("api_reserve_route_not_env", "Não suportado para reserva direta (usa login automático do Kilo).", "Not supported for direct reserve (uses Kilo automatic login).");
            Add("api_reserve_route_added", "Rota direta adicionada. Se o ZENTRA parar, abra o aplicativo de conversa e troque o modelo para {0}/{1}.", "Direct route added. If ZENTRA stops, open the chat application and switch model to {0}/{1}.");
            Add("api_reserve_route_updated", "Rota direta atualizada (não duplicada).", "Direct route updated (not duplicated).");
            Add("api_reserve_route_failed", "Falha ao adicionar rota direta: {0}", "Failed to add direct route: {0}");
            Add("api_limits_title", "Limites de contexto por modelo", "Context limits per model");
            Add("api_limits_context", "Contexto (tokens)", "Context (tokens)");
            Add("api_limits_output", "Saida (tokens)", "Output (tokens)");
            Add("api_limits_save", "Salvar limites", "Save limits");
            Add("api_limits_help", "Zero significa nao especificar (usa o default do aplicativo de conversa). Valores maiores que o limite real do provedor podem causar erro.", "Zero means unspecified (uses chat application default). Values above the provider's real limit may cause errors.");
            Add("connect_selected", "Conectar automaticamente", "Connect automatically");
            Add("start_router", "Iniciar roteador", "Start router");
            Add("copy_details", "Copiar dados de conexão", "Copy connection details");
            Add("openai_details", "URL base: http://127.0.0.1:{0}/v1\nModelo: auto\nChave local: local\n\nEsses dados funcionam em aplicativos que aceitam um endpoint OpenAI personalizado. O roteador precisa estar no ar.", "Base URL: http://127.0.0.1:{0}/v1\nModel: auto\nLocal key: local\n\nThese details work in applications that accept a custom OpenAI endpoint. The router must be running.");
            Add("connect_success", "Conectado como ZENTRA API. Feche e reabra o aplicativo de conversa para ele recarregar o provedor.", "Connected as ZENTRA API. Close and reopen the chat application so it reloads the provider.");
            Add("connect_failure", "Não foi possível concluir a conexão: {0}", "Could not complete the connection: {0}");
            Add("copied", "Dados copiados. Cole-os nas configurações do aplicativo de conversa.", "Details copied. Paste them into the chat application's settings.");
            Add("router_started", "Roteador iniciado e respondendo na porta {0}.", "Router started and responding on port {0}.");
            Add("reopen_chat", "Se o aplicativo já estava aberto, reinicie-o para concluir.", "If the application was already open, restart it to finish.");

            Add("save_before_settings", "Salve ou descarte as alterações da cadeia antes de mudar a pasta de dados ou o idioma.", "Save or discard the chain changes before changing the data folder or language.");
            Add("close_unsaved", "Há alterações não salvas. Deseja sair sem salvar?", "There are unsaved changes. Do you want to exit without saving?");
            Add("fatal_title", AppInfo.Nome + " — erro inesperado", AppInfo.Nome + " — unexpected error");
            Add("fatal_message", "Ocorreu um erro inesperado. Um evento filtrado foi preparado no relatório de diagnóstico.\n\n{0}", "An unexpected error occurred. A filtered event was prepared in the diagnostic report.\n\n{0}");

            Add("repair", "Reparar conexão", "Repair connection");
            Add("tip_repair", "Verifica roteador, porta, token, provedores e aplicativo de conversa, e corrige o que for seguro.", "Checks router, port, token, providers and chat app, and fixes what is safe.");
            Add("repair_title", "Reparar conexão", "Repair connection");
            Add("repair_intro", "Abaixo está o que foi verificado. Nada é alterado sem a sua confirmação.", "Below is what was checked. Nothing changes without your confirmation.");
            Add("repair_recheck", "Verificar de novo", "Check again");
            Add("repair_undo", "Desfazer último reparo", "Undo last repair");
            Add("repair_confirmation_title", "Confirmar reparo", "Confirm repair");
            Add("repair_unknown_program", "outro programa", "another program");
            Add("repair_failed", "Não foi possível concluir o reparo. {0}", "Could not complete the repair. {0}");
            Add("repair_undo_ok", "Último reparo desfeito.", "Last repair undone.");
            Add("repair_nothing_to_fix", "Tudo certo: não há nada seguro para corrigir automaticamente.", "All good: there is nothing safe to fix automatically.");
            Add("repair_limits", "O aplicativo não corrige chave de provedor inválida, provedor fora do ar nem falta de internet.", "The app cannot fix an invalid provider key, an offline provider or a missing internet connection.");
            Add("repair_step_next", "Próximo passo: edite o provedor e use Testar este, ou Testar todos.", "Next step: edit the provider and use Test this, or Test all.");
            Add("check_router_running_ok", "O roteador está rodando.", "The router is running.");
            Add("check_router_running_fail", "O roteador está parado.", "The router is stopped.");
            Add("check_port_ok", "A porta {0} está livre para o roteador.", "Port {0} is free for the router.");
            Add("check_port_occupied", "A porta {0} está em uso pelo programa {1}. Ele não será encerrado.", "Port {0} is in use by program {1}. It will not be stopped.");
            Add("check_health_ok", "O roteador responde no endereço local.", "The router answers on the local address.");
            Add("check_health_fail", "O roteador não responde no endereço local.", "The router does not answer on the local address.");
            Add("check_token_ok", "A chave do roteador existe e é válida.", "The router token exists and is valid.");
            Add("check_token_bad", "A chave do roteador está ausente ou inválida.", "The router token is missing or invalid.");
            Add("check_chain_ok", "Há pelo menos um provedor com chave disponível.", "At least one provider has an available key.");
            Add("check_chain_nokey", "Falta chave em todos os provedores da cadeia.", "Every provider in the chain is missing its key.");
            Add("check_chain_empty", "Nenhum provedor ativo na cadeia.", "There is no active provider in the chain.");
            Add("check_client_ok", "O aplicativo de conversa está apontado para o endereço e a porta certos.", "The chat app points to the right address and port.");
            Add("check_client_stale", "O aplicativo de conversa está com endereço, porta ou chave desatualizados.", "The chat app has an outdated address, port or key.");
            Add("check_client_wrongport", "O aplicativo de conversa está usando a porta {0}, mas o roteador usa a porta {1}.", "The chat app uses port {0}, but the router uses port {1}.");
            Add("check_client_none", "Nenhum aplicativo de conversa compatível foi encontrado.", "No compatible chat application was found.");
            Add("check_keep_ok", "O roteador está configurado para ficar sempre no ar (iniciar com o Windows e guardião).", "The router is set to stay always on (start with Windows and guardian).");
            Add("check_keep_off", "O roteador pode ficar parado depois de fechar o aplicativo, porque não usa o início com o Windows.", "The router may stay stopped after closing the app, because start with Windows is off.");
            Add("check_http_ok", "O roteador aceitou a chave usada pelo aplicativo de conversa.", "The router accepted the key used by the chat app.");
            Add("check_http_401", "O roteador recusou a chave do cliente (código 401: chave errada ou ausente).", "The router refused the client key (code 401: wrong or missing key).");
            Add("check_http_403", "O roteador recusou o pedido do cliente (código 403: endereço ou origem não permitida).", "The router refused the client request (code 403: address or origin not allowed).");
            Add("check_http_other", "O roteador respondeu código {0} ao cliente.", "The router answered code {0} to the client.");
            Add("check_http_unreachable", "Não deu para testar o acesso do cliente porque o roteador não responde.", "Could not test client access because the router does not answer.");
            Add("repair_act_start", "Iniciar o roteador", "Start the router");
            Add("repair_act_start_confirm", "O roteador será iniciado na porta {0}. Continuar?", "The router will start on port {0}. Continue?");
            Add("repair_done_start", "Roteador iniciado.", "Router started.");
            Add("repair_act_changeport", "Trocar para a porta livre {0} e atualizar o cliente", "Switch to free port {0} and update the client");
            Add("repair_act_changeport_confirm", "O roteador passará para a porta livre {0}. A configuração e o cliente de conversa serão atualizados (com cópia .bak). O programa que usa a porta {1} não será encerrado. Outros programas configurados com a porta {1} deixarão de conectar até serem apontados para a nova porta {0}. Continuar?", "The router will move to free port {0}. The configuration and chat client will be updated (with a .bak copy). The program using port {1} will not be stopped. Other programs configured with port {1} will stop connecting until they are pointed to the new port {0}. Continue?");
            Add("repair_done_changeport", "Porta alterada para {0} e cliente atualizado.", "Port changed to {0} and client updated.");
            Add("repair_act_token", "Gerar nova chave do roteador e atualizar o cliente", "Generate a new router token and update the client");
            Add("repair_act_token_confirm", "O roteador será reiniciado com uma nova chave, e o cliente de conversa será atualizado. O token novo será gravado em texto simples no arquivo de configuração do cliente, quando existir. Continuar?", "The router will restart with a new token, and the chat client will be updated. The new token will be written in plain text to the client's configuration file, when present. Continue?");
            Add("repair_done_token", "Nova chave gerada e cliente atualizado.", "New token generated and client updated.");
            Add("repair_act_resync", "Reescrever o cliente de conversa", "Rewrite the chat client");
            Add("repair_act_resync_confirm", "O endereço, a porta e a chave do provedor ZENTRA no cliente serão reescritos (com cópia .bak). Isso inclui gravar o token do roteador em texto simples no arquivo de configuração do cliente, quando existir. Outros provedores não serão alterados. Continuar?", "The address, port and key of the ZENTRA provider in the client will be rewritten (with a .bak copy). This includes writing the router token in plain text to the client's configuration file, when present. Other providers will not be changed. Continue?");
            Add("repair_done_resync", "Cliente de conversa atualizado.", "Chat client updated.");
            Add("repair_act_always", "Manter o roteador sempre no ar", "Keep the router always on");
            Add("repair_act_always_confirm", "Será criada a tarefa do Windows ZENTRA Router, com um guardião que sobe o roteador de novo se ele cair. Continuar?", "The Windows task ZENTRA Router will be created, with a guardian that starts the router again if it stops. Continue?");
            Add("repair_done_always", "Roteador sempre no ar ativado.", "Always-on router enabled.");

            Add("ok", "OK", "OK");
            Add("yes", "Sim", "Yes");
            Add("no", "Não", "No");
            Add("settings_appearance", "Aparência", "Appearance");
            Add("theme_label", "Tema:", "Theme:");
            Add("theme_dark", "Escuro (padrão)", "Dark (default)");
            Add("theme_light", "Claro", "Light");
            Add("theme_custom", "Personalizado", "Custom");
            Add("theme_help", "O tema escuro é o padrão. O tema personalizado usa o fundo, o texto e o destaque escolhidos abaixo.", "The dark theme is the default. The custom theme uses the background, text, and accent colors chosen below.");
            Add("theme_background", "Cor de fundo:", "Background color:");
            Add("theme_text", "Cor do texto:", "Text color:");
            Add("theme_accent", "Cor de destaque:", "Accent color:");
            Add("theme_restore", "Restaurar padrão", "Restore defaults");
            Add("theme_choose_background", "Escolher cor de fundo", "Choose background color");
            Add("theme_choose_text", "Escolher cor do texto", "Choose text color");
            Add("theme_choose_accent", "Escolher cor de destaque", "Choose accent color");
            Add("theme_contrast_warning", "Contraste {0}:1 entre texto e fundo (o recomendado é 4,5:1 ou mais).", "Contrast {0}:1 between text and background (4.5:1 or more is recommended).");
            Add("theme_contrast_warning_accent", "Contraste {0}:1 entre o texto e o destaque (o recomendado é 4,5:1 ou mais).", "Contrast {0}:1 between text and accent (4.5:1 or more is recommended).");
            Add("theme_contrast_title", "Contraste baixo", "Low contrast");
            Add("theme_contrast_save_confirm", "O contraste das cores personalizadas está em {0}:1, abaixo de 4,5:1. Deseja continuar?", "The custom color contrast is {0}:1, below 4.5:1. Do you want to continue?");
            Add("api_rotate_router_fail_lost", "Falha ao reiniciar o roteador e não foi possível restaurar a chave antiga. Gere uma nova chave com 'Reparar conexão'.", "Failed to restart the router and the old key could not be restored. Generate a new key with 'Repair connection'.");
            Add("settings_integrations", "Integrações", "Integrations");
            Add("integration_status_detected", "detectado", "detected");
            Add("integration_status_not_detected", "não detectado", "not detected");
            Add("integration_status_synced", "sincronizado", "synced");
            Add("integration_status_unknown", "desconhecido", "unknown");
            Add("integration_col_app", "App", "App");
            Add("integration_col_status", "Status", "Status");
            Add("integration_col_actions", "Ações", "Actions");
            Add("integration_diff", "Ver diff", "View diff");
            Add("integration_sync", "Sincronizar", "Sync");
            Add("integration_revert", "Desfazer", "Revert");
            Add("integration_sync_all", "Sincronizar todos os apps detectados", "Sync all detected apps");
            Add("integration_add_unknown", "Adicionar aplicativo desconhecido…", "Add unknown application…");
            Add("integration_no_apps", "Nenhum aplicativo detectado. Use 'Adicionar aplicativo desconhecido…' para cadastrar um.", "No application detected. Use 'Add unknown application…' to register one.");
            Add("integration_diff_title", "Pré-visualização da sincronização", "Sync preview");
            Add("integration_diff_empty", "Sem alterações a aplicar.", "No changes to apply.");
            Add("integration_sync_ok", "Sincronizado: {0}.", "Synced: {0}.");
            Add("integration_sync_failed", "Falha ao sincronizar {0}: {1}", "Failed to sync {0}: {1}");
            Add("integration_revert_ok", "Restaurado o backup mais recente de {0}.", "Restored the latest backup of {0}.");
            Add("integration_revert_none", "Nenhum backup para desfazer em {0}.", "No backup to revert for {0}.");
            Add("integration_custom_saved", "Aplicativo cadastrado em {0}.", "Application registered at {0}.");
            Add("integration_custom_title", "Adicionar aplicativo desconhecido", "Add unknown application");
            Add("integration_custom_name", "Nome do aplicativo:", "Application name:");
            Add("integration_custom_path", "Caminho do arquivo de configuração:", "Configuration file path:");
            Add("integration_limits_title", "Limites de contexto por modelo", "Context limits per model");
            Add("integration_limits_context", "Contexto (tokens)", "Context (tokens)");
            Add("integration_limits_output", "Saída (tokens)", "Output (tokens)");
            Add("integration_limits_save", "Salvar limites", "Save limits");
            Add("integration_limits_help", "Zero significa não especificar (usa o padrão do aplicativo de conversa). Valores acima do limite real do provedor podem causar erro.", "Zero means unspecified (uses chat application default). Values above the provider's real limit may cause errors.");
            Add("integration_limits_saved", "Limites salvos.", "Limits saved.");
            Add("integration_limits_exceeds", "O valor excede o limite real do provedor ({0} tokens).", "The value exceeds the provider's real limit ({0} tokens).");
            Add("show_tooltips", "Mostrar dicas ao passar o mouse", "Show hover tips");
            Add("col_capabilities", "Capacidades", "Capabilities");
            Add("cap_text", "Texto", "Text");
            Add("cap_image", "Imagem", "Image");
            Add("cap_tools", "Ferramentas", "Tools");
            Add("tip_capabilities_plain", "Este provedor responde só texto. Para aceitar imagens, marque 'Aceita imagens' ao editar o provedor e sincronize o OpenCode.", "This provider answers text only. To accept images, check 'Accepts images' when editing the provider and sync OpenCode.");
            Add("tip_capabilities_vision", "Este provedor aceita imagens. O roteador só o escolhe quando a mensagem contém imagem.", "This provider accepts images. The router only picks it when the message contains an image.");
            Add("provider_capabilities", "Capacidades", "Capabilities");
            Add("provider_images", "Aceita imagens", "Accepts images");
            Add("provider_tools", "Aceita ferramentas", "Accepts tools");
            Add("tip_provider_capabilities", "Marque o que o modelo escolhido realmente aceita. Imagem faz o roteador pular provedores sem visão e o sync do OpenCode liberar o anexo.", "Check what the chosen model truly accepts. Image makes the router skip non-vision providers and the OpenCode sync allow attachments.");
            Add("provider_key_invalid", "Chave rejeitada pelo provedor (HTTP {0}). Gere uma nova chave no painel do provedor e salve aqui.", "Key rejected by the provider (HTTP {0}). Generate a new key in the provider panel and save it here.");
            Add("chains_title", "Cadeias por especialidade (roteamento por assunto)", "Specialty chains (routing by topic)");
            Add("chains_providers", "Provedores desta cadeia (a ordem da lista é a ordem de tentativa)", "Providers in this chain (list order is the attempt order)");
            Add("chains_name_label", "Nome (ex.: code, music, redacao):", "Name (e.g. code, music, writing):");
            Add("chains_new", "Nova", "New");
            Add("chains_save", "Salvar cadeia", "Save chain");
            Add("chains_remove", "Remover", "Remove");
            Add("chains_help", "Peça model: <nome da cadeia> no cliente. Para uso normal, use model: auto (cadeia padrão).", "Request model: <chain name> in the client. For normal use, use model: auto (default chain).");
            Add("chains_saved", "Cadeia salva.", "Chain saved.");
            Add("chains_removed", "Cadeia removida.", "Chain removed.");
            Add("chains_invalid_name", "Use apenas letras minúsculas, números, hífen e sublinhado no nome da cadeia.", "Use only lowercase letters, digits, hyphen and underscore in the chain name.");
            Add("chains_no_providers", "Marque pelo menos um provedor para a cadeia.", "Check at least one provider for the chain.");
            Add("chains_select", "Selecione uma cadeia ou crie uma nova.", "Select a chain or create a new one.");
            Add("chains_exist", "Já existe uma cadeia com esse nome.", "A chain with that name already exists.");
        }

        private static void Add(string key, string pt, string en)
        {
            Pt[key] = pt; En[key] = en;
        }

        public static string T(string key, params object[] args)
        {
            Dictionary<string, string> dict = AppSettings.Current != null && AppSettings.Current.Language == Idioma.Ingles ? En : Pt;
            string value;
            if (!dict.TryGetValue(key, out value)) value = "#" + key + "#";
            try { return args == null || args.Length == 0 ? value : string.Format(value, args); }
            catch { return value; }
        }

        public static bool Validate(out string error)
        {
            error = "";
            foreach (string key in Pt.Keys)
            {
                if (!En.ContainsKey(key)) error += "Missing EN: " + key + "\n";
                else if (string.IsNullOrWhiteSpace(Pt[key]) || string.IsNullOrWhiteSpace(En[key])) error += "Empty: " + key + "\n";
            }
            foreach (string key in En.Keys) if (!Pt.ContainsKey(key)) error += "Missing PT: " + key + "\n";
            return error.Length == 0;
        }

        public static int KeyCount { get { return Pt.Count; } }
    }
}
