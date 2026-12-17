// Autoteste sem janela. Nao altera o providers.json real; usa arquivos temporarios.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace ZentraManager
{
    public static class SelfTests
    {
        private static StringBuilder output;
        private static bool ok = true;

        public static int Run()
        {
            output = new StringBuilder(); ok = true;
            output.AppendLine(AppInfo.Nome + " selftest " + AppInfo.Versao);
            try
            {
                string i18nError;
                Check("translation_catalog", I18n.Validate(out i18nError) && I18n.KeyCount > 100, i18nError + " keys=" + I18n.KeyCount);
                Check("terms_pt", ContainsAll(Legal.Terms(Idioma.Portugues), "GPLv3", "Studio SSQ", "DESATIVADOS", "primeira versão"), "required legal notices");
                Check("terms_en", ContainsAll(Legal.Terms(Idioma.Ingles), "GPLv3", "Studio SSQ", "DISABLED", "first version"), "required legal notices");
                Check("default_logs_off", !AppSettings.Current.LogsEnabled, "factory default must be false in isolated test home");
                Check("default_lifecycle_off", !AppSettings.Current.CloseRouterOnExit && !AppSettings.Current.KeepInTray && !AppSettings.Current.StartWithWindows, "router keeps running on close, no tray, no auto-start by default");
                Check("theme_default_dark", AppSettings.Current.Theme == TemaApp.Escuro, "missing theme key defaults to dark");
                TestTheme();
                TestRoundtrip();
                TestCredentialPreservation();
                TestSettingsUi();
                TestSanitizerAndLogging();
                TestRouterToken();
                TestOpenCodeSync();
                TestOpenCodeAdapter();
                TestCapabilitiesChains();
                TestCapabilitiesStore();
                TestModelCapabilities();
                TestUpdateScopeAndRecovery();
                TestUpdatePreservation();
                TestBridge();
                TestRouterAutomation();
                TestConnectionRepair();
                Check("version_comparison", UpdateManager.CompareVersions("1.0.0.2", "1.0.0.1") > 0, "four-part versions");
                output.AppendLine(ok ? "RESULT: PASS" : "RESULT: FAIL");
            }
            catch (Exception ex)
            {
                ok = false; output.AppendLine("FATAL: " + Diagnostics.Sanitize(ex.ToString())); output.AppendLine("RESULT: FAIL");
            }
            try { Directory.CreateDirectory(AppPaths.Root); File.WriteAllText(Path.Combine(AppPaths.Root, "selftest.txt"), output.ToString(), new UTF8Encoding(false)); } catch { }
            return ok ? 0 : 3;
        }

        private static bool ContainsAll(string text, params string[] values)
        {
            if (string.IsNullOrEmpty(text)) return false;
            foreach (string value in values) if (!text.Contains(value)) return false;
            return true;
        }

        private static void Check(string name, bool condition, string detail)
        {
            if (!condition) ok = false;
            output.AppendLine((condition ? "[PASS] " : "[FAIL] ") + name + (string.IsNullOrEmpty(detail) ? "" : " | " + Diagnostics.Sanitize(detail)));
        }

        private static void TestTheme()
        {
            string path = AppPaths.SettingsFile;
            Directory.CreateDirectory(AppPaths.Root);
            try
            {
                File.WriteAllText(path, "{\"language\":\"pt-BR\"}", new UTF8Encoding(false));
                AppSettings.Load();
                bool missingDark = AppSettings.Current.Theme == TemaApp.Escuro;
                File.WriteAllText(path, "{\"theme\":\"light\"}", new UTF8Encoding(false));
                AppSettings.Load();
                bool light = AppSettings.Current.Theme == TemaApp.Claro;
                File.WriteAllText(path, "{\"theme\":\"custom\",\"theme_custom_background\":\"#101418\",\"theme_custom_text\":\"#F0F0F0\",\"theme_custom_accent\":\"#3366CC\"}", new UTF8Encoding(false));
                AppSettings.Load();
                bool custom = AppSettings.Current.Theme == TemaApp.Personalizado
                    && AppSettings.Current.ThemeCustomBackground == "#101418"
                    && AppSettings.Current.ThemeCustomText == "#F0F0F0"
                    && AppSettings.Current.ThemeCustomAccent == "#3366CC";
                Check("theme_load_variants", missingDark && light && custom, "missing key -> dark; light and custom read from settings.json");

                AppSettings s = new AppSettings();
                s.Theme = TemaApp.Personalizado;
                s.ThemeCustomBackground = "#112233";
                s.ThemeCustomText = "#EEEEEE";
                s.ThemeCustomAccent = "#AA5500";
                s.Save();
                AppSettings r = AppSettings.Load();
                bool roundtrip = r.Theme == TemaApp.Personalizado && r.ThemeCustomBackground == "#112233"
                    && r.ThemeCustomText == "#EEEEEE" && r.ThemeCustomAccent == "#AA5500";
                Check("theme_roundtrip", roundtrip, "theme and custom colors saved and loaded exactly");
            }
            finally
            {
                try { if (File.Exists(path)) File.Delete(path); } catch { }
                AppSettings.Load();
                Ui.ApplySettingsTheme();
            }

            Ui.SetTheme(TemaApp.Escuro, "", "", "");
            double dark = MinMainContrast();
            Ui.SetTheme(TemaApp.Claro, "", "", "");
            double lightContrast = MinMainContrast();
            Ui.ApplySettingsTheme();
            Check("theme_dark_contrast", dark >= 4.5, "lowest main pair=" + dark.ToString("0.00") + ":1");
            Check("theme_light_contrast", lightContrast >= 4.5, "lowest main pair=" + lightContrast.ToString("0.00") + ":1");
        }

        private static double MinMainContrast()
        {
            Color[][] pairs = new Color[][]
            {
                new Color[] { Ui.Ink, Ui.Background },
                new Color[] { Ui.Muted, Ui.Background },
                new Color[] { Ui.Ink, Ui.Panel },
                new Color[] { Ui.Ink, Ui.Field },
                new Color[] { Ui.OnAccent, Ui.Blue },
                new Color[] { Ui.Success, Ui.Background },
                new Color[] { Ui.Error, Ui.Background },
                new Color[] { Ui.Warning, Ui.Background },
                new Color[] { Ui.Ink, Ui.Selection },
                new Color[] { Ui.Ink, Ui.AltRow }
            };
            double min = double.MaxValue;
            foreach (Color[] pair in pairs)
            {
                double ratio = Ui.ContrastRatio(pair[0], pair[1]);
                if (ratio < min) min = ratio;
            }
            return min;
        }

        private static void TestRoundtrip()
        {
            ConfigStore a = new ConfigStore();
            a.Cadeia.Add(new Provider { Id = "teste", BaseUrl = "https://example.com/${TEST_ID}/v1/chat/completions", Model = "modelo-\"x\"", KeySource = "env:TEST_KEY" });
            a.Desativados.Add(new Provider { Id = "antigo", BaseUrl = "https://old.example/v1/chat/completions", Model = "old", KeySource = "env:OLD_KEY" });
            string temp = Path.Combine(AppPaths.Root, "selftest-roundtrip.json");
            File.WriteAllText(temp, a.GerarJson(), new UTF8Encoding(false));
            ConfigStore b = ConfigStore.Carregar(temp);
            Check("config_roundtrip_chain_disabled", a.Equivalent(b), "chain=1 disabled=1 special characters preserved");
            File.Delete(temp);
            if (File.Exists(AppPaths.ProvidersFile))
            {
                ConfigStore current = ConfigStore.Carregar(AppPaths.ProvidersFile);
                string generated = Path.Combine(AppPaths.Root, "selftest-current.json");
                File.WriteAllText(generated, current.GerarJson(), new UTF8Encoding(false));
                ConfigStore reread = ConfigStore.Carregar(generated);
                Check("current_config_lossless", current.Equivalent(reread), "real file was not modified");
                File.Delete(generated);
            }
        }

        private static void TestSettingsUi()
        {
            ConfigStore c = new ConfigStore();
            c.Cadeia.Add(new Provider { Id = "groq", Model = "m1", BaseUrl = "https://example.com/v1/chat/completions", KeySource = "env:X", SupportsImages = false, SupportsTools = true });
            c.Cadeia.Add(new Provider { Id = "gemini", Model = "m2", BaseUrl = "https://example.com/v1/chat/completions", KeySource = "env:X", SupportsImages = true });
            c.Cadeias["code"] = new List<string>(new string[] { "groq", "gemini" });
            using (SettingsForm f = new SettingsForm(c))
            {
                // A propriedade Visible so reflete o estado real depois que o
                // formulario existe como janela; mostra sem roubar a tela.
                f.ShowInTaskbar = false; f.Opacity = 0; f.Show();
                TabControl tabs = f.Controls.Find("tabsSettings", true)[0] as TabControl;
                tabs.SelectedTab = tabs.TabPages["tabSettingsUpdates"];
                DataGridView scope = f.Controls.Find("gridUpdateScope", true)[0] as DataGridView;
                Check("settings_update_scope_grid", scope != null && scope.Rows.Count == 4 && scope.Rows[0].Cells[1].Value is bool, "update scope grid builds with boolean cells");

                Button advancedUpdate = f.Controls.Find("btnAdvancedUpdate", true)[0] as Button;
                bool updateHiddenByDefault = advancedUpdate != null && !scope.Visible;
                MethodInfo onClickUpdate = typeof(Button).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic);
                onClickUpdate.Invoke(advancedUpdate, new object[] { EventArgs.Empty });
                bool updateVisibleWhenOn = scope.Visible;
                onClickUpdate.Invoke(advancedUpdate, new object[] { EventArgs.Empty });
                Check("settings_advanced_update_toggle", updateHiddenByDefault && updateVisibleWhenOn && !scope.Visible, "advanced update options hidden by default and shown only when enabled");

                DataGridView limits = f.Controls.Find("gridLimits", true)[0] as DataGridView;
                Check("settings_limits_grid", limits != null && limits.Columns["colLimitModel"] != null && limits.Columns["colLimitModel"].ReadOnly
                    && limits.Columns["colLimitContext"] != null && limits.Columns["colLimitOutput"] != null, "limits grid with read-only model column");

                tabs.SelectedTab = tabs.TabPages["tabSettingsApi"];
                DataGridView caps = f.Controls.Find("gridCapabilities", true)[0] as DataGridView;
                Button advancedCaps = f.Controls.Find("btnAdvancedCaps", true)[0] as Button;
                bool capsHiddenByDefault = advancedCaps != null && !caps.Visible;
                MethodInfo onClickCaps = typeof(Button).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic);
                onClickCaps.Invoke(advancedCaps, new object[] { EventArgs.Empty });
                bool capsVisibleWhenOn = caps.Visible;
                onClickCaps.Invoke(advancedCaps, new object[] { EventArgs.Empty });
                Check("settings_capabilities_advanced", capsHiddenByDefault && capsVisibleWhenOn && !caps.Visible
                    && caps != null && caps.Columns["colCapProvider"] != null && caps.Columns["colCapProvider"].ReadOnly
                    && caps.Columns["colCapModel"] != null && caps.Columns["colCapModel"].ReadOnly
                    && caps.Columns["colCapImages"] != null && caps.Columns["colCapTools"] != null, "capabilities grid is advanced/optional with read-only provider/model columns");

                ListBox chains = f.Controls.Find("lstChains", true)[0] as ListBox;
                TextBox name = f.Controls.Find("txtChainName", true)[0] as TextBox;
                CheckedListBox clb = f.Controls.Find("clbChainProviders", true)[0] as CheckedListBox;
                Button newBtn = f.Controls.Find("btnChainNew", true)[0] as Button;
                if (chains.Items.Count == 0) chains.Items.Add("code");
                chains.SelectedIndex = 0;
                MethodInfo onClick = typeof(Button).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic);
                onClick.Invoke(newBtn, new object[] { EventArgs.Empty });
                Check("settings_new_chain_clears_selection", chains.SelectedIndex == -1 && name.Text.Length == 0 && clb.CheckedItems.Count == 0,
                    "new chain clears previous chain selection, name and checks");

                bool expandOk = f.Controls.Find("btnLimitsExpand", true).Length == 1 && f.Controls.Find("btnCapsExpand", true).Length == 1
                    && f.Controls.Find("btnChainsExpand", true).Length == 1 && f.Controls.Find("btnLimitsDefaults", true).Length == 1
                    && f.Controls.Find("btnLimitsApplyAll", true).Length == 1 && f.Controls.Find("btnAdvancedCaps", true).Length == 1;
                Check("settings_expand_and_defaults_buttons", expandOk, "expand and default buttons present for limits, capabilities and chains");
            }
        }

        private static void TestCredentialPreservation()
        {
            Provider existing = new Provider { Id = "groq", BaseUrl = "https://api.groq.com/openai/v1/chat/completions", Model = "m", KeySource = "env:ZENTRA_SELFTEST_MISSING_KEY" };
            using (ProviderForm form = new ProviderForm(existing))
            {
                MethodInfo method = typeof(ProviderForm).GetMethod("BuildProvider", BindingFlags.Instance | BindingFlags.NonPublic);
                Provider result = (Provider)method.Invoke(form, null);
                Check("edit_blank_key_preserves_source", result.KeySource == "env:ZENTRA_SELFTEST_MISSING_KEY" && string.IsNullOrEmpty(form.ChaveNova), "no credential rewrite when key field is blank");
            }

            string envName = "ZENTRA_SELFTEST_VISIBLE_KEY";
            string oldProcess = Environment.GetEnvironmentVariable(envName, EnvironmentVariableTarget.Process);
            try
            {
                Environment.SetEnvironmentVariable(envName, "ztest-secret-123", EnvironmentVariableTarget.Process);
                Provider withKey = new Provider { Id = "groq", BaseUrl = "https://api.groq.com/openai/v1/chat/completions", Model = "m", KeySource = "env:" + envName };
                using (ProviderForm form = new ProviderForm(withKey))
                {
                    System.Windows.Forms.TextBox keyBox = form.Controls.Find("txtKey", true)[0] as System.Windows.Forms.TextBox;
                    bool prefilled = keyBox != null && keyBox.Text == "ztest-secret-123" && keyBox.UseSystemPasswordChar;
                    MethodInfo method = typeof(ProviderForm).GetMethod("BuildProvider", BindingFlags.Instance | BindingFlags.NonPublic);
                    Provider same = (Provider)method.Invoke(form, null);
                    Check("edit_key_prefilled_masked", prefilled, "existing key loaded in masked key field");
                    CheckBox showKey = form.Controls.Find("chkShowProviderKey", true)[0] as CheckBox;
                    showKey.Checked = true;
                    bool shown = !keyBox.UseSystemPasswordChar && keyBox.Text == "ztest-secret-123";
                    showKey.Checked = false;
                    Check("edit_key_show_toggle", shown && keyBox.UseSystemPasswordChar, "show/hide key toggle reveals the typed key and masks it again");
                    Check("edit_key_unchanged_preserves_source", same.KeySource == "env:" + envName && string.IsNullOrEmpty(form.ChaveNova), "confirmation without edits keeps the current credential");
                    keyBox.Text = "ztest-secret-456";
                    Provider changed = (Provider)method.Invoke(form, null);
                    Check("edit_key_new_value_pending", changed.KeySource == "env:" + ApiProbe.EnvNamePara("groq") && form.ChaveNova == "ztest-secret-456", "new typed key is marked pending for saving");
                }
            }
            finally
            {
                Environment.SetEnvironmentVariable(envName, oldProcess, EnvironmentVariableTarget.Process);
            }
        }

        private static void TestSanitizerAndLogging()
        {
            const string secret = "fake-secret-XYZ-123456";
            Diagnostics.RememberSecret(secret);
            string raw = "Bearer " + secret + " https://api.cloudflare.com/client/v4/accounts/0123456789abcdef0123456789abcdef/ai/v1 token=abc123456789";
            string safe = Diagnostics.Sanitize(raw);
            Check("sanitize_secrets", !safe.Contains(secret) && !safe.Contains("0123456789abcdef0123456789abcdef") && !safe.Contains("abc123456789") && safe.Contains("REDACTED"), safe);
            AppPaths.EnsureDataFolders();
            string file = Diagnostics.CurrentLogFile;
            if (File.Exists(file)) File.Delete(file);
            AppSettings.Current.LogsEnabled = false;
            Diagnostics.Record("selftest", "disabled", "must not create file");
            Check("logs_off_creates_no_file", !File.Exists(file), "optional logging really disabled");
            AppSettings.Current.LogsEnabled = true;
            Diagnostics.ProviderResult("fake-provider", "fake-model", false, 401, 12, "Bearer " + secret + " invalid");
            string log = File.Exists(file) ? File.ReadAllText(file) : "";
            Check("logs_names_and_errors", log.Contains("fake-provider") && log.Contains("http=401") && log.Contains("test_error"), "provider, HTTP and cause recorded");
            Check("logs_no_sensitive_data", !log.Contains(secret) && log.Contains("REDACTED"), "secret filtered before disk");
            AppSettings.Current.LogsEnabled = false;
        }

        private static void TestRouterToken()
        {
            AppPaths.EnsureDataFolders();
            string path = AppPaths.RouterTokenFile;
            if (File.Exists(path)) File.Delete(path);
            Check("router_token_missing", AppPaths.ReadRouterToken() == "", "missing file returns empty token");
            File.WriteAllText(path, "curto", new UTF8Encoding(false));
            Check("router_token_short", AppPaths.ReadRouterToken() == "", "token shorter than 32 chars is rejected");
            string token = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
            File.WriteAllText(path, "  " + token + "\r\n", new UTF8Encoding(false));
            Check("router_token_read", AppPaths.ReadRouterToken() == token, "whitespace removed; valid token returned without logging");
            File.Delete(path);
        }

        private static void TestOpenCodeSync()
        {
            string root = Path.Combine(AppPaths.Root, "opencode-test");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            Directory.CreateDirectory(root);
            string config = Path.Combine(root, "opencode.json");
            string backup = Path.Combine(root, "backups");
            string original = "{\"$schema\":\"https://opencode.ai/config.json\",\"provider\":{\"zentra\":{\"npm\":\"@ai-sdk/openai-compatible\",\"name\":\"ZENTRA Manager\",\"options\":{\"baseURL\":\"http://127.0.0.1:8765/v1\",\"apiKey\":\"local\"},\"models\":{\"auto\":{\"name\":\"Auto (roteador ZENTRA)\"},\"groq\":{\"name\":\"Groq (via ZENTRA)\"},\"kilo\":{\"name\":\"Kilo (via ZENTRA)\"}},\"extra\":\"keep\"}},\"model\":\"zentra/auto\"}";
            File.WriteAllText(config, original, new UTF8Encoding(false));
            ConfigStore cfg = new ConfigStore();
            cfg.Cadeia.Add(new Provider { Id = "groq", Model = "m", BaseUrl = "https://example.com", KeySource = "env:G" });
            cfg.Cadeia.Add(new Provider { Id = "gemini", Model = "m", BaseUrl = "https://example.com", KeySource = "env:G" });
            cfg.Cadeia.Add(new Provider { Id = "openrouter", Model = "m", BaseUrl = "https://example.com", KeySource = "env:G" });

            OpenCodeSyncResult r = OpenCodeSync.Sync(cfg, config, backup);
            string written = File.Exists(config) ? File.ReadAllText(config, Encoding.UTF8) : "";
            Dictionary<string, object> parsed = new JavaScriptSerializer().DeserializeObject(written) as Dictionary<string, object>;
            Dictionary<string, object> providerMap = parsed != null && parsed.ContainsKey("provider") ? parsed["provider"] as Dictionary<string, object> : null;
            Dictionary<string, object> zentra = providerMap != null && providerMap.ContainsKey("zentra") ? providerMap["zentra"] as Dictionary<string, object> : null;
            Dictionary<string, object> options = zentra != null && zentra.ContainsKey("options") ? zentra["options"] as Dictionary<string, object> : null;
            Dictionary<string, object> models = zentra != null && zentra.ContainsKey("models") ? zentra["models"] as Dictionary<string, object> : null;
            Check("opencode_sync_models", r.Ok && r.Count == 4 && models != null && models.Count == 4 && models.ContainsKey("auto") && models.ContainsKey("groq") && models.ContainsKey("gemini") && models.ContainsKey("openrouter") && !models.ContainsKey("kilo"), "auto plus one entry per provider; removed provider is dropped");
            Check("opencode_sync_preserves_rest", parsed != null && Convert.ToString(parsed["model"]) == "zentra/auto" && Convert.ToString(parsed["$schema"]) == "https://opencode.ai/config.json" && options != null && Convert.ToString(options["apiKey"]) == "local" && Convert.ToString(options["baseURL"]) == "http://127.0.0.1:8765/v1" && Convert.ToString(zentra["extra"]) == "keep", "model, schema, options and extra fields untouched");
            Check("opencode_sync_backup", r.BackupPath.Length > 0 && File.Exists(Path.Combine(r.BackupPath, "opencode.json")), "backup created before writing");

            string broken = "{ not valid json";
            File.WriteAllText(config, broken, new UTF8Encoding(false));
            int before = Directory.GetDirectories(backup).Length;
            OpenCodeSyncResult bad = OpenCodeSync.Sync(cfg, config, backup);
            Check("opencode_sync_invalid_aborts", !bad.Ok && File.ReadAllText(config, Encoding.UTF8) == broken && Directory.GetDirectories(backup).Length == before, "invalid JSON is not overwritten");

            string created = Path.Combine(root, "new", "opencode.json");
            OpenCodeSyncResult fresh = OpenCodeSync.Sync(cfg, created, backup);
            string freshText = File.Exists(created) ? File.ReadAllText(created, Encoding.UTF8) : "";
            Dictionary<string, object> freshRoot = new JavaScriptSerializer().DeserializeObject(freshText) as Dictionary<string, object>;
            Dictionary<string, object> freshProviders = freshRoot != null && freshRoot.ContainsKey("provider") ? freshRoot["provider"] as Dictionary<string, object> : null;
            Dictionary<string, object> freshZentra = freshProviders != null && freshProviders.ContainsKey("zentra") ? freshProviders["zentra"] as Dictionary<string, object> : null;
            Dictionary<string, object> freshOptions = freshZentra != null && freshZentra.ContainsKey("options") ? freshZentra["options"] as Dictionary<string, object> : null;
            Check("opencode_sync_creates_missing", fresh.Ok && fresh.Count == 4 && freshZentra != null && freshOptions != null && Convert.ToString(freshOptions["baseURL"]) == "http://127.0.0.1:" + cfg.Porta + "/v1" && Convert.ToString(freshOptions["apiKey"]) == "local", "missing file is created with the template");
            Directory.Delete(root, true);
        }

        private static void TestOpenCodeAdapter()
        {
            string root = Path.Combine(AppPaths.Root, "adapter-test");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            Directory.CreateDirectory(root);
            string config = Path.Combine(root, "opencode.json");
            string backup = Path.Combine(root, "backups");
            string original = "{\"$schema\":\"https://opencode.ai/config.json\",\"provider\":{\"zentra\":{\"npm\":\"@ai-sdk/openai-compatible\",\"name\":\"ZENTRA Manager\",\"options\":{\"baseURL\":\"http://127.0.0.1:8765/v1\",\"apiKey\":\"local\"},\"models\":{\"auto\":{\"name\":\"Auto (roteador ZENTRA)\"}},\"extra\":\"keep\"}},\"model\":\"zentra/auto\"}";
            File.WriteAllText(config, original, new UTF8Encoding(false));
            ConfigStore cfg = new ConfigStore();
            cfg.Cadeia.Add(new Provider { Id = "groq", Model = "m", BaseUrl = "https://example.com", KeySource = "env:G" });

            OpenCodeAdapter adapter = new OpenCodeAdapter();
            IntegrationPlan plan = adapter.BuildPlan(cfg, config);
            Check("adapter_buildplan_ok", !plan.HasErrors && !string.IsNullOrEmpty(plan.NewContent), "plan built without errors");
            adapter.Apply(plan, backup);
            Check("adapter_apply_ok", !plan.HasErrors && File.Exists(config), "apply wrote the file");

            string written = File.ReadAllText(config, Encoding.UTF8);
            Dictionary<string, object> parsed = new JavaScriptSerializer().DeserializeObject(written) as Dictionary<string, object>;
            Dictionary<string, object> providerMap = parsed != null && parsed.ContainsKey("provider") ? parsed["provider"] as Dictionary<string, object> : null;
            Dictionary<string, object> zentra = providerMap != null && providerMap.ContainsKey("zentra") ? providerMap["zentra"] as Dictionary<string, object> : null;
            Dictionary<string, object> models = zentra != null && zentra.ContainsKey("models") ? zentra["models"] as Dictionary<string, object> : null;
            Check("adapter_zentra_block", zentra != null && models != null && models.ContainsKey("auto") && models.ContainsKey("groq"), "zentra block with auto + provider models");
            Check("adapter_preserves_rest", parsed != null && Convert.ToString(parsed["model"]) == "zentra/auto" && Convert.ToString(parsed["$schema"]) == "https://opencode.ai/config.json", "model and schema preserved");

            adapter.Revert(backup);
            string reverted = File.Exists(config) ? File.ReadAllText(config, Encoding.UTF8) : "";
            Check("adapter_revert_restores", reverted == original, "revert restores original file");
            Directory.Delete(root, true);
        }

        private static bool HasModality(Dictionary<string, object> entry, string kind)
        {
            if (entry == null || !entry.ContainsKey("modalities")) return false;
            Dictionary<string, object> mod = entry["modalities"] as Dictionary<string, object>;
            if (mod == null || !mod.ContainsKey("input")) return false;
            object[] arr = mod["input"] as object[];
            if (arr == null) return false;
            foreach (object o in arr) if (Convert.ToString(o) == kind) return true;
            return false;
        }

        private static void TestCapabilitiesChains()
        {
            string root = Path.Combine(AppPaths.Root, "caps-test");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            Directory.CreateDirectory(root);
            string providers = Path.Combine(root, "providers.json");

            ConfigStore a = new ConfigStore();
            a.Caminho = providers;
            a.Cadeia.Add(new Provider { Id = "groq", Model = "m1", BaseUrl = "https://example.com/v1/chat/completions", KeySource = "env:G", SupportsImages = false, SupportsTools = true });
            a.Cadeia.Add(new Provider { Id = "gemini", Model = "m2", BaseUrl = "https://example.com/v1/chat/completions", KeySource = "env:G", SupportsImages = true, SupportsTools = false });
            a.Cadeias["code"] = new List<string>(new string[] { "groq", "gemini" });
            a.OrchestratorEnabled = true;
            a.Salvar();
            ConfigStore b = ConfigStore.Carregar(providers);
            Check("caps_roundtrip", b.Cadeia.Count == 2 && !b.Cadeia[0].SupportsImages && b.Cadeia[0].SupportsTools && b.Cadeia[1].SupportsImages && !b.Cadeia[1].SupportsTools, "supports_images and supports_tools persisted in providers.json");
            List<string> chain;
            b.Cadeias.TryGetValue("code", out chain);
            Check("chains_roundtrip", chain != null && chain.Count == 2 && chain[0] == "groq" && chain[1] == "gemini", "named chain persisted with order");
            Check("orchestrator_roundtrip", b.OrchestratorEnabled && a.Equivalent(b), "orchestrator_enabled persisted in providers.json and compared in Equivalent");
            Check("caps_equivalent", a.Equivalent(b), "equivalent reads capabilities and chains");
            chain.Reverse();
            Check("caps_equivalent_diff", !a.Equivalent(b), "different chain order is not equivalent");

            File.WriteAllText(providers, "{\"port\":8765,\"chain\":[{\"id\":\"groq\",\"base_url\":\"https://x/v1/chat/completions\",\"model\":\"m\",\"key_source\":\"env:G\"},{\"id\":\"gemini\",\"base_url\":\"https://x/v1/chat/completions\",\"model\":\"m\",\"key_source\":\"env:G\"}],\"disabled\":[],\"cooldown_seconds\":{},\"request_timeout_seconds\":180}", new UTF8Encoding(false));
            ConfigStore legacy = ConfigStore.Carregar(providers);
            Check("caps_legacy_default", legacy.Cadeia.Count == 2 && !legacy.Cadeia[0].SupportsImages && legacy.Cadeia[1].SupportsImages, "legacy providers default: only gemini is image-capable");

            string config = Path.Combine(root, "opencode.json");
            string backup = Path.Combine(root, "backups");
            ConfigStore cfg = new ConfigStore();
            cfg.Cadeia.Add(new Provider { Id = "groq", Model = "m1", BaseUrl = "https://example.com/v1/chat/completions", KeySource = "env:G", SupportsImages = false, SupportsTools = true });
            cfg.Cadeia.Add(new Provider { Id = "gemini", Model = "m2", BaseUrl = "https://example.com/v1/chat/completions", KeySource = "env:G", SupportsImages = true, SupportsTools = false });
            Dictionary<string, ModelLimit> limits = new Dictionary<string, ModelLimit>(StringComparer.OrdinalIgnoreCase);
            limits["gemini"] = new ModelLimit { context = 131072, output = 65536 };
            LimitsStore.Save(limits);
            try
            {
                OpenCodeSyncResult r = OpenCodeSync.Sync(cfg, config, backup);
                Dictionary<string, object> parsed = new JavaScriptSerializer().DeserializeObject(File.Exists(config) ? File.ReadAllText(config, Encoding.UTF8) : "") as Dictionary<string, object>;
                Dictionary<string, object> providerMap = parsed != null && parsed.ContainsKey("provider") ? parsed["provider"] as Dictionary<string, object> : null;
                Dictionary<string, object> zentra = providerMap != null && providerMap.ContainsKey("zentra") ? providerMap["zentra"] as Dictionary<string, object> : null;
                Dictionary<string, object> models = zentra != null && zentra.ContainsKey("models") ? zentra["models"] as Dictionary<string, object> : null;
                Dictionary<string, object> mAuto = models != null && models.ContainsKey("auto") ? models["auto"] as Dictionary<string, object> : null;
                Dictionary<string, object> mGroq = models != null && models.ContainsKey("groq") ? models["groq"] as Dictionary<string, object> : null;
                Dictionary<string, object> mGemini = models != null && models.ContainsKey("gemini") ? models["gemini"] as Dictionary<string, object> : null;
                Check("opencode_modalities", r.Ok && mGemini != null && mGroq != null && HasModality(mGemini, "image") && HasModality(mAuto, "image") && !HasModality(mGroq, "image") && HasModality(mGroq, "text"), "image only on models marked image-capable; auto inherits when any provider supports images");
                Check("opencode_attachment_flag", mGemini != null && mGroq != null && Convert.ToBoolean(mGemini["attachment"]) && !Convert.ToBoolean(mGroq["attachment"]), "attachment flag matches image capability");
                Check("opencode_tool_call_flag", mGroq != null && mGroq.ContainsKey("tool_call") && Convert.ToBoolean(mGroq["tool_call"]) && mGemini != null && mGemini.ContainsKey("tool_call") && !Convert.ToBoolean(mGemini["tool_call"]), "tool_call written explicitly as boolean (true when tools enabled, false otherwise)");
                string nameGemini = mGemini != null && mGemini.ContainsKey("name") ? Convert.ToString(mGemini["name"]) : "";
                string nameGroq = mGroq != null && mGroq.ContainsKey("name") ? Convert.ToString(mGroq["name"]) : "";
                string nameAuto = mAuto != null && mAuto.ContainsKey("name") ? Convert.ToString(mAuto["name"]) : "";
                Check("opencode_name_capabilities", nameGemini.IndexOf(I18n.T("cap_image"), StringComparison.Ordinal) >= 0 && nameGroq.IndexOf(I18n.T("cap_tools"), StringComparison.Ordinal) >= 0 && nameGroq.IndexOf(I18n.T("cap_image"), StringComparison.Ordinal) < 0 && nameAuto.IndexOf(I18n.T("cap_image"), StringComparison.Ordinal) >= 0 && nameAuto.IndexOf(I18n.T("cap_tools"), StringComparison.Ordinal) >= 0, "model display names include visible capabilities: " + nameAuto + " | " + nameGemini + " | " + nameGroq);
                Dictionary<string, object> lim = mGemini != null && mGemini.ContainsKey("limit") ? mGemini["limit"] as Dictionary<string, object> : null;
                Dictionary<string, object> limGroq = mGroq != null && mGroq.ContainsKey("limit") ? mGroq["limit"] as Dictionary<string, object> : null;
                Dictionary<string, object> limAuto = mAuto != null && mAuto.ContainsKey("limit") ? mAuto["limit"] as Dictionary<string, object> : null;
                Check("opencode_limit_model", lim != null && Convert.ToInt32(lim["context"]) == 131072 && Convert.ToInt32(lim["output"]) == 65536, "configured model limit written to opencode.json");
                Check("opencode_limit_defaults", limGroq != null && Convert.ToInt32(limGroq["context"]) == LimitsStore.DefaultContext && Convert.ToInt32(limGroq["output"]) == LimitsStore.DefaultOutput
                    && limAuto != null && Convert.ToInt32(limAuto["context"]) == LimitsStore.DefaultContext && Convert.ToInt32(limAuto["output"]) == LimitsStore.DefaultOutput
                    && LimitsStore.DefaultContext == 200000, "unconfigured models receive 200000/32768 default instead of no limit");
                ModelLimit resolvedZero = LimitsStore.Resolve(0, 0);
                ModelLimit resolvedPartial = LimitsStore.Resolve(-5, 8192);
                Check("limits_resolve_defaults", resolvedZero.context == 200000 && resolvedZero.output == 32768 && resolvedPartial.context == 200000 && resolvedPartial.output == 8192, "zero/negative fields fall back to defaults individually");
                Dictionary<string, ModelLimit> savedLimits = LimitsStore.Load();
                Check("limits_load_normalizes", savedLimits.ContainsKey("gemini") && savedLimits["gemini"].context == 131072 && savedLimits["gemini"].output == 65536, "limits.json roundtrip keeps valid values");
            }
            finally
            {
                try { if (File.Exists(LimitsStore.FilePath)) File.Delete(LimitsStore.FilePath); } catch { }
                try { Directory.Delete(root, true); } catch { }
            }
        }

        private static void TestCapabilitiesStore()
        {
            string capPath = CapabilitiesStore.FilePath;
            string backup = File.Exists(capPath) ? File.ReadAllText(capPath, Encoding.UTF8) : null;
            string root = Path.Combine(AppPaths.Root, "caps-store-test");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            Directory.CreateDirectory(root);
            try
            {
                Dictionary<string, ModelCapabilities> store = new Dictionary<string, ModelCapabilities>(StringComparer.OrdinalIgnoreCase);
                store["gemini-2.5-pro"] = new ModelCapabilities { images = true, audio = true, video = true, pdf = true, tools = true };
                CapabilitiesStore.Save(store);
                Dictionary<string, ModelCapabilities> loaded = CapabilitiesStore.Load();
                Check("caps_store_roundtrip", loaded.ContainsKey("gemini-2.5-pro") && loaded["gemini-2.5-pro"].images && loaded["gemini-2.5-pro"].audio && loaded["gemini-2.5-pro"].video && loaded["gemini-2.5-pro"].pdf && loaded["gemini-2.5-pro"].tools, "capabilities.json saved and loaded per model");

                Provider gem = new Provider { Id = "gemini", Model = "gemini-2.5-pro", SupportsImages = false, SupportsAudio = false, SupportsVideo = false, SupportsPdf = false, SupportsTools = false };
                ModelCapabilities eff = CapabilitiesStore.EffectiveForProvider(loaded, gem);
                Check("caps_store_overrides_provider", eff.images && eff.audio && eff.video && eff.pdf && eff.tools, "model entry in capabilities.json overrides stale provider flags");

                Provider llava = new Provider { Id = "groq", Model = "llava-1.5-7b", SupportsImages = false };
                ModelCapabilities auto = CapabilitiesStore.EffectiveForProvider(loaded, llava);
                Check("caps_store_autodetect_model", auto.images, "model without stored entry gets name-based automatic detection");

                store["llava-1.5-7b"] = new ModelCapabilities();
                CapabilitiesStore.Save(store);
                ModelCapabilities forcedOff = CapabilitiesStore.EffectiveForProvider(CapabilitiesStore.Load(), llava);
                Check("caps_store_explicit_false", !forcedOff.images && !forcedOff.tools && !forcedOff.audio && !forcedOff.video && !forcedOff.pdf, "saved unchecked capabilities override heuristics without legacy inheritance");

                ConfigStore cfg = new ConfigStore();
                cfg.Cadeia.Add(gem);
                Provider disabled = new Provider { Id = "gemini", Model = "gemini-2.5-pro" };
                cfg.Desativados.Add(disabled);
                CapabilitiesStore.ApplyToConfig(cfg, CapabilitiesStore.Load());
                Check("caps_store_apply_config", gem.SupportsImages && gem.SupportsAudio && disabled.SupportsPdf && disabled.SupportsTools, "capabilities applied to providers.json chain and disabled lists");

                // Sync do OpenCode usa o store mesmo quando o provedor em memoria esta desatualizado.
                ConfigStore oc = new ConfigStore();
                oc.Porta = 8765;
                oc.Cadeia.Add(new Provider { Id = "gemini", Model = "gemini-2.5-pro", BaseUrl = "https://x/v1/chat/completions", KeySource = "env:G", SupportsImages = false });
                Dictionary<string, ModelCapabilities> restored = new Dictionary<string, ModelCapabilities>(StringComparer.OrdinalIgnoreCase);
                restored["gemini-2.5-pro"] = new ModelCapabilities { images = true, audio = true, video = true, pdf = true, tools = true };
                CapabilitiesStore.Save(restored);
                string config = Path.Combine(root, "opencode.json");
                string backupRoot = Path.Combine(root, "backups");
                OpenCodeSyncResult sr = OpenCodeSync.Sync(oc, config, backupRoot);
                Dictionary<string, object> parsed = new JavaScriptSerializer().DeserializeObject(File.Exists(config) ? File.ReadAllText(config, Encoding.UTF8) : "") as Dictionary<string, object>;
                Dictionary<string, object> providerMap = parsed != null && parsed.ContainsKey("provider") ? parsed["provider"] as Dictionary<string, object> : null;
                Dictionary<string, object> zentra = providerMap != null && providerMap.ContainsKey("zentra") ? providerMap["zentra"] as Dictionary<string, object> : null;
                Dictionary<string, object> models = zentra != null && zentra.ContainsKey("models") ? zentra["models"] as Dictionary<string, object> : null;
                Dictionary<string, object> mGemini = models != null && models.ContainsKey("gemini") ? models["gemini"] as Dictionary<string, object> : null;
                Check("caps_store_opencode_sync", sr.Ok && HasModality(mGemini, "image") && HasModality(mGemini, "audio") && HasModality(mGemini, "video") && HasModality(mGemini, "pdf") && mGemini != null && Convert.ToBoolean(mGemini["tool_call"]), "OpenCode modalities follow capabilities.json");
            }
            finally
            {
                try { if (backup != null) File.WriteAllText(capPath, backup, new UTF8Encoding(false)); else if (File.Exists(capPath)) File.Delete(capPath); } catch { }
                try { Directory.Delete(root, true); } catch { }
            }
        }

        private static ModelItem FindModel(ListaModelos list, string id)
        {
            foreach (ModelItem m in list.Itens) if (string.Equals(m.Id, id, StringComparison.OrdinalIgnoreCase)) return m;
            return null;
        }

        private static void TestModelCapabilities()
        {
            Idioma oldLang = AppSettings.Current.Language;
            AppSettings.Current.Language = Idioma.Portugues;
            try
            {
                // Formato OpenRouter/OpenAI-compativel: architecture + supported_parameters + contexto
                string openrouter = "{\"data\":[" +
                    "{\"id\":\"acme/vision-x\",\"name\":\"Vision X\",\"architecture\":{\"input_modalities\":[\"text\",\"image\"],\"output_modalities\":[\"text\"]},\"supported_parameters\":[\"tools\",\"temperature\"],\"context_length\":131072,\"top_provider\":{\"max_completion_tokens\":8192}}," +
                    "{\"id\":\"acme/text-only\",\"architecture\":{\"input_modalities\":[\"text\"]},\"supported_parameters\":[\"temperature\"],\"context_length\":4096}," +
                    "{\"id\":\"acme/embedder\",\"architecture\":{\"input_modalities\":[\"text\",\"image\"]}}]}";
                ListaModelos r = Modelos.ParseCatalog(openrouter);
                ModelItem vx = FindModel(r, "acme/vision-x");
                ModelItem tx = FindModel(r, "acme/text-only");
                Check("models_parse_filters_and_count", r.Itens.Count == 2 && vx != null && tx != null, "embeddings excluded; count=" + r.Itens.Count);
                Check("models_parse_openrouter_metadata", vx != null && tx != null && vx.SupportsImages && vx.SupportsTools && !vx.SupportsAudio && !vx.SupportsVideo && !vx.SupportsPdf && vx.ContextLength == 131072 && vx.OutputLength == 8192 && tx != null && !tx.SupportsImages && !tx.SupportsTools && tx.ContextLength == 4096 && !tx.Estimated, "architecture and supported_parameters drive capabilities and limits");
                Check("models_caps_text", vx != null && vx.CapabilityList().Contains("Imagem") && vx.CapabilityList().Contains("Ferramentas") && !vx.CapabilityList().Contains("Áudio"), "capability list text: " + (vx != null ? vx.CapabilityList() : ""));

                // Formato Gemini (models/...) com limites e modalidade declarada
                string gemini = "{\"models\":[" +
                    "{\"name\":\"models/gemini-2.5-pro\",\"displayName\":\"Gemini 2.5 Pro\",\"supportedGenerationMethods\":[\"generateContent\"],\"inputTokenLimit\":1048576,\"outputTokenLimit\":65536,\"modalities\":{\"input\":[\"text\",\"image\"]}}," +
                    "{\"name\":\"models/embedding-001\",\"supportedGenerationMethods\":[\"embedContent\"]}]}";
                ListaModelos g = Modelos.ParseCatalog(gemini);
                ModelItem gm = FindModel(g, "gemini-2.5-pro");
                Check("models_parse_gemini", g.Itens.Count == 1 && gm != null && gm.Name == "Gemini 2.5 Pro" && gm.SupportsImages && gm.ContextLength == 1048576 && gm.OutputLength == 65536, "gemini name normalized, displayName and token limits read");

                // Formato Cloudflare (result) com capabilities booleanas
                string cloudflare = "{\"result\":[{\"id\":\"@cf/meta/llama-3.2-11b-vision-instruct\",\"capabilities\":{\"vision\":true,\"tools\":false},\"context_window\":131072}]}";
                ListaModelos c = Modelos.ParseCatalog(cloudflare);
                ModelItem cf = FindModel(c, "@cf/meta/llama-3.2-11b-vision-instruct");
                Check("models_parse_cloudflare_caps", cf != null && cf.SupportsImages && !cf.SupportsTools && cf.ContextLength == 131072, "capabilities object read for vision and tools");

                // Sem metadados: heuristica pelo nome, marcada como estimada
                string bare = "{\"data\":[{\"id\":\"acme/llava-1.5-7b\"},{\"id\":\"acme/plain-model\"}]}";
                ListaModelos b = Modelos.ParseCatalog(bare);
                ModelItem llava = FindModel(b, "acme/llava-1.5-7b");
                ModelItem plain = FindModel(b, "acme/plain-model");
                Check("models_heuristic_estimated", llava != null && plain != null && llava.SupportsImages && llava.Estimated && !plain.SupportsImages && !plain.SupportsTools && plain.Estimated, "unknown catalog metadata falls back to name heuristics and is flagged as estimated");
            }
            finally { AppSettings.Current.Language = oldLang; }
        }

        private static void TestUpdateScopeAndRecovery()
        {
            string root = Path.Combine(AppPaths.Root, "update-scope-test");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            Directory.CreateDirectory(root);
            Idioma oldLang = AppSettings.Current.Language;
            AppSettings old = AppSettings.Current;
            string oldProvidersPath = AppPaths.ProvidersFile;
            string providersBackupText = File.Exists(oldProvidersPath) ? File.ReadAllText(oldProvidersPath, Encoding.UTF8) : null;
            try
            {
                AppSettings.Current.Language = Idioma.Portugues;
                AppSettings.Current.UpdateResetPreferences = true;
                AppSettings.Current.UpdateResetProviders = false;
                AppSettings.Current.UpdateResyncOpenCode = false;
                AppSettings.Current.Save();
                AppSettings loaded = AppSettings.Load();
                Check("update_scope_roundtrip", loaded.UpdateResetPreferences && !loaded.UpdateResetProviders && !loaded.UpdateResyncOpenCode, "update scope flags persisted in settings.json");
                Check("update_scope_destructive_flag", UpdateManager.HasDestructiveScope(), "destructive scope detected when reset preferences is on");
                string confirm = UpdateManager.BuildConfirmText("1.0.0.99");
                Check("update_confirm_scope_text", confirm.Contains("1.0.0.99") && confirm.Contains(I18n.T("updates_scope_prefs")) && confirm.Contains("restaura os padrões de fábrica") && confirm.Contains(I18n.T("updates_scope_providers")) && confirm.Contains(I18n.T("updates_scope_keep")) && I18n.T("updates_warning").Contains("perder configurações antigas"), "confirmation lists what changes, what is preserved and warning text");
                loaded.UpdateResetPreferences = false;
                loaded.UpdateResetProviders = false;
                loaded.UpdateResyncOpenCode = true;
                loaded.Save();
                Check("update_scope_non_destructive", !UpdateManager.HasDestructiveScope(), "no destructive scope when only program + opencode resync are enabled");

                // Reset de preferencias com backup e preservacao de termos/dados
                AppSettings before = AppSettings.Current;
                before.TermsAcceptedVersion = "9.9";
                before.DataFolder = Path.Combine(root, "data-keep");
                before.Theme = TemaApp.Claro;
                before.LogsEnabled = true;
                before.Save();
                string prefsBak = UpdateManager.ApplyPreferencesReset();
                AppSettings afterReset = AppSettings.Load();
                Check("update_prefs_reset_backup", prefsBak.Length > 0 && File.Exists(prefsBak) && File.ReadAllText(prefsBak, Encoding.UTF8).Contains("data-keep"), "settings.json backup created before reset");
                Check("update_prefs_reset_defaults_keep_terms", !afterReset.LogsEnabled && afterReset.Theme == TemaApp.Escuro && afterReset.AutoUpdate && !afterReset.UpdateResetPreferences && !afterReset.UpdateResetProviders && afterReset.TermsAcceptedVersion == "9.9" && afterReset.DataFolder == Path.Combine(root, "data-keep"), "preferences restored to factory defaults; accepted terms and data folder preserved");

                // Reset de provedores com backup e configuracao de fabrica (usa a pasta de dados atual)
                string providersPath = AppPaths.ProvidersFile;
                string previousProviders = File.Exists(providersPath) ? File.ReadAllText(providersPath, Encoding.UTF8) : null;
                Directory.CreateDirectory(Path.GetDirectoryName(providersPath));
                File.WriteAllText(providersPath, "{\"port\":9999,\"chain\":[],\"disabled\":[],\"cooldown_seconds\":{},\"request_timeout_seconds\":60,\"chains\":{}}", new UTF8Encoding(false));
                string provBak = UpdateManager.ApplyProvidersReset();
                ConfigStore factory = ConfigStore.Carregar(providersPath);
                Check("update_providers_reset_backup", provBak.Length > 0 && File.Exists(provBak) && File.ReadAllText(provBak, Encoding.UTF8).Contains("9999"), "providers.json backup created before reset; bak=" + provBak);
                Check("update_providers_reset_factory", factory.Porta == 8765 && factory.Cadeia.Count == 0, "providers.json restored to factory defaults");
                if (previousProviders != null) File.WriteAllText(providersPath, previousProviders, new UTF8Encoding(false));

                // Recuperacao de providers.json corrompido via .previous e copia .corrupt-*
                string corruptPath = Path.Combine(root, "providers.json");
                string goodPrevious = "{\"port\":8899,\"chain\":[{\"id\":\"gemini\",\"base_url\":\"https://x/v1/chat/completions\",\"model\":\"m\",\"key_source\":\"env:G\"}],\"disabled\":[],\"cooldown_seconds\":{},\"request_timeout_seconds\":90,\"chains\":{}}";
                File.WriteAllText(corruptPath + ".previous", goodPrevious, new UTF8Encoding(false));
                File.WriteAllText(corruptPath, "{ isto nao e json", new UTF8Encoding(false));
                ConfigStore recovered = ConfigStore.Carregar(corruptPath);
                string[] corruptCopies = Directory.GetFiles(root, "providers.json.corrupt-*");
                Check("config_recovers_from_previous", recovered.Porta == 8899 && recovered.Cadeia.Count == 1 && recovered.Cadeia[0].Id == "gemini", "corrupted providers.json recovered from .previous");
                Check("config_corrupt_copy_kept", corruptCopies.Length >= 1, "corrupted file preserved as .corrupt-<timestamp>; count=" + corruptCopies.Length);

                // Sem .previous: nao apaga o arquivo invalido e devolve padrao seguro
                string lonely = Path.Combine(root, "lonely", "providers.json");
                Directory.CreateDirectory(Path.GetDirectoryName(lonely));
                File.WriteAllText(lonely, "{ quebrado", new UTF8Encoding(false));
                ConfigStore safe = ConfigStore.Carregar(lonely);
                Check("config_corrupt_without_previous_safe", safe.Porta == 8765 && safe.Cadeia.Count == 0 && File.Exists(lonely) && File.ReadAllText(lonely, Encoding.UTF8) == "{ quebrado", "no .previous: safe defaults returned and invalid file left untouched");
            }
            finally
            {
                AppSettings.Current = old;
                old.Language = oldLang;
                try { old.Save(); } catch { }
                if (providersBackupText != null) { try { File.WriteAllText(oldProvidersPath, providersBackupText, new UTF8Encoding(false)); } catch { } }
                try { Directory.Delete(root, true); } catch { }
            }
        }

        private static void TestUpdatePreservation()
        {
            string root = Path.Combine(AppPaths.Root, "update-test");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            string staging = Path.Combine(root, "staging"); string target = Path.Combine(root, "target");
            Directory.CreateDirectory(staging); Directory.CreateDirectory(target);
            Directory.CreateDirectory(Path.Combine(staging, "data")); Directory.CreateDirectory(Path.Combine(target, "data"));
            File.WriteAllText(Path.Combine(staging, "app.txt"), "new");
            File.WriteAllText(Path.Combine(target, "app.txt"), "old");
            File.WriteAllText(Path.Combine(staging, "providers.json"), "must-not-copy");
            File.WriteAllText(Path.Combine(target, "providers.json"), "user-config");
            File.WriteAllText(Path.Combine(staging, "data", "providers.json"), "must-not-copy");
            File.WriteAllText(Path.Combine(target, "data", "providers.json"), "user-data");
            UpdateManager.ApplyFiles(staging, target);
            Check("update_replaces_program", File.ReadAllText(Path.Combine(target, "app.txt")) == "new", "program updated");
            Check("update_preserves_root_config", File.ReadAllText(Path.Combine(target, "providers.json")) == "user-config", "legacy config preserved");
            Check("update_preserves_user_data", File.ReadAllText(Path.Combine(target, "data", "providers.json")) == "user-data", "data directory preserved");
            Directory.Delete(root, true);
        }

        private static void TestRouterAutomation()
        {
            string root = Path.Combine(AppPaths.Root, "router-automation-test");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            string desktop = Path.Combine(root, "desktop"); string startup = Path.Combine(root, "startup");
            Directory.CreateDirectory(desktop); Directory.CreateDirectory(startup);

            string stopBefore = RouterAutomation.BuildStopScript(9123);
            Check("stop_script_uses_port", stopBefore.Contains("-Port 9123 *'") && stopBefore.Contains("router.ps1") && stopBefore.Contains("Stop-Process") && !stopBefore.Contains("taskkill") && stopBefore.Contains("zentra-router.bat") && stopBefore.Contains("schtasks /Delete /TN \"ZENTRA Router\" /F"), "stop script kills router powershell for configured port (not PID 4 of HTTP.sys) and can disable auto-start (task + startup script)");
            string startupBefore = RouterAutomation.BuildStartupScript(9123);
            Check("startup_script_hidden_and_standalone", startupBefore.Contains("-WindowStyle Hidden") && startupBefore.Contains("router.ps1") && startupBefore.Contains("-Port 9123") && startupBefore.Contains("-IdleMinutes 0") && startupBefore.Contains("-WatchPid 0"), "startup script runs hidden without owner or idle timeout");

            string taskXml = RouterAutomation.BuildTaskXml(@"C:\Test & Tools\state\router-task.ps1", 9123);
            Check("task_xml_restart_on_failure", taskXml.Contains("<LogonTrigger>") && taskXml.Contains("<RestartOnFailure>") && taskXml.Contains("<Interval>PT1M</Interval>") && taskXml.Contains("<Count>999</Count>") && taskXml.Contains("powershell.exe</Command>") && taskXml.Contains(@"-File ""C:\Test &amp; Tools\state\router-task.ps1"""), "scheduled task XML: logon trigger, restart every 1 minute up to 999 times, hidden powershell running the watchdog script");
            string taskScript = RouterAutomation.BuildTaskScript(9123);
            Check("task_script_keeps_router_alive", taskScript.Contains("router.ps1") && taskScript.Contains("/health") && taskScript.Contains("Start-Process -FilePath $ps") && taskScript.Contains("-WatchPid 0 -IdleMinutes 0") && taskScript.Contains("$port = 9123") && taskScript.Contains("'http://127.0.0.1:' + $port + '/health'"), "watchdog script relaunches router.ps1 hidden when /health fails, with configured port and no owner or idle timeout");
            Check("task_name_defined", RouterAutomation.TaskName == "ZENTRA Router" && RouterAutomation.TaskScriptPath().EndsWith(RouterAutomation.TaskScriptName), "task name for schtasks create/delete and watchdog script path");
            bool oldLogs = AppSettings.Current.LogsEnabled;
            try
            {
                AppSettings.Current.LogsEnabled = false;
                bool offNoFlag = !RouterAutomation.BuildStartupScript(9123).Contains("-EnableLogging") && !RouterAutomation.BuildTaskScript(9123).Contains("-EnableLogging");
                AppSettings.Current.LogsEnabled = true;
                bool onFlag = RouterAutomation.BuildStartupScript(9123).Contains("-EnableLogging") && RouterAutomation.BuildTaskScript(9123).Contains("-EnableLogging");
                Check("automation_logging_flag", offNoFlag && onFlag, "startup and watchdog scripts pass -EnableLogging only when diagnostic logs are enabled");
            }
            finally { AppSettings.Current.LogsEnabled = oldLogs; }

            string on = RouterAutomation.Apply(true, 9123, desktop, startup);
            string stopPath = Path.Combine(desktop, RouterAutomation.StopScriptName);
            string startupPath = Path.Combine(startup, RouterAutomation.StartupScriptName);
            Check("automation_enable_creates_files", on == "ok" && File.Exists(startupPath) && File.Exists(stopPath), "startup and desktop stop scripts created");
            string stopText = File.Exists(stopPath) ? File.ReadAllText(stopPath) : "";
            Check("automation_stop_script_content", stopText.Contains("-Port 9123 *'") && stopText.Contains("Stop-Process"), "desktop script generated with configured port");

            string off = RouterAutomation.Apply(false, 9123, desktop, startup);
            Check("automation_disable_removes_startup_keeps_stop", off == "ok" && !File.Exists(startupPath) && File.Exists(stopPath), "auto-start removed; desktop stop script kept");
            Directory.Delete(root, true);
        }

        private static Dictionary<string, string> Snapshot(string root)
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string f in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
            {
                map[f] = Convert.ToBase64String(File.ReadAllBytes(f));
            }
            return map;
        }

        private static bool SameSnapshot(Dictionary<string, string> a, Dictionary<string, string> b)
        {
            if (a.Count != b.Count) return false;
            foreach (KeyValuePair<string, string> kv in a)
            {
                string other;
                if (!b.TryGetValue(kv.Key, out other) || other != kv.Value) return false;
            }
            return true;
        }

        private static string OpenCodeOption(string json, string provider, string option)
        {
            try
            {
                Dictionary<string, object> root = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
                Dictionary<string, object> providers = root["provider"] as Dictionary<string, object>;
                Dictionary<string, object> prov = providers[provider] as Dictionary<string, object>;
                Dictionary<string, object> options = prov["options"] as Dictionary<string, object>;
                return Convert.ToString(options[option]);
            }
            catch { return ""; }
        }

        private static void TestConnectionRepair()
        {
            string root = Path.Combine(AppPaths.Root, "repair-test");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            string data = Path.Combine(root, "data");
            string backups = Path.Combine(root, "backups");
            Directory.CreateDirectory(data);
            string oldDataFolder = AppSettings.Current.DataFolder;
            AppSettings.Current.DataFolder = data;
            string routerExe = AppPaths.RouterExe;
            int port = 0, busyPort = 0, busyPort2 = 0;
            try
            {
                port = ConnectionProbe.FindFreePort(0);
                if (port == 8765) port = ConnectionProbe.FindFreePort(port);
                ConfigStore cfg = new ConfigStore();
                cfg.Caminho = Path.Combine(data, "providers.json");
                cfg.Porta = port;
                cfg.Cadeia.Add(new Provider { Id = "teste", BaseUrl = "https://example.com/v1/chat/completions", Model = "m", KeySource = "env:ZENTRA_REPAIR_TEST_MISSING_KEY" });
                cfg.Salvar();
                string client = Path.Combine(root, "client", "custom_router.json");
                Directory.CreateDirectory(Path.GetDirectoryName(client));
                File.WriteAllText(client, ChatBridge.Gerar(cfg, routerExe), new UTF8Encoding(false));

                // Diagnostico nao altera nada em disco
                Dictionary<string, string> before = Snapshot(root);
                ConnectionDiagnosis d = ConnectionDoctor.Diagnose(port, cfg.Caminho, data, client);
                Dictionary<string, string> after = Snapshot(root);
                Check("repair_diagnosis_readonly", SameSnapshot(before, after), "diagnosis does not change files on disk");
                Check("repair_diagnosis_eight_checks", d.Checks.Count == 8 && !d.Checks[0].Ok, "all 8 checks present; count=" + d.Checks.Count);
                Check("repair_detect_router_stopped", !d.RouterRunning && !d.HealthOk && d.CanStartRouter, "router stopped detected");
                Check("repair_detect_token_missing", !d.TokenOk && d.CanRegenerateToken, "missing token detected");
                Check("repair_detect_chain_no_key", d.HasChain && !d.HasKey && !d.ChainOk, "missing provider key reported");

                // Porta ocupada por outro processo de teste (o proprio selftest)
                busyPort = ConnectionProbe.FindFreePort(port);
                TcpListener holder = new TcpListener(IPAddress.Loopback, busyPort);
                holder.Start();
                try
                {
                    d = ConnectionDoctor.Diagnose(busyPort, cfg.Caminho, data, client);
                    Check("repair_detect_port_occupied", d.PortOccupiedByOther && d.PortOwnerName.Length > 0 && d.CanChangePort && !d.CanStartRouter, "owner=" + d.PortOwnerName);
                }
                finally { holder.Stop(); }

                // Cliente com porta errada
                int otherPort = ConnectionProbe.FindFreePort(port);
                if (otherPort == busyPort) otherPort = ConnectionProbe.FindFreePort(port);
                cfg.Porta = otherPort;
                File.WriteAllText(client, ChatBridge.Gerar(cfg, routerExe), new UTF8Encoding(false));
                cfg.Porta = port;
                d = ConnectionDoctor.Diagnose(port, cfg.Caminho, data, client);
                Check("repair_detect_client_wrong_port", d.ClientPresent && d.ClientStale && d.ClientReason == "wrong-port" && d.ClientPort == otherPort, "client port mismatch detected");
                Check("repair_conectado_compares_port", !ChatBridge.Conectado(port), "Conectado compares cfg port");

                // Ressincronizacao forcada do cliente: so o provedor zentra muda; .bak criado
                string opencode = Path.Combine(root, "opencode.json");
                string originalOpencode = "{\"provider\":{\"zentra\":{\"options\":{\"baseURL\":\"http://127.0.0.1:1/v1\",\"apiKey\":\"old-key\"}},\"outro\":{\"options\":{\"apiKey\":\"keep-me\"}}},\"model\":\"zentra/auto\"}";
                File.WriteAllText(opencode, originalOpencode, new UTF8Encoding(false));
                ConnectionRepairer repairer = new ConnectionRepairer(port, client, opencode, backups);
                repairer.ForceResyncClient();
                string oc = File.ReadAllText(opencode, Encoding.UTF8);
                Check("repair_resync_client_fixed", OpenCodeOption(oc, "zentra", "baseURL") == "http://127.0.0.1:" + port + "/v1" && OpenCodeOption(oc, "outro", "apiKey") == "keep-me", "zentra baseURL updated; other providers untouched");
                Check("repair_resync_backup", File.Exists(client + ".bak") && Directory.Exists(backups) && Directory.GetDirectories(backups).Length > 0, "client copies saved before rewrite");
                repairer.Undo();
                Check("repair_resync_undo", File.ReadAllText(opencode, Encoding.UTF8) == originalOpencode, "undo restores previous client file");
                repairer.ForceResyncClient();

                // Reparo: iniciar roteador (token criado pelo roteador)
                bool started = repairer.StartRouter();
                d = ConnectionDoctor.Diagnose(port, cfg.Caminho, data, client);
                Check("repair_start_router", started && d.RouterRunning && d.HealthOk, "router started and /health answers");
                Check("repair_token_created", d.TokenOk, "router created a valid token");
                Check("repair_http_accepts_client_key", d.HealthOk && d.HttpStatus == 200 && d.Checks[7].Ok, "router accepts the credential used by the client");
                repairer.ForceResyncClient();
                string token1 = AppPaths.ReadRouterToken();
                string oc2 = File.ReadAllText(opencode, Encoding.UTF8);
                Check("repair_resync_uses_token", token1.Length >= 32 && OpenCodeOption(oc2, "zentra", "apiKey") == token1, "opencode apiKey updated to router token without printing it");

                // Reparo: token novo reinicia o roteador (novo PID) e ele aceita o token novo
                int[] pidsBefore = ConnectionProbe.RouterPids(port, data);
                bool regen = repairer.RegenerateTokenAndResync();
                string token2 = AppPaths.ReadRouterToken();
                int[] pidsAfter = ConnectionProbe.RouterPids(port, data);
                bool restarted = pidsBefore.Length > 0 && pidsAfter.Length > 0;
                if (restarted)
                {
                    foreach (int beforePid in pidsBefore) foreach (int afterPid in pidsAfter) if (beforePid == afterPid) restarted = false;
                }
                d = ConnectionDoctor.Diagnose(port, cfg.Caminho, data, client);
                Check("repair_regenerate_token", regen && token2.Length >= 32 && token2 != token1 && restarted && d.TokenOk && d.HealthOk && d.HttpStatus == 200, "new token generated; router restarted with new PID and accepts the new token");

                // Avisos das confirmacoes: troca de porta e token no opencode.json
                Idioma oldLang = AppSettings.Current.Language;
                AppSettings.Current.Language = Idioma.Portugues;
                bool ptWarn = I18n.T("repair_act_changeport_confirm", 9001, 9000).IndexOf("deixarão de conectar", StringComparison.OrdinalIgnoreCase) >= 0
                    && I18n.T("repair_act_resync_confirm").IndexOf("arquivo de configuração do cliente", StringComparison.OrdinalIgnoreCase) >= 0
                    && I18n.T("repair_act_token_confirm").IndexOf("arquivo de configuração do cliente", StringComparison.OrdinalIgnoreCase) >= 0;
                AppSettings.Current.Language = Idioma.Ingles;
                bool enWarn = I18n.T("repair_act_changeport_confirm", 9001, 9000).IndexOf("will stop connecting", StringComparison.OrdinalIgnoreCase) >= 0
                    && I18n.T("repair_act_resync_confirm").IndexOf("configuration file", StringComparison.OrdinalIgnoreCase) >= 0
                    && I18n.T("repair_act_token_confirm").IndexOf("configuration file", StringComparison.OrdinalIgnoreCase) >= 0;
                AppSettings.Current.Language = oldLang;
                Check("repair_confirm_warnings", ptWarn && enWarn, "port change warns other clients stop connecting; token/resync warn about token in opencode.json (PT and EN)");

                // Reparo: porta ocupada -> troca para porta livre, atualiza config e cliente; outro programa continua
                if (ConnectionProbe.RouterPids(port, data).Length > 0)
                {
                    ConnectionProbe.StopRouterPids(port, data);
                    Thread.Sleep(900);
                }
                busyPort2 = ConnectionProbe.FindFreePort(port);
                TcpListener holder2 = new TcpListener(IPAddress.Loopback, busyPort2);
                holder2.Start();
                try
                {
                    ConfigStore cfgBusy = ConfigStore.Carregar(cfg.Caminho);
                    cfgBusy.Caminho = cfg.Caminho; cfgBusy.Porta = busyPort2; cfgBusy.Salvar();
                    ConnectionRepairer repairer2 = new ConnectionRepairer(busyPort2, client, opencode, backups);
                    int newPort = repairer2.ChangePortAndResync();
                    ConfigStore afterCfg = ConfigStore.Carregar(cfg.Caminho);
                    ConnectionDiagnosis d2 = ConnectionDoctor.Diagnose(newPort, cfg.Caminho, data, client);
                    Check("repair_change_port", newPort > 0 && newPort != busyPort2 && afterCfg.Porta == newPort && File.Exists(cfg.Caminho + ".bak") && d2.ClientReason == "ok", "port changed; config backup created; client resynced");
                    Check("repair_change_port_keeps_other_program", ConnectionProbe.IsPortListening(busyPort2), "other listener still running (never stopped)");
                    repairer2.Undo();
                    ConfigStore undone = ConfigStore.Carregar(cfg.Caminho);
                    Check("repair_change_port_undo", undone.Porta == busyPort2 && ConnectionProbe.IsPortListening(busyPort2), "undo restores previous port");
                }
                finally { holder2.Stop(); }
            }
            finally
            {
                try { if (port > 0) ConnectionProbe.StopRouterPids(port, data); } catch { }
                try { if (busyPort2 > 0) ConnectionProbe.StopRouterPids(busyPort2, data); } catch { }
                Thread.Sleep(500);
                AppSettings.Current.DataFolder = oldDataFolder;
                try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { }
            }
        }

        private static void TestBridge()
        {
            ConfigStore cfg = new ConfigStore(); cfg.Cadeia.Add(new Provider { Id = "gemini", Model = "m", BaseUrl = "https://example.com", KeySource = "env:SECRET" });
            string json = ChatBridge.Gerar(cfg, Path.Combine(AppPaths.BaseDir, "router", "zentra-router.exe"));
            Check("bridge_identity", json.Contains("\"display_name\": \"ZENTRA API\"") && json.Contains("\"name\": \"custom_router\""), "public name ZENTRA API; internal compatibility name preserved");
            Check("bridge_no_credentials", !json.Contains("env:SECRET") && !json.Contains("Bearer"), "only local launcher and model aliases");
        }
    }
}
