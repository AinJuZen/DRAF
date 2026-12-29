// 严父 DRAF · 本机 AI 探测与窗口激活（Scanner）
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace YanFu
{
    static class Scanner
    {
        // 代号 | 显示名 | 进程名（分号分隔）
        static readonly string[][] Catalog = new string[][]
        {
            new string[] { "doubaowork",      "豆包工作",          "DoubaoWork;doubao;Doubao" },
            new string[] { "workbuddy",       "WorkBuddy",         "WorkBuddy;workbuddy;WorkBuddy-app;workbuddy-app" },
            new string[] { "deepseekharness", "DeepSeek Harness",  "DeepSeek Harness;deepseekharness" },
            new string[] { "traecn",          "Trae CN",           "Trae CN;TraeCN" },
            new string[] { "copilotapp",      "Copilot",           "Microsoft Copilot;Copilot" },
            new string[] { "qoder",           "Qoder",             "Qoder CN;Qoder" },
            new string[] { "cursor",          "Cursor",            "Cursor" },
            new string[] { "claudecode",      "Claude",            "Claude;claude" },
            new string[] { "kimi",            "Kimi",              "Kimi;kimi" },
            new string[] { "chatgpt",          "ChatGPT",           "ChatGPT;OpenAI" },
            new string[] { "codex",            "Codex",             "Codex;codex;OpenAI Codex" },
            new string[] { "qwen",             "通义千问",           "通义千问;Qwen" },
            new string[] { "wenxin",           "文心一言",           "文心一言;文心;ERNIE" },
            new string[] { "ollama",           "Ollama",            "Ollama" },
            new string[] { "lmstudio",         "LM Studio",         "LM Studio" },
            new string[] { "windsurf",         "Windsurf",          "Windsurf" },
            new string[] { "zed",              "Zed",               "Zed" },
            new string[] { "gemini",           "Gemini",            "Gemini" }
        };

        // 已安装清单：读注册表 Uninstall，比翻目录靠谱（Copilot 这种装在 厂商\名字 下的目录翻不到）
        static List<string[]> ReadInstalled()
        {
            List<string[]> list = new List<string[]>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            RegistryHive[] hives = new RegistryHive[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser };
            RegistryView[] views = new RegistryView[] { RegistryView.Registry64, RegistryView.Registry32 };
            string sub = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
            foreach (RegistryHive hive in hives)
            {
                foreach (RegistryView view in views)
                {
                    try
                    {
                        using (RegistryKey house = RegistryKey.OpenBaseKey(hive, view))
                        using (RegistryKey k = house.OpenSubKey(sub))
                        {
                            if (k == null) continue;
                            foreach (string name in k.GetSubKeyNames())
                            {
                                try
                                {
                                    using (RegistryKey one = k.OpenSubKey(name))
                                    {
                                        if (one == null) continue;
                                        object dn = one.GetValue("DisplayName");
                                        if (dn == null) continue;
                                        string loc = "";
                                        object l = one.GetValue("InstallLocation");
                                        if (l != null) loc = l.ToString();
                                        string icon = "";
                                        object ic = one.GetValue("DisplayIcon");
                                        if (ic != null) icon = ic.ToString();
                                        string key = dn.ToString() + "\u0001" + loc;
                                        if (!seen.Add(key)) continue;
                                        list.Add(new string[] { dn.ToString(), loc, icon });
                                    }
                                }
                                catch { }
                            }
                        }
                    }
                    catch { }
                }
            }
            return list;
        }

        // MSIX/商店包不一定写 Uninstall 注册表（Codex 就是），
        // 从当前用户的包仓库里补一层「装了但没开」的识别。
        static Dictionary<string, string> ReadAppxInstalled()
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string sub = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(sub))
                {
                    if (k == null) return map;
                    foreach (string name in k.GetSubKeyNames())
                    {
                        string code;
                        if (!IsOfficialOpenAiPackageFullName(name, out code)) continue;
                        if (map.ContainsKey(code)) continue;
                        string dir = "";
                        try
                        {
                            using (RegistryKey one = k.OpenSubKey(name))
                            {
                                if (one != null)
                                {
                                    object v = one.GetValue("PackageRootFolder");
                                    if (v != null) dir = v.ToString();
                                }
                            }
                        }
                        catch { }
                        map[code] = dir;
                    }
                }
            }
            catch { }
            return map;
        }

        // 用户自己加的 AI：记住它的显示名，界面用原名
        // 一句话说明它能干什么（老版本那张图里的灰字）
        static readonly Dictionary<string, string> Blurbs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "doubaowork",      "写东西、改文字、整理资料" },
            { "workbuddy",       "做表格、整文件、跑杂活" },
            { "deepseekharness", "啃难题、复杂推理" },
            { "traecn",          "改代码、修程序" },
            { "copilotapp",      "查资料、轻问答" },
            { "qoder",           "写代码、改工程" },
            { "cursor",          "写代码" },
            { "claudecode",      "写长文、做分析" },
            { "kimi",            "读长文档" },
            { "chatgpt",         "通用问答" },
            { "codex",           "派单、审代码、跑终端" },
            { "qwen",            "中文问答" },
            { "wenxin",          "中文问答" },
            { "ollama",          "本地跑小模型" },
            { "lmstudio",        "本地跑小模型" },
            { "windsurf",        "写代码" },
            { "zed",             "写代码" },
            { "gemini",          "通用问答" }
        };

        public static string Blurb(string code)
        {
            string k = Norm(Canonical(code));
            if (Blurbs.ContainsKey(k)) return Blurbs[k];
            return "自己加的，认得出启动程序";
        }

        // 名单里的是「已适配」，扫出来的陌生进程是「仅识别」
        public static bool Adapted(string code)
        {
            string k = Norm(Canonical(code));
            foreach (string[] row in Catalog) if (Norm(row[0]) == k) return true;
            return false;
        }

        public static void Remember(string code, string display)
        {
            string k = Norm(code);
            if (k.Length == 0) return;
            lock (discoveredLock) discovered[k] = string.IsNullOrEmpty(display) ? code : display;
        }

        public static string Norm(string s)
        {
            return (s ?? "").Trim().ToLowerInvariant().Replace(" ", "");
        }

        public static string DisplayName(string code)
        {
            string k = Norm(code);
            foreach (string[] row in Catalog)
            {
                if (Norm(row[0]) == k || Norm(row[1]) == k) return row[1];
                foreach (string alias in row[2].Split(';'))
                    if (Norm(alias) == k) return row[1];
            }
            lock (discoveredLock) { if (discovered.ContainsKey(k)) return discovered[k]; }
            foreach (Cfg.CustomAgent ca in Cfg.CustomAgents())
                if (Norm(ca.Code) == k && ca.Display.Length > 0) return ca.Display;
            if (k == "doubao") return "豆包";
            if (k == "trae") return "Trae CN";
            return string.IsNullOrEmpty(code) ? "" : code;
        }

        // 代号认不认识：名单里的规范名/显示名/别名、用户自定义、扫到过的、两个历史别名
        public static bool IsKnown(string code)
        {
            string k = Norm(code);
            if (k.Length == 0) return false;
            foreach (string[] row in Catalog)
            {
                if (Norm(row[0]) == k || Norm(row[1]) == k) return true;
                foreach (string alias in row[2].Split(';'))
                    if (Norm(alias) == k) return true;
            }
            foreach (Cfg.CustomAgent ca in Cfg.CustomAgents())
                if (Norm(ca.Code) == k) return true;
            bool seen;
            lock (discoveredLock) seen = discovered.ContainsKey(k);
            return seen || Canonical(code) != k;
            // 历史别名/短名（trae、豆包）仍算认识，但只用于显示，不参与进程匹配
        }

        public static string Canonical(string code)
        {
            string k = Norm(code);
            if (k == "doubao") return "doubaowork";
            if (k == "trae") return "traecn";
            foreach (string[] row in Catalog)
            {
                if (Norm(row[0]) == k || Norm(row[1]) == k) return row[0];
                foreach (string alias in row[2].Split(';'))
                    if (Norm(alias) == k) return row[0];
            }
            // 标题里的短名也要归一（豆包 → doubaowork 等），别只认代号/显示名
            foreach (KeyValuePair<string, string[]> kv in TitleAliases)
                foreach (string t in kv.Value)
                    if (Norm(t) == k) return kv.Key;
            return k;
        }

        // 「像 AI 工具」的判定：只认明确的产品词，保留 agent/warp/bolt/harness，由 IsNonAiUtilityOrProbe 拦截探针/更新器/后台服务/常见非 AI 品牌
        static readonly string[] AiWords = new string[]
        {
            "agent","copilot","cursor","claude","chatgpt","gpt","kimi","qwen","千问","通义","文心","ernie",
            "ollama","lm studio","lmstudio","windsurf","gemini","codeium","cline","aider","continue",
            "trae","qoder","workbuddy","豆包","doubao","deepseek","harness","manus","dify","n8n",
            "coze","扣子","元宝","yuanbao","智谱","chatglm","glm","moonshot","minimax","stepfun",
            "百川","baichuan","codex","warp","devin","bolt","lovable","roo code","kilo code","augment",
            "llm","sider","monica","perplexity","poe","replit","huggingface","comfyui","midjourney",
            "suno","kling","可灵","即梦","海螺","天工","讯飞","星火","通义听悟","kimi chat",
            "grok","antigravity","openclaw","codebuddy","cherry studio","cherrystudio","chatbox","kiro","opencode"
        };

        // 极短英文词（3 字符）只做独立词边界精确匹配，不子串误撞
        static readonly string[] ShortExactAiWords = new string[] { "xai", "jan" };

        static readonly string[] NonAiUtilityTokens = new string[]
        {
            "updater","update","installer","uninstall","crashpad","crashreport","telemetry",
            "service","daemon","broker","monitor","helper","watchdog","probe","selftest","negctl"
        };

        // 常见非 AI 品牌与系统/运行库黑名单（注意：不拦裸 "office"，保留 OfficePLUS Agent）
        static readonly string[] NonAiBrandBlocklist = new string[]
        {
            "nvidia","intel","amd","radeon","geforce","chrome","chromium","microsoft edge","msedge",
            "firefox","steam","epic games","python","nodejs","node.js","npm","pnpm","yarn",
            "cache","temp","driver","runtime","redistributable","vcredist","dotnet",".net",
            "microsoft office","office16","office 365","directx","vulkan","adobe","realtek","aida64",
            "海螺水泥","海螺型材","海螺环保","百川股份","百川能源","星火计划","星火教育",
            "天工开物","天工巧匠","元宝山","元宝区"
        };

        static bool HasNonAscii(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++)
                if (s[i] > 127) return true;
            return false;
        }

        // 中文/非 ASCII 放行 >=2 字（救活 豆包/通义/文心/元宝 等 13+ 两字词）；纯英文维持 >=3（绝不放裸 "ai"）
        static int MinKeywordLen(string k)
        {
            return HasNonAscii(k) ? 2 : 3;
        }

        // 排除测试探针、更新器/后台服务与非 AI 品牌，保留 OfficePLUS Agent 等正常 AI 产品
        public static bool IsNonAiUtilityOrProbe(string name)
        {
            string raw = (name ?? "").Trim();
            if (raw.Length == 0) return true;
            string low = raw.ToLowerInvariant();
            if (Regex.IsMatch(low, @"\Av\d{4,6}_", RegexOptions.CultureInvariant)) return true;
            string n = Norm(raw);
            if (n.EndsWith("svc", StringComparison.OrdinalIgnoreCase)) return true;
            foreach (string tok in NonAiUtilityTokens)
            {
                if (n.IndexOf(tok, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            foreach (string blk in NonAiBrandBlocklist)
            {
                if (low.IndexOf(blk, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                string bn = Norm(blk);
                if (bn.Length >= 4 && n.IndexOf(bn, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        // 注册表里的名字常带版本号、括号后缀（WorkBuddy 5.9.3 / Trae CN (User)），先洗干净
        public static string CleanName(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = Regex.Replace(s, @"[\(\（][^\)\）]*[\)\）]", " ");
            s = Regex.Replace(s, @"\s+v?\d+(\.\d+)+.*$", " ");
            s = Regex.Replace(s, @"\s{2,}", " ").Trim();
            return s;
        }

        public static bool LooksLikeAi(string name)
        {
            if (IsNonAiUtilityOrProbe(name)) return false;
            string n = Norm(name);
            if (n.Length < 2) return false;
            foreach (string w in AiWords)
            {
                string k = Norm(w);
                if (k.Length < MinKeywordLen(k)) continue;
                if (n.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            string low = (name ?? "").Trim().ToLowerInvariant();
            foreach (string sw in ShortExactAiWords)
            {
                if (Regex.IsMatch(low, @"(?<![a-z0-9])" + Regex.Escape(sw) + @"(?![a-z0-9])", RegexOptions.CultureInvariant))
                    return true;
            }
            return false;
        }

        // 名单外发现的，名字存这儿，界面上显示原名
        static Dictionary<string, string> discovered = new Dictionary<string, string>();
        static readonly object discoveredLock = new object();

        public static List<string> Known()
        {
            List<string> list = new List<string>();
            foreach (string[] row in Catalog) list.Add(row[0]);
            return list;
        }

        public static string CodeOfProcess(string processName)
        {
            string n = Norm(processName);
            if (n.Length == 0) return "";
            // 优先级：Catalog > custom_agents
            foreach (string[] row in Catalog)
            {
                foreach (string p in row[2].Split(';'))
                    if (Norm(p) == n) return row[0];
            }
            foreach (Cfg.CustomAgent ca in Cfg.CustomAgents())
            {
                if (ca.ProcessName.Length > 0 && Norm(ca.ProcessName) == n) return ca.Code;
                if (Norm(ca.Code) == n) return ca.Code;
            }
            return "";
        }

        // 同一个进程名可能属于两套产品：Codex 桌面版的进程名和窗口标题都是 ChatGPT，需按精确安装规则区分：
        //   1) 仅校验安装路径中的包名/目录段（MSIX 包目录或系统盘 Program Files 下的官方目录），不按任意子串匹配。
        //   2) 路径不可读（权限不足）时，共享进程名标为歧义返回空串；进程名本身是 Codex CLI 时按进程名识别。
        const string OfficialOpenAiPublisher = "2p2nqsd0c76g0";

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern uint GetLongPathNameW(string lpszShortPath, StringBuilder lpszLongPath, uint cchBuffer);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern int GetPackageFullName(IntPtr hProcess, ref int packageFullNameLength, StringBuilder packageFullName);

        // 校验官方 OpenAI MSIX 包全名：四段 ushort 版本 + 官方发布者 2p2nqsd0c76g0
        // 覆盖真实包族名：OpenAI.Codex / OpenAI.CodexBeta -> codex；OpenAI.ChatGPT-Desktop / OpenAI.ChatGPT -> chatgpt
        public static bool IsOfficialOpenAiPackageFullName(string fullName, out string code)
        {
            code = "";
            if (string.IsNullOrWhiteSpace(fullName)) return false;
            var m = Regex.Match(fullName.Trim(),
                @"\AOpenAI\.(CodexBeta|Codex|ChatGPT-Desktop|ChatGPT)_([0-9]+(?:\.[0-9]+){3})_(?:x64|x86|arm64|neutral)__([a-z0-9]+)\z",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (!m.Success) return false;
            foreach (string part in m.Groups[2].Value.Split('.'))
            {
                ushort value;
                if (!ushort.TryParse(part, out value)) return false;
            }
            if (!string.Equals(m.Groups[3].Value, OfficialOpenAiPublisher, StringComparison.OrdinalIgnoreCase)) return false;
            string prod = m.Groups[1].Value.ToLowerInvariant();
            if (prod == "codex" || prod == "codexbeta") code = "codex";
            else if (prod == "chatgpt-desktop" || prod == "chatgpt") code = "chatgpt";
            else return false;
            return true;
        }

        static string NormalizeProcessPath(string exePath)
        {
            string path = (exePath ?? "").Trim().Replace('/', '\\');
            if (path.StartsWith(@"\\?\", StringComparison.Ordinal) && path.Length > 6 && path[5] == ':')
                path = path.Substring(4);
            if (path.Length > 0 && path.IndexOf('~') >= 0)
            {
                try
                {
                    if (File.Exists(path))
                    {
                        StringBuilder sb = new StringBuilder(1024);
                        uint len = GetLongPathNameW(path, sb, (uint)sb.Capacity);
                        if (len > 0 && len < sb.Capacity) path = sb.ToString();
                    }
                }
                catch { }
            }
            return path;
        }

        static string SystemProgramFilesDrive()
        {
            try
            {
                string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                if (!string.IsNullOrEmpty(pf) && pf.Length >= 2 && pf[1] == ':') return pf.Substring(0, 2);
            }
            catch { }
            return "C:";
        }

        public static string CodeOfProcessPath(string processName, string exePath)
        {
            string n = Norm(processName);
            string path = NormalizeProcessPath(exePath);
            if (path.Length == 0)
            {
                if (n == "codex" || n == "openaicodex") return "codex";   // 进程名就是身份
                if (n == "chatgpt" || n == "openai") return "";            // 路径不可读：不猜
                return CodeOfProcess(processName);
            }
            string byRule = CodeByInstallRule(path);
            if (byRule.Length > 0) return byRule;
            // ChatGPT/OpenAI 进程名在 Codex 与 ChatGPT 间共享：未通过精确安全安装规则一律判歧义，
            // 绝不静默落入 chatgpt（包括 8.3 短路径、伪造发布者、非系统盘 Program Files、非标准目录）
            if (n == "chatgpt" || n == "openai") return "";
            if (path.IndexOf("openai.codex", StringComparison.OrdinalIgnoreCase) >= 0) return "";
            // 路径已知但未命中精确安装规则时，不再按进程名旁路放行（仅在路径不可读分支允许回退）。
            if (n == "codex" || n == "openaicodex") return "";
            return CodeOfProcess(processName);
        }

        // 精确安装规则：
        // 1) MSIX 路径规则仅认系统盘 Program Files\WindowsApps\（迁移到非系统盘的真实 MSIX 进程由 ResolveLiveProcessCode 通过内核 GetPackageFullName 核验），
        //    并强制校验四段 ushort 版本与官方发布者 2p2nqsd0c76g0。
        // 2) 非 MSIX 传统安装仅认系统盘 Program Files / Program Files (x86) 下的官方目录，拒绝非系统盘可写目录伪装。
        static string CodeByInstallRule(string exePath)
        {
            string path = NormalizeProcessPath(exePath);
            if (path.Length == 0) return "";
            if (Regex.IsMatch(path, @"~[0-9]", RegexOptions.CultureInvariant)) return "";

            var msix = Regex.Match(path,
                @"\A([A-Za-z]:)\\Program Files(?: \(x86\))?\\WindowsApps\\([^\\]+)\\app\\(?:ChatGPT|Codex)\.exe\z",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (msix.Success)
            {
                if (!string.Equals(msix.Groups[1].Value, SystemProgramFilesDrive(), StringComparison.OrdinalIgnoreCase)) return "";
                string code;
                return IsOfficialOpenAiPackageFullName(msix.Groups[2].Value, out code) ? code : "";
            }

            var pf = Regex.Match(path,
                @"\A([A-Za-z]:)\\Program Files(?: \(x86\))?\\OpenAI\.(Codex|ChatGPT)\\(?:ChatGPT|Codex)\.exe\z",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (pf.Success)
            {
                if (!string.Equals(pf.Groups[1].Value, SystemProgramFilesDrive(), StringComparison.OrdinalIgnoreCase)) return "";
                return pf.Groups[2].Value.ToLowerInvariant();
            }
            // 官方 npm 分发的 Codex CLI（@openai/codex 包）：需同时满足可信全局前缀与 package.json 包名校验。
            if (IsOfficialNpmCodexPath(path)) return "codex";
            return "";
        }

        // npm / pnpm 分发的 Codex CLI 校验规则（可信前缀 + 路径布局 + package.json 包名校验）：
        //   - 可信前缀来自当前用户/本机实际配置（npm_config_prefix / ~/.npmrc / npm root -g 缓存 300s）及常见官方目录。
        //   - 禁止 ".." 路径段，路径必须位于可信前缀下且以 \node_modules\@openai\codex\ 下的 codex.exe 结尾。
        //   - 若存在 package.json 文件则校验 "name": "@openai/codex"（同名目录直接拒绝，结果按路径+mtime+长度缓存）。
        static readonly object npmPrefixLock = new object();
        static List<string> npmPrefixCache = null;
        static DateTime npmPrefixCacheAt = DateTime.MinValue;

        // 只接受完全限定的绝对路径（盘符+根 或 UNC）。
        // 相对路径被 Path.GetFullPath 按当前工作目录解析，等于凭空造出一个可写目录下的「可信前缀」；
        // "C:foo" 这种盘相对路径同理。
        static bool IsFullyQualifiedPath(string p)
        {
            if (string.IsNullOrEmpty(p)) return false;
            if (p.StartsWith("\\\\", StringComparison.Ordinal)) return true;
            return p.Length >= 3 && p[1] == ':' && (p[2] == '\\' || p[2] == '/');
        }

        static string NormNpmPrefix(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string t = s.Trim().Trim('"').Trim();
            if (t.Length == 0) return "";
            if (!IsFullyQualifiedPath(t)) return "";
            try { t = Path.GetFullPath(t); } catch { return ""; }
            if (!t.EndsWith("\\")) t += "\\";
            return t;
        }

        static List<string> TrustedNpmPrefixes()
        {
            // 整段加锁：并发首次命中时只执行一次 npm root -g，其余线程直接复用缓存
            lock (npmPrefixLock)
            {
                if (npmPrefixCache != null && (DateTime.UtcNow - npmPrefixCacheAt).TotalSeconds < 300) return npmPrefixCache;
                npmPrefixCache = ComputeTrustedNpmPrefixes();
                npmPrefixCacheAt = DateTime.UtcNow;
                return npmPrefixCache;
            }
        }

        static List<string> ComputeTrustedNpmPrefixes()
        {
            List<string> list = new List<string>();
            try
            {
                list.Add(NormNpmPrefix(Environment.GetEnvironmentVariable("npm_config_prefix")));
                list.Add(NormNpmPrefix(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm")));
                list.Add(NormNpmPrefix(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "nodejs")));
                list.Add(NormNpmPrefix(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "nodejs")));
                list.Add(NormNpmPrefix(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "pnpm")));
                list.Add(NormNpmPrefix(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Volta\\lib")));
                try
                {
                    string rc = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".npmrc");
                    if (File.Exists(rc))
                    {
                        foreach (string line in File.ReadAllLines(rc))
                        {
                            string t = line.Trim();
                            if (t.Length == 0 || t.StartsWith("#") || t.StartsWith(";")) continue;
                            int eq = t.IndexOf('=');
                            if (eq <= 0) continue;
                            if (string.Equals(t.Substring(0, eq).Trim(), "prefix", StringComparison.OrdinalIgnoreCase))
                                list.Add(NormNpmPrefix(t.Substring(eq + 1).Trim()));
                        }
                    }
                }
                catch { }
                try
                {
                    string outp = RunNpmRootG();          // 限时执行，保证调用在 ~2s 内返回
                    foreach (string ln in outp.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        string r = ln.Trim();
                        if (r.Length == 0) continue;
                        if (!IsFullyQualifiedPath(r)) continue;   // 忽略相对路径输出，不按 CWD 解析
                        if (r.EndsWith("node_modules", StringComparison.OrdinalIgnoreCase))
                            r = r.Substring(0, r.Length - "node_modules".Length);
                        list.Add(NormNpmPrefix(r));
                    }
                }
                catch { }
                list.RemoveAll(delegate(string s) { return string.IsNullOrEmpty(s); });
            }
            catch { }
            return list;
        }

        // `cmd /c npm root -g` 限时执行与进程树清理：
        // stdout/stderr 交给后台线程并发排空，主线程限时等待；超时后使用 taskkill /T /F 清理整棵进程树，
        // 避免子进程/孙进程继续占用管道导致阻塞（stderr 只排空、不参与前缀判定）。
        static void KillProcessTree(int pid)
        {
            try
            {
                System.Diagnostics.ProcessStartInfo k = new System.Diagnostics.ProcessStartInfo();
                k.FileName = "taskkill.exe";
                k.Arguments = "/T /F /PID " + pid;
                k.UseShellExecute = false;
                k.CreateNoWindow = true;
                k.RedirectStandardOutput = true;
                k.RedirectStandardError = true;
                Process tk = new Process();
                bool joined = false;
                try
                {
                    tk.StartInfo = k;
                    tk.Start();
                    // 两条后台读线程并发排空管道，避免输出超过缓冲区上限时阻塞等待超时。
                    System.Threading.Thread ktOut = new System.Threading.Thread(delegate() { try { tk.StandardOutput.ReadToEnd(); } catch { } });
                    System.Threading.Thread ktErr = new System.Threading.Thread(delegate() { try { tk.StandardError.ReadToEnd(); } catch { } });
                    ktOut.IsBackground = true;
                    ktErr.IsBackground = true;
                    ktOut.Start();
                    ktErr.Start();
                    try { if (!tk.WaitForExit(1000)) tk.Kill(); } catch { }
                    try { tk.WaitForExit(300); } catch { }
                    try { joined = ktOut.Join(500) && ktErr.Join(500); } catch { }
                    if (joined)
                    {
                        // 仅当两条读线程均已退出时才关闭管道，避免关闭仍在读取的流对象
                        try { tk.StandardOutput.Close(); } catch { }
                        try { tk.StandardError.Close(); } catch { }
                    }
                }
                finally
                {
                    if (joined) { try { tk.Dispose(); } catch { } }
                }
            }
            catch { }
        }

        static string RunNpmRootG()
        {
            System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo();
            psi.FileName = "cmd.exe";
            psi.Arguments = "/c npm root -g";
            psi.UseShellExecute = false;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.CreateNoWindow = true;
            using (Process pr = new Process())
            {
                pr.StartInfo = psi;
                try { pr.Start(); } catch { return ""; }
                StringBuilder sb = new StringBuilder();
                System.Threading.ManualResetEvent done = new System.Threading.ManualResetEvent(false);
                int remaining = 2;
                // 两条专用后台线程并发读取 stdout/stderr，既防止管道缓冲区满导致死锁，又不占用 ThreadPool 线程。
                System.Threading.Thread tOut = new System.Threading.Thread(delegate()
                {
                    try { string s = pr.StandardOutput.ReadToEnd(); lock (sb) { sb.Append(s); } } catch { }
                    if (System.Threading.Interlocked.Decrement(ref remaining) == 0) { try { done.Set(); } catch { } }
                });
                System.Threading.Thread tErr = new System.Threading.Thread(delegate()
                {
                    try { pr.StandardError.ReadToEnd(); } catch { }
                    if (System.Threading.Interlocked.Decrement(ref remaining) == 0) { try { done.Set(); } catch { } }
                });
                tOut.IsBackground = true;
                tErr.IsBackground = true;
                tOut.Start();
                tErr.Start();
                if (!done.WaitOne(1500))
                {
                    // pr.Kill() 仅终止 cmd.exe 本身，需通过 taskkill /T /F 清理子进程树
                    try { KillProcessTree(pr.Id); } catch { }
                    try { if (!pr.HasExited) pr.Kill(); } catch { }
                    try { pr.WaitForExit(500); } catch { }
                    // 关闭管道，使阻塞在 ReadToEnd 的后台读线程立即退出
                    try { pr.StandardOutput.Close(); } catch { }
                    try { pr.StandardError.Close(); } catch { }
                    // 先 Join 等待两条读线程退出，确认退出后再释放事件句柄
                    bool joined = false;
                    try { joined = tOut.Join(500) && tErr.Join(500); } catch { }
                    if (joined) { try { done.Dispose(); } catch { } }
                    return "";   // 超时的 sb 可能是残缺输出，不拿来当可信前缀
                }
                try { pr.WaitForExit(300); } catch { }
                // 正常路径同样按 Join 结果门控释放事件句柄
                bool joinedOk = false;
                try { joinedOk = tOut.Join(200) && tErr.Join(200); } catch { }
                if (joinedOk) { try { done.Dispose(); } catch { } }
                lock (sb) { return sb.ToString(); }
            }
        }
        // package.json 校验结果缓存（路径 + mtime + 长度），避免重复读盘。
        static readonly object npmPkgCacheLock = new object();
        static readonly Dictionary<string, string> npmPkgCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        static bool NpmPackageJsonOk(string pj)
        {
            try
            {
                if (Directory.Exists(pj)) return false;      // 同名目录直接拒绝，不视作无文件
                if (!File.Exists(pj)) return true;            // 没有 package.json：不额外要求
                DateTime mt = File.GetLastWriteTimeUtc(pj);
                long len = new FileInfo(pj).Length;
                string key = pj + "|" + mt.Ticks + "|" + len;
                lock (npmPkgCacheLock)
                {
                    string hit;
                    if (npmPkgCache.TryGetValue(key, out hit)) return hit == "1";
                }
                string txt = File.ReadAllText(pj);
                bool ok = Regex.IsMatch(txt, "\"name\"\\s*:\\s*\"@openai/codex\"", RegexOptions.CultureInvariant);
                lock (npmPkgCacheLock)
                {
                    if (npmPkgCache.Count > 64) npmPkgCache.Clear();
                    npmPkgCache[key] = ok ? "1" : "0";
                }
                return ok;
            }
            catch { return false; }
        }

        static bool IsOfficialNpmCodexPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string p = path.Replace('/', '\\');
            // 按路径段检查 ".."，避免误伤含连续点号的合法目录名（如 a..b）
            {
                string[] segs = p.Split(new char[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < segs.Length; i++)
                    if (string.Equals(segs[i], "..", StringComparison.Ordinal)) return false;
            }
            const string marker = @"\node_modules\@openai\codex\";
            if (p.IndexOf(marker, StringComparison.OrdinalIgnoreCase) < 0) return false;
            if (!Regex.IsMatch(p, @"\\node_modules\\@openai\\codex\\(?:.+\\)?codex\.exe\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) return false;
            bool underPrefix = false;
            foreach (string pfx in TrustedNpmPrefixes())
            {
                if (pfx.Length > 0 && p.StartsWith(pfx, StringComparison.OrdinalIgnoreCase)) { underPrefix = true; break; }
            }
            // 仅信任 TrustedNpmPrefixes() 中的当前用户与本机 npm 前缀，不放行其他用户目录
            if (!underPrefix) return false;
            int at = p.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (at >= 0)
            {
                string pkgDir = p.Substring(0, at + marker.Length);
                string pj = pkgDir + "package.json";
                // 使用缓存校验 package.json（按路径 + mtime + 长度），避免重复读盘
                if (!NpmPackageJsonOk(pj)) return false;
            }
            return true;
        }

        // 实机优先取内核可验证的 MSIX PackageFullName（不依赖路径字符串伪装）
        public static string TryProcessPackageFullName(Process p)
        {
            if (p == null) return "";
            try
            {
                IntPtr h = p.Handle;
                if (h == IntPtr.Zero) return "";
                int len = 0;
                int rc = GetPackageFullName(h, ref len, null);
                // ERROR_INSUFFICIENT_BUFFER = 122
                if (rc != 122 || len <= 0 || len > 1024) return "";
                StringBuilder sb = new StringBuilder(len);
                rc = GetPackageFullName(h, ref len, sb);
                if (rc == 0) return sb.ToString();
            }
            catch { }
            return "";
        }

        // 实机运行扫描与窗口激活统一入口：先核验内核包身份，再走规范路径规则；
        // 若进程位于任何 WindowsApps 路径下却无内核包身份（非 MSIX 伪造进程），一律拒绝返回空串。
        static string ResolveLiveProcessCode(Process p, string pname, out string ppath)
        {
            ppath = "";
            string nameCode = CodeOfProcess(pname);
            if (nameCode == "chatgpt" || nameCode == "codex")
            {
                ppath = TryProcessPath(p);
                string pkgFull = TryProcessPackageFullName(p);
                if (pkgFull.Length > 0)
                {
                    string pkgCode;
                    return IsOfficialOpenAiPackageFullName(pkgFull, out pkgCode) ? pkgCode : "";
                }
                if (ppath.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) >= 0) return "";
                return CodeOfProcessPath(pname, ppath);
            }
            return nameCode;
        }

        // 取进程映像路径：MainModule 在权限不足/进程退出时会抛异常，失败返回空
        public static string TryProcessPath(Process p)
        {
            if (p == null) return "";
            try
            {
                if (p.MainModule != null) return NormalizeProcessPath(p.MainModule.FileName ?? "");
            }
            catch { }
            return "";
        }

        public class Found
        {
            public string Code = "";
            public string Process = "";
            public string ExePath = "";
            public bool Running;
            public bool Installed;
            public string InstallPath = "";
            public List<string> DataPaths = new List<string>();
            public bool AutoDiscovered;
            public bool PendingConfirm;
            public string Source = "";
        }

        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);
        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT rect);
        [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h, ref WINDOWPLACEMENT placement);
        // 仅保留当前激活链路实际使用的 Win32 窗口 API 声明
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc cb, IntPtr param);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder text, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextLength(IntPtr h);
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32.dll", EntryPoint = "GetWindowLong")] static extern int GetWindowLong32(IntPtr h, int index);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr64(IntPtr h, int index);
        delegate bool EnumWindowsProc(IntPtr h, IntPtr param);

        const int GwlExStyle = -20;        // GWL_EXSTYLE
        const int WsExToolWindow = 0x00000080;
        const int GwOwner = 4;

        // 32 位系统上没有 GetWindowLongPtrW，用 GetWindowLong 兜底
        static IntPtr GetWindowLongPtrSafe(IntPtr h, int index)
        {
            try
            {
                if (IntPtr.Size == 8) return GetWindowLongPtr64(h, index);
                return new IntPtr(GetWindowLong32(h, index));
            }
            catch { return IntPtr.Zero; }
        }

        // WS_EX_TOOLWINDOW：托盘气泡、辅助小窗，属性上就不是主窗
        static bool IsToolWindow(IntPtr h)
        {
            IntPtr ex = GetWindowLongPtrSafe(h, GwlExStyle);
            if (ex == IntPtr.Zero) return false;
            return (ex.ToInt64() & WsExToolWindow) != 0;
        }

        struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
        struct POINT { public int X; public int Y; }
        struct WINDOWPLACEMENT
        {
            public int length;
            public int flags;
            public int showCmd;
            public POINT ptMinPosition;
            public POINT ptMaxPosition;
            public RECT rcNormalPosition;
        }

        public class WindowTarget
        {
            public IntPtr Handle;
            public int Pid;
            public string ProcessName = "";
            public string ExePath = "";
            public string Title = "";
            public long Area;
            public int Width;          // 区分主窗与碎片小窗，仅看面积不够
            public int Height;
            public bool Tool;          // WS_EX_TOOLWINDOW
        }

        // 标题回退的来源：只认终端，不认 IDE。
        // IDE 的窗口标题通常是正在编辑的文档名或项目名，不能当作程序身份。
        // 终端的标题是「正在跑的命令」，还剩一线可能，但也只能当线索，不自动切。
        static readonly HashSet<string> TerminalProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "windowsterminal","wt","openconsole","conhost","cmd","powershell","pwsh","bash","wsl",
            "mintty","alacritty","wezterm","wezterm-gui","tabby","conemu","conemuc","hyper","terminus"
        };

        // IDE：只作「已知开发进程」，不再参与标题识别。
        static readonly HashSet<string> IdeProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "code","code-insiders","codeinsiders","cursor","trae","traecn","qoder","qodercn",
            "windsurf","zed","sublime_text","devenv",
            "idea64","pycharm64","webstorm64","goland64","clion64","rider64","studio64",
            "datagrip64","phpstorm64","rubymine64"
        };

        static readonly HashSet<string> DevProcesses = Union(TerminalProcesses, IdeProcesses);

        static HashSet<string> Union(HashSet<string> a, HashSet<string> b)
        {
            HashSet<string> s = new HashSet<string>(a, StringComparer.OrdinalIgnoreCase);
            foreach (string x in b) s.Add(x);
            return s;
        }

        // 标题里可能出现的短名（Catalog 显示名覆盖不到的）。
        // 只给 BringToFront 用，不参与“在不在运行”的检测。
        // GPT 很宽（GPT-4、GPTs 都会中），将来若用于检测要先收紧
        static readonly Dictionary<string, string[]> TitleAliases =
            new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "doubaowork", new string[] { "豆包" } },
            { "deepseekharness", new string[] { "DeepSeek" } },
            { "chatgpt", new string[] { "GPT" } }
        };

        // 把某个 AI 的窗口顶到最前；找不到返回 false。
        // 只做一次性激活：最小化先还原，不置顶、不抢焦点循环、不自动粘贴、不发消息。
        public static bool BringToFront(string code)
        {
            string reason;
            return BringToFront(code, out reason);
        }

        // reason 给界面用：没窗口 / 多个窗口无法唯一定位 / 只有标题线索 / Windows 拒绝切前台
        public static bool BringToFront(string code, out string reason)
        {
            reason = "";
            string canon = Canonical(code);

            List<WindowTarget> targets = WindowsOfCode(canon);
            if (targets.Count > 0)
            {
                // 只认「正常主窗」：工具窗、附属弹窗、不可见、零面积、碎片小窗都排掉。
                // 排完正好一个才动它；还剩多个就是用户自己开了好几个窗，让用户自己点。
                List<WindowTarget> normal = NormalWindows(targets);
                if (normal.Count == 1)
                {
                    string detail = "";
                    if (ActivateTarget(normal[0], out detail)) return true;
                    reason = detail.Length > 0 ? detail : "Windows 没允许切到前台";
                    return false;
                }
                if (normal.Count == 0)
                {
                    reason = "只找到 " + targets.Count + " 个小窗口（" + DescribeTargets(targets) + "），没法替你选";
                    return false;
                }
                reason = "找到 " + normal.Count + " 个窗口（" + DescribeTargets(normal) + "），没法替你选，手动点开要的那个";
                return false;
            }

            // 终端里跑的 AI 进程名对不上（如 WindowsTerminal），窗口标题只作为线索提示用户手动切换，不自动切窗。
            List<WindowTarget> byTitle = WindowsByTitle(canon);
            if (byTitle.Count > 0)
            {
                reason = "只在窗口标题里看到「" + DisplayName(code) + "」（" + DescribeTargets(byTitle) + "），不确定是哪一个，手动点开再粘";
                return false;
            }
            reason = "没找到开着的「" + DisplayName(code) + "」窗口";
            return false;
        }

        // 碎片小窗的判据：任一边小于 160 像素且面积小于 25600（过滤托盘/辅助小窗，保留正常主窗）。
        const int FragmentSide = 160;
        const long FragmentArea = 25600;

        static bool IsFragmentWindow(WindowTarget t)
        {
            if (t.Area <= 0) return true;
            if (t.Area >= FragmentArea) return false;
            return Math.Min(t.Width, t.Height) < FragmentSide;
        }

        // 排掉工具窗/附属弹窗/不可见/零面积/碎片小窗后，剩下的才算正常主窗；存在多窗时不按面积代选，提示用户手选。
        static List<WindowTarget> NormalWindows(List<WindowTarget> list)
        {
            List<WindowTarget> normal = new List<WindowTarget>();
            foreach (WindowTarget t in list)
            {
                if (t == null) continue;
                if (t.Tool) continue;
                if (t.Area <= 0) continue;
                if (IsFragmentWindow(t)) continue;
                normal.Add(t);
            }
            return normal;
        }

        static void DisposeProcesses(Process[] procs)
        {
            if (procs == null) return;
            foreach (Process p in procs)
            {
                if (p != null) { try { p.Dispose(); } catch { } }
            }
        }

        // 仅允许具体产品安装目录参与目录级身份推断，排除系统目录与用户/共享根目录
        static bool IsTrustedProductDir(string dir)
        {
            string d = NormalizeDirKey(dir);
            if (d.Length == 0) return false;
            if (d.IndexOf(@"\Windows\", StringComparison.OrdinalIgnoreCase) >= 0 ||
                d.EndsWith(@"\Windows", StringComparison.OrdinalIgnoreCase))
                return false;
            string[] segs = d.Split(new char[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
            if (segs.Length < 3) return false;
            if (segs.Length == 3 && string.Equals(segs[1], "Users", StringComparison.OrdinalIgnoreCase))
                return false;
            string tail = segs[segs.Length - 1].ToLowerInvariant();
            if (tail == "desktop" || tail == "downloads" || tail == "documents" ||
                tail == "temp" || tail == "tmp" || tail == "public" || tail == "programdata" ||
                tail == "appdata" || tail == "local" || tail == "roaming" || tail == "locallow" ||
                tail == "programs" || tail == "program files" || tail == "program files (x86)" ||
                tail == "common files" || tail == "windowsapps" || tail == "start menu" ||
                tail == "startup" || tail == "system32" || tail == "syswow64")
                return false;
            return true;
        }

        // 排除助手/崩溃上报/更新器/卸载器/运行时等辅助进程，避免目录证据误拉辅助进程
        public static bool IsAutoDiscoveredHelperProcess(string processName, string exePath)
        {
            string pn = (processName ?? "").Trim();
            string fn = "";
            if (!string.IsNullOrEmpty(exePath))
            {
                try { fn = Path.GetFileNameWithoutExtension(exePath) ?? ""; } catch { }
            }
            string[] names = fn.Length > 0 && !string.Equals(fn, pn, StringComparison.OrdinalIgnoreCase)
                ? new string[] { pn, fn }
                : new string[] { pn.Length > 0 ? pn : fn };
            foreach (string raw in names)
            {
                if (string.IsNullOrEmpty(raw)) continue;
                if (IsUtilityExeName(raw)) return true;
                string low = raw.ToLowerInvariant();
                if (Regex.IsMatch(low,
                    @"(?:\A|[-_.\s])(?:helper|updater|update|crashpad|crashhandler|uninstall|uninstaller|setup|elevator|renderer|gpu|utility)\d*\z",
                    RegexOptions.CultureInvariant))
                    return true;
                if (low.Length >= 8 &&
                    (low.EndsWith("helper", StringComparison.Ordinal) ||
                     low.EndsWith("updater", StringComparison.Ordinal) ||
                     low.EndsWith("crashpad", StringComparison.Ordinal) ||
                     low.EndsWith("crashhandler", StringComparison.Ordinal) ||
                     low.EndsWith("uninstaller", StringComparison.Ordinal)))
                    return true;
            }
            return false;
        }

        static string CanonicalCodeOf(string code)
        {
            string ck = Norm(Canonical(code));
            return ck.Length > 0 ? ck : Norm(code);
        }

        static void AddTrustedProductDir(List<string> dirs, string dir)
        {
            string d = NormalizeDirKey(dir);
            if (!IsTrustedProductDir(d)) return;
            foreach (string x in dirs)
                if (string.Equals(x, d, StringComparison.OrdinalIgnoreCase)) return;
            dirs.Add(d);
        }

        static List<string> TrustedProductDirsOf(string installPath, string exePath)
        {
            List<string> dirs = new List<string>();
            if (!string.IsNullOrEmpty(installPath))
                AddTrustedProductDir(dirs, installPath);
            if (!string.IsNullOrEmpty(exePath))
            {
                string exeDir = "";
                try { exeDir = NormalizeDirKey(Path.GetDirectoryName(NormalizeProcessPath(exePath)) ?? ""); } catch { }
                if (exeDir.Length > 0)
                {
                    AddTrustedProductDir(dirs, exeDir);
                    string leaf = Path.GetFileName(exeDir).ToLowerInvariant();
                    if (leaf == "launcher" || leaf == "bin" || leaf == "current" || leaf == "app" ||
                        leaf.StartsWith("app-", StringComparison.Ordinal))
                    {
                        string parent = "";
                        try { parent = NormalizeDirKey(Path.GetDirectoryName(exeDir) ?? ""); } catch { }
                        if (parent.Length > 0) AddTrustedProductDir(dirs, parent);
                    }
                }
            }
            return dirs;
        }

        static bool IsProcInTrustedProductDir(string procDir, string itemDir)
        {
            if (!IsTrustedProductDir(procDir) || !IsTrustedProductDir(itemDir)) return false;
            if (string.Equals(procDir, itemDir, StringComparison.OrdinalIgnoreCase)) return true;
            return procDir.StartsWith(itemDir + "\\", StringComparison.OrdinalIgnoreCase);
        }

        static bool FoundMatchesProcessName(Found item, string np)
        {
            if (item == null || np.Length == 0) return false;
            if (!string.IsNullOrEmpty(item.Process) && Norm(item.Process) == np) return true;
            if (!string.IsNullOrEmpty(item.ExePath))
            {
                string fn = "";
                try { fn = Path.GetFileNameWithoutExtension(item.ExePath); } catch { }
                if (fn.Length > 0 && Norm(fn) == np) return true;
            }
            if (Norm(item.Code) == np) return true;
            return false;
        }

        // 专供 BringToFront / WindowsOfCode 解析自动发现（Source=registry/process）的进程→code。
        // 规则：排除助手进程；精确 exe 路径优先（唯一命中，冲突返回空）；再看可信产品目录（最长前缀唯一命中，平手返回空）；
        // 最后按进程名兜底：路径未知时仅唯一候选通过（多候选歧义返回空）；路径已知且与候选记录路径冲突时拒绝不抢窗。
        public static string ResolveAutoDiscoveredCode(string processName, string exePath, List<Found> knownFound)
        {
            if (knownFound == null || knownFound.Count == 0) return "";
            if (IsAutoDiscoveredHelperProcess(processName, exePath)) return "";

            string np = Norm(processName);
            string normExe = NormalizeProcessPath(exePath);
            string procDir = "";
            if (normExe.Length > 0)
            {
                try { procDir = NormalizeDirKey(Path.GetDirectoryName(normExe) ?? ""); } catch { }
            }

            // 1) 精确 exe 路径命中（唯一才通过；多个不同 code 指向同一 exe 判冲突返回空）
            if (normExe.Length > 0)
            {
                List<string> exactCodes = new List<string>();
                foreach (Found item in knownFound)
                {
                    if (item == null || string.IsNullOrEmpty(item.Code) || Adapted(item.Code)) continue;
                    string itemExe = NormalizeProcessPath(item.ExePath);
                    if (itemExe.Length > 0 && string.Equals(itemExe, normExe, StringComparison.OrdinalIgnoreCase))
                    {
                        string ck = CanonicalCodeOf(item.Code);
                        if (ck.Length > 0 && !exactCodes.Contains(ck)) exactCodes.Add(ck);
                    }
                }
                if (exactCodes.Count == 1) return exactCodes[0];
                if (exactCodes.Count > 1) return "";
            }

            // 2) 可信产品目录命中（覆盖异名主程序与版本子目录如 app-x.y.z；按最长目录前缀消歧，平手判歧义返回空）
            if (procDir.Length > 0 && IsTrustedProductDir(procDir))
            {
                int bestLen = -1;
                List<string> dirCodes = new List<string>();
                foreach (Found item in knownFound)
                {
                    if (item == null || string.IsNullOrEmpty(item.Code) || Adapted(item.Code)) continue;
                    string ck = CanonicalCodeOf(item.Code);
                    if (ck.Length == 0) continue;
                    foreach (string itemDir in TrustedProductDirsOf(item.InstallPath, item.ExePath))
                    {
                        if (!IsProcInTrustedProductDir(procDir, itemDir)) continue;
                        if (itemDir.Length > bestLen)
                        {
                            bestLen = itemDir.Length;
                            dirCodes.Clear();
                            dirCodes.Add(ck);
                        }
                        else if (itemDir.Length == bestLen && !dirCodes.Contains(ck))
                        {
                            dirCodes.Add(ck);
                        }
                    }
                }
                if (dirCodes.Count == 1) return dirCodes[0];
                if (dirCodes.Count > 1) return "";
            }

            // 3) 进程名兜底：严格防路径冲突与同名歧义
            if (np.Length > 0)
            {
                List<string> nameCodes = new List<string>();
                bool anyHasRecordedLocation = false;
                foreach (Found item in knownFound)
                {
                    if (item == null || string.IsNullOrEmpty(item.Code) || Adapted(item.Code)) continue;
                    if (!FoundMatchesProcessName(item, np)) continue;
                    string ck = CanonicalCodeOf(item.Code);
                    if (ck.Length == 0) continue;
                    if (!nameCodes.Contains(ck)) nameCodes.Add(ck);
                    if (!string.IsNullOrEmpty(item.ExePath) || !string.IsNullOrEmpty(item.InstallPath))
                        anyHasRecordedLocation = true;
                }
                if (nameCodes.Count != 1) return "";
                if (normExe.Length > 0 && anyHasRecordedLocation) return "";
                return nameCodes[0];
            }

            return "";
        }

        // 自定义 AI 路径保真解析（精确路径 > 可信产品目录 > 无冲突唯一进程名）
        static string ResolveCustomAgentCode(string processName, string exePath)
        {
            List<Cfg.CustomAgent> customs = Cfg.CustomAgents();
            if (customs == null || customs.Count == 0) return "";
            string np = Norm(processName);
            string normExe = NormalizeProcessPath(exePath);
            string procDir = "";
            if (normExe.Length > 0)
            {
                try { procDir = NormalizeDirKey(Path.GetDirectoryName(normExe) ?? ""); } catch { }
            }

            if (normExe.Length > 0)
            {
                List<string> exactCodes = new List<string>();
                foreach (Cfg.CustomAgent ca in customs)
                {
                    if (ca == null || string.IsNullOrEmpty(ca.Code) || Adapted(ca.Code)) continue;
                    string itemExe = NormalizeProcessPath(ca.ExePath);
                    if (itemExe.Length > 0 && string.Equals(itemExe, normExe, StringComparison.OrdinalIgnoreCase))
                    {
                        string ck = CanonicalCodeOf(ca.Code);
                        if (ck.Length > 0 && !exactCodes.Contains(ck)) exactCodes.Add(ck);
                    }
                }
                if (exactCodes.Count == 1) return exactCodes[0];
                if (exactCodes.Count > 1) return "";
            }

            if (procDir.Length > 0 && IsTrustedProductDir(procDir) && !IsAutoDiscoveredHelperProcess(processName, exePath))
            {
                int bestLen = -1;
                List<string> dirCodes = new List<string>();
                foreach (Cfg.CustomAgent ca in customs)
                {
                    if (ca == null || string.IsNullOrEmpty(ca.Code) || Adapted(ca.Code)) continue;
                    string ck = CanonicalCodeOf(ca.Code);
                    if (ck.Length == 0) continue;
                    foreach (string itemDir in TrustedProductDirsOf("", ca.ExePath))
                    {
                        if (!IsProcInTrustedProductDir(procDir, itemDir)) continue;
                        if (itemDir.Length > bestLen)
                        {
                            bestLen = itemDir.Length;
                            dirCodes.Clear();
                            dirCodes.Add(ck);
                        }
                        else if (itemDir.Length == bestLen && !dirCodes.Contains(ck))
                        {
                            dirCodes.Add(ck);
                        }
                    }
                }
                if (dirCodes.Count == 1) return dirCodes[0];
                if (dirCodes.Count > 1) return "";
            }

            if (np.Length > 0 && !IsAutoDiscoveredHelperProcess(processName, exePath))
            {
                List<string> nameCodes = new List<string>();
                bool anyHasExe = false;
                foreach (Cfg.CustomAgent ca in customs)
                {
                    if (ca == null || string.IsNullOrEmpty(ca.Code) || Adapted(ca.Code)) continue;
                    bool matched = (ca.ProcessName.Length > 0 && Norm(ca.ProcessName) == np) || Norm(ca.Code) == np;
                    if (!matched && !string.IsNullOrEmpty(ca.ExePath))
                    {
                        string fn = "";
                        try { fn = Path.GetFileNameWithoutExtension(ca.ExePath); } catch { }
                        if (fn.Length > 0 && Norm(fn) == np) matched = true;
                    }
                    if (!matched) continue;
                    string ck = CanonicalCodeOf(ca.Code);
                    if (ck.Length == 0) continue;
                    if (!nameCodes.Contains(ck)) nameCodes.Add(ck);
                    if (!string.IsNullOrEmpty(ca.ExePath)) anyHasExe = true;
                }
                if (nameCodes.Count != 1) return "";
                if (normExe.Length > 0 && anyHasExe) return "";
                return nameCodes[0];
            }

            return "";
        }

        // 窗口激活真实调用链的统一解析入口（Catalog + OpenAI 安装规则 > custom_agents 路径保真 > 自动发现）
        public static string ResolveWindowProcessCode(string processName, string exePath, List<Found> knownFound)
        {
            string n = Norm(processName);
            string path = NormalizeProcessPath(exePath);
            if (path.Length > 0)
            {
                string byRule = CodeByInstallRule(path);
                if (byRule.Length > 0) return byRule;
            }
            if (n == "chatgpt" || n == "openai") return "";
            if (path.Length > 0 && path.IndexOf("openai.codex", StringComparison.OrdinalIgnoreCase) >= 0) return "";
            if (n == "codex" || n == "openaicodex")
            {
                if (path.Length == 0) return "codex";   // 路径不可读时按进程名回退
                return "";                              // 路径已知但未命中精确安装规则：不放行
            }

            string byCatalog = CodeOfCatalogProcessOnly(processName);
            if (byCatalog.Length > 0) return byCatalog;

            string byCustom = ResolveCustomAgentCode(processName, exePath);
            if (byCustom.Length > 0) return byCustom;

            return ResolveAutoDiscoveredCode(processName, exePath, knownFound);
        }

        // 按进程路径/进程名锁定目标，收集它所有可见的顶层窗口（排除 owned 弹窗）
        static List<WindowTarget> WindowsOfCode(string code)
        {
            List<WindowTarget> found = new List<WindowTarget>();
            string targetCode = CanonicalCodeOf(code);
            if (targetCode.Length == 0) return found;

            List<Found> cachedFound = Adapted(targetCode) ? null : ScanCached();

            Process[] procs;
            try { procs = Process.GetProcesses(); }
            catch { procs = new Process[0]; }

            try
            {
            foreach (Process p in procs)
            {
                string pname = "";
                try { pname = p.ProcessName; } catch { continue; }
                if (pname.Length == 0) continue;
                string nameCode = CodeOfProcess(pname);
                string ppath = "";
                string resolved = "";
                if (nameCode.Length > 0 && Adapted(nameCode))
                {
                    resolved = ResolveLiveProcessCode(p, pname, out ppath);
                }
                else if (nameCode.Length > 0 || cachedFound != null)
                {
                    if (nameCode.Length == 0 && IsAutoDiscoveredHelperProcess(pname, ""))
                        continue;
                    ppath = TryProcessPath(p);
                    resolved = ResolveWindowProcessCode(pname, ppath, cachedFound);
                }
                else
                {
                    continue;
                }
                string normResolved = CanonicalCodeOf(resolved);
                if (!string.Equals(normResolved, targetCode, StringComparison.OrdinalIgnoreCase)) continue;

                int pid = 0;
                IntPtr main = IntPtr.Zero;
                try { pid = p.Id; main = p.MainWindowHandle; }
                catch { continue; }

                List<WindowTarget> mine = new List<WindowTarget>();
                try
                {
                    // 委托必须留住：临时委托可能在调用期间被 GC 回收，
                    // 回调就一个都不触发，EnumWindows 直接返回“一个窗口都没有”（实测踩到过）。
                    EnumWindowsProc cb = delegate (IntPtr h, IntPtr l)
                    {
                        int wpid;
                        GetWindowThreadProcessId(h, out wpid);
                        if (wpid != pid) return true;
                        if (!IsWindowVisible(h)) return true;
                        if (GetWindow(h, GwOwner) != IntPtr.Zero) return true;   // GW_OWNER：跳过附属弹窗
                        if (IsToolWindow(h)) return true;                        // WS_EX_TOOLWINDOW：托盘/辅助窗
                        string title = WindowTitleOf(h);
                        if (title.Length == 0) return true;
                        WindowTarget t = new WindowTarget();
                        t.Handle = h;
                        t.Pid = pid;
                        t.ProcessName = pname;
                        t.ExePath = ppath;
                        t.Title = title;
                        t.Tool = IsToolWindow(h);
                        RECT r = new RECT();
                        bool got = false;
                        if (IsIconic(h))
                        {
                            // 最小化窗口的 GetWindowRect 只有 160x28，按还原后的位置算面积，
                            // 否则多窗口主窗会被托盘小窗比下去（Trae CN 三个窗口）
                            WINDOWPLACEMENT wp = new WINDOWPLACEMENT();
                            wp.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
                            if (GetWindowPlacement(h, ref wp)) { r = wp.rcNormalPosition; got = true; }
                        }
                        if (!got) got = GetWindowRect(h, out r);
                        if (got)
                        {
                            long w = Math.Max(0, r.Right - r.Left);
                            long hh = Math.Max(0, r.Bottom - r.Top);
                            t.Area = w * hh;
                            t.Width = (int)w;
                            t.Height = (int)hh;
                        }
                        mine.Add(t);
                        return true;
                    };
                    EnumWindows(cb, IntPtr.Zero);
                    GC.KeepAlive(cb);
                }
                catch { }

                if (mine.Count == 0 && main != IntPtr.Zero)
                {
                    // 兜底（MainWindowHandle）同样计算窗口面积并应用过滤，避免 Area=0 被误判为碎片小窗。
                    bool fbOk = false;
                    try { fbOk = IsWindowVisible(main) && GetWindow(main, GwOwner) == IntPtr.Zero && !IsToolWindow(main); } catch { fbOk = false; }
                    if (fbOk)
                    {
                        WindowTarget t = new WindowTarget();
                        t.Handle = main;
                        t.Pid = pid;
                        t.ProcessName = pname;
                        t.ExePath = ppath;
                        t.Title = WindowTitleOf(main);
                        t.Tool = false;
                        RECT r = new RECT();
                        bool got = false;
                        if (IsIconic(main))
                        {
                            WINDOWPLACEMENT wp = new WINDOWPLACEMENT();
                            wp.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
                            if (GetWindowPlacement(main, ref wp)) { r = wp.rcNormalPosition; got = true; }
                        }
                        if (!got) got = GetWindowRect(main, out r);
                        if (got)
                        {
                            long w = Math.Max(0, r.Right - r.Left);
                            long hh = Math.Max(0, r.Bottom - r.Top);
                            t.Area = w * hh;
                            t.Width = (int)w;
                            t.Height = (int)hh;
                            if (t.Area > 0) mine.Add(t);
                        }
                    }
                }

                foreach (WindowTarget t in mine)
                {
                    bool dup = false;
                    foreach (WindowTarget x in found) if (x.Handle == t.Handle) { dup = true; break; }
                    if (!dup) found.Add(t);
                }
            }
            }
            finally { DisposeProcesses(procs); }
            return found;
        }

        // 标题回退：只在终端里找，且必须标题命中，避免把浏览器标签或 IDE 文档标题误顶上来（仅作提示线索，不自动切窗）。
        static List<WindowTarget> WindowsByTitle(string code)
        {
            int myPid = 0;
            try { myPid = Process.GetCurrentProcess().Id; } catch { }
            List<WindowTarget> found = new List<WindowTarget>();
            try
            {
                EnumWindowsProc cb = delegate (IntPtr h, IntPtr l)
                {
                    if (!IsWindowVisible(h)) return true;
                    string title = WindowTitleOf(h);
                    if (title.Length == 0) return true;
                    int pid = 0;
                    GetWindowThreadProcessId(h, out pid);
                    if (myPid != 0 && pid == myPid) return true;
                    if (!IsTerminalProcess(pid)) return true;
                    if (!TitleMatches(title, code)) return true;

                    WindowTarget t = new WindowTarget();
                    t.Handle = h;
                    t.Pid = pid;
                    t.Title = title;
                    t.Tool = IsToolWindow(h);
                    RECT r = new RECT();
                    if (GetWindowRect(h, out r))
                    {
                        long w = Math.Max(0, r.Right - r.Left);
                        long hh = Math.Max(0, r.Bottom - r.Top);
                        t.Area = w * hh;
                        t.Width = (int)w;
                        t.Height = (int)hh;
                    }
                    try
                    {
                        using (Process p = Process.GetProcessById(pid))
                        {
                            t.ProcessName = p.ProcessName;
                            t.ExePath = TryProcessPath(p);
                        }
                    }
                    catch { }
                    found.Add(t);
                    return true;
                };
                EnumWindows(cb, IntPtr.Zero);
                GC.KeepAlive(cb);
            }
            catch { }
            return found;
        }

        static string WindowTitleOf(IntPtr h)
        {
            try
            {
                int len = GetWindowTextLength(h);
                if (len <= 0) return "";
                StringBuilder sb = new StringBuilder(Math.Min(len + 2, 514));
                if (GetWindowText(h, sb, sb.Capacity) <= 0) return "";
                return sb.ToString().Trim();
            }
            catch { return ""; }
        }

        static string DescribeTargets(List<WindowTarget> list)
        {
            StringBuilder sb = new StringBuilder();
            int show = Math.Min(3, list.Count);
            for (int i = 0; i < show; i++)
            {
                if (i > 0) sb.Append("；");
                string title = list[i].Title ?? "";
                if (title.Length > 28) title = title.Substring(0, 28) + "…";
                sb.Append(list[i].ProcessName + "(" + list[i].Pid + ") " + title + " " + list[i].Width + "x" + list[i].Height);
            }
            if (list.Count > show) sb.Append(" 等");
            return sb.ToString();
        }

        // 一次性激活并核实：仅当前台 HWND 等于目标窗口本身时才算成功；前台是同 PID 另一窗口时明确提示。
        static bool ActivateTarget(WindowTarget t, out string detail)
        {
            detail = "";
            try
            {
                if (IsIconic(t.Handle)) ShowWindow(t.Handle, 9);   // SW_RESTORE
                else ShowWindow(t.Handle, 5);                       // SW_SHOW，不改最大化/普通状态

                IntPtr fg = GetForegroundWindow();
                int fgPid = 0;
                uint fgThread = 0;
                if (fg != IntPtr.Zero) fgThread = (uint)GetWindowThreadProcessId(fg, out fgPid);
                int targetPid = 0;
                uint targetThread = (uint)GetWindowThreadProcessId(t.Handle, out targetPid);

                // 将当前线程与前台/目标线程临时并入同一输入组，再尝试置前（不调用 SetFocus，避免切前台被拒时把键盘焦点留在后台窗）
                uint curThread = GetCurrentThreadId();
                bool attachedFg = false, attachedTarget = false;
                try
                {
                    if (fgThread != 0 && fgThread != curThread)
                        attachedFg = AttachThreadInput(curThread, fgThread, true);
                    if (targetThread != 0 && targetThread != curThread)
                        attachedTarget = AttachThreadInput(curThread, targetThread, true);
                    BringWindowToTop(t.Handle);
                    SetForegroundWindow(t.Handle);
                }
                finally
                {
                    if (attachedFg) AttachThreadInput(curThread, fgThread, false);
                    if (attachedTarget) AttachThreadInput(curThread, targetThread, false);
                }

                // 前台切换有几十毫秒延迟，核实前给一点时间
                for (int i = 0; i < 8; i++)
                {
                    IntPtr now = GetForegroundWindow();
                    string why = "";
                    if (IsActivationConfirmed(now, t, out why)) return true;
                    if (i < 7) System.Threading.Thread.Sleep(40);
                }

                IntPtr fgNow = GetForegroundWindow();
                string detail2 = "";
                IsActivationConfirmed(fgNow, t, out detail2);
                detail = detail2;
                return false;
            }
            catch { detail = "Windows 没允许切到前台"; return false; }
        }

        // 激活成功的唯一判据：前台 HWND 就是目标窗口本身，同进程另一窗口不算成功。
        static bool IsActivationConfirmed(IntPtr fg, WindowTarget t, out string detail)
        {
            detail = "";
            if (t == null) return false;
            if (fg != IntPtr.Zero && fg == t.Handle) return true;
            int fgPid = 0;
            if (fg != IntPtr.Zero) GetWindowThreadProcessId(fg, out fgPid);
            if (fgPid != 0 && fgPid == t.Pid)
            {
                detail = "前台是同一个程序的另一个窗口，没法确认叫对了哪个";
                return false;
            }
            detail = "Windows 没允许切到前台";
            return false;
        }

        static bool IsDevProcess(int pid)
        {
            try
            {
                using (Process p = Process.GetProcessById(pid)) return IsDevProcessName(p.ProcessName);
            }
            catch { return false; }
        }

        // 标题回退只认终端：IDE 的标题是文档名/项目名，不能当身份
        static bool IsTerminalProcess(int pid)
        {
            try
            {
                using (Process p = Process.GetProcessById(pid)) return IsTerminalProcessName(p.ProcessName);
            }
            catch { return false; }
        }

        static bool IsTerminalProcessName(string name)
        {
            string n = Norm(name);
            if (n.Length == 0) return false;
            return TerminalProcesses.Contains(n);
        }

        // config.ini 的 dev_processes=xxx;yyy 可以补终端/IDE 进程名，不用改程序
        static readonly HashSet<string> DevProcessesExtra = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static DateTime devExtraAt = DateTime.MinValue;
        static readonly object DevExtraLock = new object();

        static bool IsDevProcessName(string name)
        {
            string n = Norm(name);
            if (n.Length == 0) return false;
            if (DevProcesses.Contains(n)) return true;
            lock (DevExtraLock)
            {
                if ((DateTime.UtcNow - devExtraAt).TotalSeconds > 5)
                {
                    devExtraAt = DateTime.UtcNow;
                    DevProcessesExtra.Clear();
                    foreach (string s in Cfg.Get("dev_processes", "").Split(';'))
                    {
                        string x = Norm(s);
                        if (x.Length > 0) DevProcessesExtra.Add(x);
                    }
                }
                return DevProcessesExtra.Contains(n);
            }
        }

        // 窗口标题里是否带着这个 AI 的名字：按原始标题 + 分隔符词边界匹配，排除文档名与 IDE 项目名标题。
        static bool TitleMatches(string rawTitle, string code)
        {
            string k = Norm(Canonical(code));
            if (k.Length == 0 || string.IsNullOrEmpty(rawTitle)) return false;
            if (LooksLikeDocumentTitle(rawTitle)) return false;
            if (LooksLikeIdeWindowTitle(rawTitle)) return false;

            List<string> words = new List<string>();
            words.Add(k);
            words.Add(DisplayName(code));
            foreach (string[] row in Catalog)
            {
                if (Norm(row[0]) != k) continue;
                words.Add(row[1]);
                break;
            }
            string[] extra;
            if (TitleAliases.TryGetValue(k, out extra))
                foreach (string a in extra) words.Add(a);

            foreach (string w in words)
            {
                string word = (w ?? "").Trim();
                if (word.Length < 2) continue;
                if (word.Length < 3 && !HasCjk(word)) continue;
                if (ContainsWord(rawTitle, word)) return true;
            }
            return false;
        }

        static bool ContainsWord(string text, string word)
        {
            int start = 0;
            while ((start = text.IndexOf(word, start, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                bool leftOk = start == 0 || !IsWordChar(text[start - 1]) || HasCjk(word);
                int end = start + word.Length;
                bool rightOk = end >= text.Length || !IsWordChar(text[end]) || HasCjk(word);
                if (leftOk && rightOk) return true;
                start++;
            }
            return false;
        }

        static bool IsWordChar(char c)
        {
            return char.IsLetterOrDigit(c) || c == '_';
        }

        static bool HasCjk(string s)
        {
            foreach (char c in s) if (c >= 0x2E80) return true;
            return false;
        }

        // 标题里带文件名的，多半是「正在编辑这个文档」，不是「这个程序就是它」：
        // "Codex.md - Visual Studio Code"、"严父供.py - vim" 都属于这一类。
        static readonly string[] DocExtensions = new string[]
        {
            ".md", ".txt", ".cs", ".py", ".js", ".ts", ".tsx", ".jsx", ".json", ".yml", ".yaml",
            ".toml", ".ini", ".log", ".cpp", ".h", ".hpp", ".java", ".go", ".rs", ".html", ".css",
            ".vue", ".sh", ".ps1", ".bat", ".cmd", ".sql", ".xml"
        };

        static bool LooksLikeDocumentTitle(string title)
        {
            if (string.IsNullOrEmpty(title)) return false;
            for (int i = 0; i < DocExtensions.Length; i++)
            {
                string e = DocExtensions[i];
                int at = title.IndexOf(e, StringComparison.OrdinalIgnoreCase);
                if (at < 0) continue;
                int after = at + e.Length;
                if (after >= title.Length) return true;                 // 扩展名结尾
                char c = title[after];
                if (c == ' ' || c == '-' || c == '\u00b7' || c == '|' || c == ',' || c == ':' ||
                    c == '\uff1a' || c == '(' || c == '\uff08' || c == '_') return true;
            }
            return false;
        }

        // IDE 的窗口标题是「<文档或项目> - <IDE 名字>」，那是项目标题，不是程序身份。
        static readonly string[] IdeWindowTitles = new string[]
        {
            "visual studio code", "trae cn", "cursor", "windsurf", "zed", "qoder", "qoder cn",
            "sublime text", "visual studio", "intellij idea", "pycharm", "webstorm", "goland",
            "clion", "rider", "datagrip", "phpstorm", "rubymine"
        };

        static bool LooksLikeIdeWindowTitle(string title)
        {
            if (string.IsNullOrEmpty(title)) return false;
            string low = title.ToLowerInvariant();
            for (int i = 0; i < IdeWindowTitles.Length; i++)
            {
                string suffix = " - " + IdeWindowTitles[i];
                if (low.EndsWith(suffix, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        // 进程/注册表扫描很重：缓存 30 秒；「重新检测」走 Scan() 强制全扫
        static readonly object CacheLock = new object();
        static readonly object ScanWorkLock = new object();
        static List<Found> cached;
        static List<Found> cachedPending;
        static DateTime cachedAt = DateTime.MinValue;
        public const int CacheSeconds = 30;

        static bool CacheValid()
        {
            return cached != null && (DateTime.UtcNow - cachedAt).TotalSeconds < CacheSeconds;
        }

        public static List<Found> ScanCached()
        {
            lock (CacheLock) { if (CacheValid()) return cached; }
            lock (ScanWorkLock)
            {
                lock (CacheLock) { if (CacheValid()) return cached; }
                List<Found> fresh = ScanCore();
                lock (CacheLock) { cached = fresh; cachedAt = DateTime.UtcNow; }
                return fresh;
            }
        }

        // 「疑似 AI（待你确认）」列表：只来自模糊目录扫描和非 OpenAI 商店包，不直接进主看板
        public static List<Found> ScanPending()
        {
            lock (CacheLock)
            {
                // UI 线程会调用此处；只要已有缓存（即便过期）就直接复用，不在 UI 线程同步执行全量扫描。
                // 首次完全没有缓存时才扫描一次；之后的刷新由后台轮询的 ScanCached 负责。
                if (cachedPending != null)
                    return new List<Found>(cachedPending);
            }
            ScanCached();
            lock (CacheLock)
            {
                return cachedPending != null ? new List<Found>(cachedPending) : new List<Found>();
            }
        }

        public static void InvalidateScanCache()
        {
            lock (CacheLock) { cached = null; cachedPending = null; cachedAt = DateTime.MinValue; }
        }

        public static List<Found> Scan()
        {
            lock (ScanWorkLock) { return ScanCore(); }
        }

        // 强制重扫并写回缓存：用户点「重新检测」时用，保证 AI 行立即拿到新结果
        public static List<Found> ScanNow()
        {
            List<Found> fresh = Scan();
            lock (CacheLock) { cached = fresh; cachedAt = DateTime.UtcNow; }
            return fresh;
        }

        static readonly string[] IgnoredExeTokens = new string[]
        {
            "unins","uninst","uninstall","update","updater","squirrel","crash","crashpad",
            "helper","elevat","elevator","setup","vcredist","createdump",
            "node","python","pythonw","git","cmd","powershell","pwsh","conhost","rg","fd","jq"
        };

        // 工具/卸载/运行时 exe 过滤：采用精确或词边界/纯数字后缀匹配，避免误杀 GitMind、nodefox 等正常应用
        public static bool IsUtilityExeName(string fileNameNoExt)
        {
            string raw = (fileNameNoExt ?? "").Trim();
            if (raw.Length == 0) return true;
            if (IsNonAiUtilityOrProbe(raw)) return true;
            string low = raw.ToLowerInvariant();
            if (Regex.IsMatch(low, @"\Aunins(?:t(?:all)?)?\d*(?:[-_. ]|\z)", RegexOptions.CultureInvariant))
                return true;
            foreach (string tok in IgnoredExeTokens)
            {
                if (low == tok) return true;
                if (low.StartsWith(tok + "-", StringComparison.Ordinal) ||
                    low.StartsWith(tok + "_", StringComparison.Ordinal) ||
                    low.StartsWith(tok + ".", StringComparison.Ordinal) ||
                    low.StartsWith(tok + " ", StringComparison.Ordinal))
                    return true;
                if (low.Length > tok.Length && low.StartsWith(tok, StringComparison.Ordinal))
                {
                    bool allDigits = true;
                    for (int i = tok.Length; i < low.Length; i++)
                    {
                        if (low[i] < '0' || low[i] > '9') { allDigits = false; break; }
                    }
                    if (allDigits) return true;
                }
            }
            return false;
        }

        static string CompactAlphaNum(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            StringBuilder sb = new StringBuilder(s.Length);
            foreach (char c in s.ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(c) || c > 127) sb.Append(c);
            }
            return sb.ToString();
        }

        // 只读、有界地在安装目录（含 1 层常见子目录 app/bin/current/launcher/app-*）里找主程序 .exe；
        // 必须达到可信匹配门槛（MinPrimaryExeScore），不匹配则返回 "" 交由确认流提示手选
        public static string FindPrimaryExeInDir(string dir, string hintName)
        {
            const int MinPrimaryExeScore = 70;
            if (string.IsNullOrEmpty(dir)) return "";
            try { if (!Directory.Exists(dir)) return ""; } catch { return ""; }

            List<string> searchDirs = new List<string>();
            searchDirs.Add(dir);
            try
            {
                foreach (string sub in Directory.GetDirectories(dir))
                {
                    string sn = Path.GetFileName(sub) ?? "";
                    string low = sn.ToLowerInvariant();
                    if (low == "app" || low == "bin" || low == "current" || low == "launcher" ||
                        low.StartsWith("app-", StringComparison.Ordinal))
                    {
                        searchDirs.Add(sub);
                        if (searchDirs.Count >= 8) break;
                    }
                }
            }
            catch { }

            string normHint = Norm(hintName);
            string compactHint = CompactAlphaNum(hintName);
            string canHint = normHint.Length > 0 ? Norm(Canonical(hintName)) : "";
            string stemHint = normHint.Length > 0 ? StripTrivialSuffix(normHint) : "";
            string dirStem = Norm(Path.GetFileName(dir.TrimEnd('\\', '/')));
            string compactDirStem = CompactAlphaNum(dirStem);

            string bestExe = "";
            int bestScore = -1;
            bool bestHasHint = false;
            int checkedCount = 0;

            for (int d = 0; d < searchDirs.Count; d++)
            {
                string[] files;
                try { files = Directory.GetFiles(searchDirs[d], "*.exe"); }
                catch { continue; }
                foreach (string f in files)
                {
                    checkedCount++;
                    if (checkedCount > 40) break;
                    string fn = "";
                    try { fn = Path.GetFileNameWithoutExtension(f); } catch { continue; }
                    if (IsUtilityExeName(fn)) continue;
                    string nfn = Norm(fn);
                    string cfn = CompactAlphaNum(fn);
                    int score = (d == 0) ? 20 : 10;
                    bool hasHintMatch = false;
                    int minRevNfn = HasNonAscii(nfn) ? 2 : 4;
                    int minRevCfn = HasNonAscii(cfn) ? 2 : 4;
                    if (normHint.Length > 0 && (nfn == normHint || nfn == canHint || (compactHint.Length > 0 && cfn == compactHint)))
                    {
                        score += 100;
                        hasHintMatch = true;
                    }
                    else if (stemHint.Length >= 3 && (nfn == stemHint || StripTrivialSuffix(nfn) == stemHint))
                    {
                        score += 80;
                        hasHintMatch = true;
                    }
                    else if (normHint.Length >= 3 && (nfn.IndexOf(normHint, StringComparison.OrdinalIgnoreCase) >= 0 || (nfn.Length >= minRevNfn && normHint.IndexOf(nfn, StringComparison.OrdinalIgnoreCase) >= 0)))
                    {
                        score += 60;
                        hasHintMatch = true;
                    }
                    else if (compactHint.Length >= 3 && (cfn.IndexOf(compactHint, StringComparison.OrdinalIgnoreCase) >= 0 || (cfn.Length >= minRevCfn && compactHint.IndexOf(cfn, StringComparison.OrdinalIgnoreCase) >= 0)))
                    {
                        score += 60;
                        hasHintMatch = true;
                    }
                    else if (dirStem.Length >= 4 && (nfn == dirStem || nfn.IndexOf(dirStem, StringComparison.OrdinalIgnoreCase) >= 0 || (compactDirStem.Length >= 4 && cfn.IndexOf(compactDirStem, StringComparison.OrdinalIgnoreCase) >= 0)))
                    {
                        score += 40;
                    }

                    if (hasHintMatch && (!bestHasHint || score > bestScore))
                    {
                        bestScore = score;
                        bestExe = f;
                        bestHasHint = true;
                    }
                }
                if (checkedCount > 40) break;
            }
            return (bestHasHint && bestScore >= MinPrimaryExeScore) ? bestExe : "";
        }

        // 统一解析注册表 InstallLocation 与 DisplayIcon：去引号、去 ,0、校验路径存在性，同时回收 exe 与安装目录（.ico 时从目录补找主 exe）
        public static void ResolveInstallPathAndExe(string installLoc, string displayIcon, out string dir, out string exePath)
        {
            dir = "";
            exePath = "";
            string loc = (installLoc ?? "").Trim().Trim('"');
            if (loc.Length > 0)
            {
                try { if (Directory.Exists(loc)) dir = loc; } catch { }
            }
            string rawIcon = (displayIcon ?? "").Trim();
            if (rawIcon.Length > 0)
            {
                string ic = rawIcon.Replace("\"", "");
                int comma = ic.IndexOf(',');
                if (comma >= 0) ic = ic.Substring(0, comma);
                ic = ic.Trim();
                if (ic.Length > 0)
                {
                    try
                    {
                        if (ic.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(ic))
                        {
                            exePath = ic;
                            if (dir.Length == 0)
                            {
                                string parent = Path.GetDirectoryName(ic);
                                if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent)) dir = parent;
                            }
                        }
                        else if (File.Exists(ic))
                        {
                            if (dir.Length == 0)
                            {
                                string parent = Path.GetDirectoryName(ic);
                                if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent)) dir = parent;
                            }
                        }
                        else if (Directory.Exists(ic))
                        {
                            if (dir.Length == 0) dir = ic;
                        }
                        else if (dir.Length == 0)
                        {
                            string parent = Path.GetDirectoryName(ic);
                            if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent)) dir = parent;
                        }
                    }
                    catch { }
                }
            }
            if (dir.Length > 0 && exePath.Length == 0)
            {
                exePath = FindPrimaryExeInDir(dir, Path.GetFileName(dir.TrimEnd('\\', '/')));
            }
        }

        static string StripTrivialSuffix(string code)
        {
            string s = Norm(code);
            string[] suffixes = new string[] { "desktop", "client", "app", "cn", "code", "bot" };
            foreach (string suf in suffixes)
            {
                if (s.EndsWith(suf, StringComparison.OrdinalIgnoreCase) && s.Length - suf.Length >= 4)
                    return s.Substring(0, s.Length - suf.Length);
            }
            return s;
        }

        // 判重逻辑：先做精确与 Canonical 匹配（保留豆包工作->doubaowork / workbuddy-app->workbuddy 去重）；
        // 后缀剥离启发（StripTrivialSuffix）仅用于双方均非 Catalog 产品的陌生条目，绝不把不同 Catalog 产品因后缀判重
        public static bool IsDuplicateCode(string code, HashSet<string> seen)
        {
            if (seen == null || string.IsNullOrEmpty(code)) return false;
            if (seen.Contains(code)) return true;
            string can = Norm(Canonical(code));
            if (can.Length > 0 && seen.Contains(can)) return true;
            bool codeIsCat = Adapted(code);
            string stem = StripTrivialSuffix(code);
            foreach (string k in seen)
            {
                if (string.Equals(k, code, StringComparison.OrdinalIgnoreCase)) return true;
                string kCan = Norm(Canonical(k));
                if (can.Length > 0 && string.Equals(kCan, can, StringComparison.OrdinalIgnoreCase)) return true;
                bool kIsCat = Adapted(k);
                if (codeIsCat || kIsCat) continue;
                if (stem.Length >= 4 && string.Equals(StripTrivialSuffix(k), stem, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        static int SourceRank(string src)
        {
            string s = Norm(src);
            if (s == "catalog") return 5;
            if (s == "custom") return 4;
            if (s == "registry") return 3;
            if (s == "process") return 2;
            if (s == "appx_pending" || s == "fuzzy_dir") return 1;
            return 0;
        }

        // B1 防御性出口合并：按 Canonical 归一化合并，保留全字段不丢失：
        // - Code：命中 Catalog 时优先采用 Catalog 规范代号
        // - Source：按可信度 catalog > custom > registry > process > pending 取高（同级保留先到非空）
        // - Running / Installed / AutoDiscovered / PendingConfirm：取逻辑 OR（主列表项 PendingConfirm 恒为 false）
        // - Process / ExePath / InstallPath：优先非空，运行中条目的实测 exe 优先于未运行条目；DataPaths 取并集
        public static List<Found> MergeByCanonical(List<Found> raw)
        {
            List<Found> merged = new List<Found>();
            if (raw == null) return merged;
            Dictionary<string, Found> byCan = new Dictionary<string, Found>(StringComparer.OrdinalIgnoreCase);
            foreach (Found f in raw)
            {
                if (f == null) continue;
                string can = Norm(Canonical(f.Code));
                if (can.Length == 0) can = Norm(f.Code);
                if (can.Length == 0) continue;

                Found cur;
                if (!byCan.TryGetValue(can, out cur))
                {
                    if (Adapted(can)) f.Code = can;
                    byCan[can] = f;
                    merged.Add(f);
                    continue;
                }
                if (Adapted(can)) cur.Code = can;
                if (SourceRank(f.Source) > SourceRank(cur.Source))
                    cur.Source = f.Source;
                else if (string.IsNullOrEmpty(cur.Source) && !string.IsNullOrEmpty(f.Source))
                    cur.Source = f.Source;

                bool incomingWinsLive = !cur.Running && f.Running;
                cur.Running = cur.Running || f.Running;
                cur.Installed = cur.Installed || f.Installed;
                cur.AutoDiscovered = cur.AutoDiscovered || f.AutoDiscovered;
                cur.PendingConfirm = cur.PendingConfirm || f.PendingConfirm;

                if ((cur.Process.Length == 0 || incomingWinsLive) && f.Process.Length > 0) cur.Process = f.Process;
                if ((cur.ExePath.Length == 0 || incomingWinsLive) && f.ExePath.Length > 0) cur.ExePath = f.ExePath;
                if (cur.InstallPath.Length == 0 && f.InstallPath.Length > 0) cur.InstallPath = f.InstallPath;
                if (f.DataPaths != null)
                {
                    foreach (string dp in f.DataPaths) AddDataPath(cur, dp);
                }
            }
            return merged;
        }

        static string NormalizeDirKey(string dir)
        {
            string p = NormalizeProcessPath(dir).TrimEnd('\\', '/');
            return p;
        }

        static int PathDepth(string dir)
        {
            string p = NormalizeDirKey(dir);
            if (p.Length == 0) return 0;
            string[] segs = p.Split(new char[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
            return segs.Length;
        }

        // 仅在具体产品安装目录深度（>=3 段，避免 C:\Program Files 或 C:\Users\X\AppData 等共享根）下判断同目录/父子目录关系
        static bool IsSameOrNestedProductDir(string a, string b)
        {
            string da = NormalizeDirKey(a);
            string db = NormalizeDirKey(b);
            if (da.Length == 0 || db.Length == 0) return false;
            if (string.Equals(da, db, StringComparison.OrdinalIgnoreCase))
                return PathDepth(da) >= 3;
            string shorter = da.Length < db.Length ? da : db;
            string longer = da.Length < db.Length ? db : da;
            if (PathDepth(shorter) < 3) return false;
            // 排除常见共享安装根（Programs / Local / Roaming / Program Files）
            string tail = Path.GetFileName(shorter).ToLowerInvariant();
            if (tail == "programs" || tail == "local" || tail == "roaming" || tail == "appdata" ||
                tail == "program files" || tail == "program files (x86)")
                return false;
            return longer.StartsWith(shorter + "\\", StringComparison.OrdinalIgnoreCase);
        }

        static string CodeOfCatalogProcessOnly(string processName)
        {
            string n = Norm(processName);
            if (n.Length == 0) return "";
            foreach (string[] row in Catalog)
            {
                foreach (string p in row[2].Split(';'))
                    if (Norm(p) == n) return row[0];
            }
            return "";
        }

        static bool PathHasCatalogAliasSegment(string path, string catalogCode)
        {
            string normPath = NormalizeProcessPath(path);
            if (normPath.Length == 0 || string.IsNullOrEmpty(catalogCode)) return false;
            string[] segs = normPath.Split(new char[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string[] row in Catalog)
            {
                if (!string.Equals(Norm(row[0]), Norm(catalogCode), StringComparison.OrdinalIgnoreCase)) continue;
                List<string> aliases = new List<string>();
                aliases.Add(Norm(row[0]));
                aliases.Add(Norm(row[1]));
                foreach (string a in row[2].Split(';'))
                {
                    string na = Norm(a);
                    if (na.Length >= 3) aliases.Add(na);
                }
                for (int i = 0; i < segs.Length; i++)
                {
                    string seg = Norm(segs[i]);
                    if (seg.Length < 3) continue;
                    foreach (string al in aliases)
                    {
                        if (seg == al) return true;
                    }
                }
                break;
            }
            return false;
        }

        // B3 通用产品身份核对：综合核对 Canonical、已知安装规则、精确 exe、同/父子产品目录、以及 Catalog 进程别名+目录段证据。
        // 不硬编码单个包，也不按同名进程全局合并不同目录的独立产品。
        public static bool ResolveExistingProductIdentity(
            string candidateCode,
            string exePath,
            string dirPath,
            string procName,
            List<Found> existingMain,
            out string existingCode,
            out string reason)
        {
            existingCode = "";
            reason = "";

            string normCand = Norm(candidateCode);
            string canCand = normCand.Length > 0 ? Norm(Canonical(candidateCode)) : "";
            if (canCand.Length > 0 && Adapted(canCand) && !string.Equals(canCand, normCand, StringComparison.OrdinalIgnoreCase))
            {
                existingCode = canCand;
                reason = "canonical_catalog";
                return true;
            }

            string normExe = NormalizeProcessPath(exePath);
            string normDir = NormalizeDirKey(dirPath);
            if (normDir.Length == 0 && normExe.Length > 0)
            {
                try { normDir = NormalizeDirKey(Path.GetDirectoryName(normExe) ?? ""); } catch { }
            }
            string effectiveProc = (procName ?? "").Trim();
            if (effectiveProc.Length == 0 && normExe.Length > 0)
            {
                try { effectiveProc = Path.GetFileNameWithoutExtension(normExe); } catch { }
            }

            // 1) 精确安装规则（如 OpenAI Codex / ChatGPT MSIX 目录规则）
            if (normExe.Length > 0)
            {
                string byRule = CodeByInstallRule(normExe);
                if (byRule.Length > 0)
                {
                    existingCode = byRule;
                    reason = "install_rule";
                    return true;
                }
            }

            // 2) 核对当前主列表已有条目：精确同 exe 或 同/父子产品目录
            if (existingMain != null)
            {
                foreach (Found item in existingMain)
                {
                    if (item == null || string.IsNullOrEmpty(item.Code)) continue;
                    string itemCode = Norm(Canonical(item.Code));
                    if (itemCode.Length == 0) itemCode = Norm(item.Code);
                    if (string.Equals(itemCode, normCand, StringComparison.OrdinalIgnoreCase)) continue;

                    string itemExe = NormalizeProcessPath(item.ExePath);
                    if (normExe.Length > 0 && itemExe.Length > 0 &&
                        string.Equals(normExe, itemExe, StringComparison.OrdinalIgnoreCase))
                    {
                        existingCode = itemCode;
                        reason = "same_exe";
                        return true;
                    }

                    string itemDir = NormalizeDirKey(item.InstallPath);
                    if (itemDir.Length == 0 && itemExe.Length > 0)
                    {
                        try { itemDir = NormalizeDirKey(Path.GetDirectoryName(itemExe) ?? ""); } catch { }
                    }
                    if (normDir.Length > 0 && itemDir.Length > 0 && IsSameOrNestedProductDir(normDir, itemDir))
                    {
                        existingCode = itemCode;
                        reason = "same_product_dir";
                        return true;
                    }
                }
            }

            // 3) 核对 Catalog 已知启动器/进程别名 + 路径归属证据（排除 chatgpt/openai 共享歧义名）
            if (effectiveProc.Length > 0)
            {
                string np = Norm(effectiveProc);
                if (np != "chatgpt" && np != "openai")
                {
                    string catCode = CodeOfCatalogProcessOnly(effectiveProc);
                    if (catCode.Length > 0 && !string.Equals(catCode, normCand, StringComparison.OrdinalIgnoreCase))
                    {
                        bool pathEvidence = PathHasCatalogAliasSegment(normExe, catCode) || PathHasCatalogAliasSegment(normDir, catCode);
                        if (pathEvidence)
                        {
                            existingCode = catCode;
                            reason = "catalog_launcher_and_dir";
                            return true;
                        }
                    }
                }
            }

            // 4) 核对已保存的 custom_agents（同 exe 或同/父子产品目录，不按同名进程全局合并不同目录产品）
            foreach (Cfg.CustomAgent ca in Cfg.CustomAgents())
            {
                if (ca == null || string.IsNullOrEmpty(ca.Code)) continue;
                if (string.Equals(ca.Code, normCand, StringComparison.OrdinalIgnoreCase)) continue;
                string caExe = NormalizeProcessPath(ca.ExePath);
                if (normExe.Length > 0 && caExe.Length > 0 &&
                    string.Equals(normExe, caExe, StringComparison.OrdinalIgnoreCase))
                {
                    existingCode = ca.Code;
                    reason = "custom_same_exe";
                    return true;
                }
                string caDir = "";
                if (caExe.Length > 0) { try { caDir = NormalizeDirKey(Path.GetDirectoryName(caExe) ?? ""); } catch { } }
                if (normDir.Length > 0 && caDir.Length > 0 && IsSameOrNestedProductDir(normDir, caDir))
                {
                    existingCode = ca.Code;
                    reason = "custom_same_dir";
                    return true;
                }
            }

            return false;
        }

        // 疑似 AI 确认入库统一入口：自动补找 exe，找不到则拒绝静默存空；找到则委托 TryConfirmPendingWithExe
        public static bool TryConfirmPending(Found fp, out string err)
        {
            err = "";
            if (fp == null || string.IsNullOrEmpty(fp.Code))
            {
                err = "未选中有效的疑似 AI 条目。";
                return false;
            }

            string disp = DisplayName(fp.Code);
            string exe = (fp.ExePath ?? "").Trim();
            if (exe.Length > 0 && !File.Exists(exe)) exe = "";

            if (exe.Length == 0 && !string.IsNullOrEmpty(fp.InstallPath))
                exe = FindPrimaryExeInDir(fp.InstallPath, fp.Code);

            if (exe.Length == 0 && fp.DataPaths != null)
            {
                foreach (string dp in fp.DataPaths)
                {
                    exe = FindPrimaryExeInDir(dp, fp.Code);
                    if (exe.Length > 0) break;
                }
            }

            if (exe.Length == 0 || !File.Exists(exe))
            {
                err = "未找到「" + disp + "」的可执行文件（.exe），不能直接加入看板。请使用主界面「添加一个 AI Agent…」手动选择 .exe。";
                return false;
            }

            return TryConfirmPendingWithExe(fp, exe, out err);
        }

        // 使用用户显式选择（或自动解析）的 exe 确认疑似条目，统一执行身份核对、冲突拦截与持久化回滚
        public static bool TryConfirmPendingWithExe(Found fp, string chosenExePath, out string err)
        {
            err = "";
            if (fp == null || string.IsNullOrEmpty(fp.Code))
            {
                err = "未选中有效的疑似 AI 条目。";
                return false;
            }

            string disp = DisplayName(fp.Code);
            string exe = (chosenExePath ?? "").Trim().Trim('"');
            if (exe.Length == 0 || !File.Exists(exe) ||
                !string.Equals(Path.GetExtension(exe), ".exe", StringComparison.OrdinalIgnoreCase))
            {
                err = "未选择有效的可执行文件（.exe）。";
                return false;
            }

            string proc = "";
            try { proc = Path.GetFileNameWithoutExtension(exe); } catch { }
            if (proc.Length == 0) proc = (fp.Process ?? "").Trim();
            if (proc.Length == 0) proc = fp.Code;

            // 身份不明确拦截：工具 exe 或共享歧义进程名（ChatGPT/OpenAI 无有效安装规则）禁止直接确认
            if (IsUtilityExeName(proc))
            {
                err = "「" + disp + "」对应的程序身份不明确（" + proc + "），禁止直接确认。请使用主界面「添加一个 AI Agent…」手动选择 .exe。";
                return false;
            }
            string normProc = Norm(proc);
            if ((normProc == "chatgpt" || normProc == "openai") && CodeByInstallRule(exe).Length == 0)
            {
                err = "「" + disp + "」对应的程序身份不明确，无法区分所属产品，禁止直接确认。请使用主界面「添加一个 AI Agent…」手动核对后添加。";
                return false;
            }

            // B3 核对是否已属于现有产品（Catalog / 主列表 / 已保存 custom）
            string exeDir = "";
            try { exeDir = Path.GetDirectoryName(exe) ?? ""; } catch { }
            List<Found> cachedMain = ScanCached();
            string existingCode;
            string conflictReason;
            if (ResolveExistingProductIdentity(fp.Code, exe, exeDir, proc, cachedMain, out existingCode, out conflictReason))
            {
                err = "已存在「" + DisplayName(existingCode) + "」（" + existingCode + "），无需重复加入。";
                return false;
            }
            if (!string.IsNullOrEmpty(fp.InstallPath) &&
                !string.Equals(NormalizeDirKey(fp.InstallPath), NormalizeDirKey(exeDir), StringComparison.OrdinalIgnoreCase) &&
                ResolveExistingProductIdentity(fp.Code, exe, fp.InstallPath, proc, cachedMain, out existingCode, out conflictReason))
            {
                err = "已存在「" + DisplayName(existingCode) + "」（" + existingCode + "），无需重复加入。";
                return false;
            }

            string saveErr;
            if (!Cfg.TrySaveCustomAgentAndUnhide(fp.Code, disp, exe, proc, out saveErr))
            {
                err = saveErr;
                return false;
            }

            fp.ExePath = exe;
            fp.Process = proc;
            return true;
        }

        static void AddDataPath(Found f, string path)
        {
            if (f == null || string.IsNullOrEmpty(path)) return;
            foreach (string p in f.DataPaths)
                if (string.Equals(p, path, StringComparison.OrdinalIgnoreCase)) return;
            f.DataPaths.Add(path);
        }

        static List<Found> ScanCore()
        {
            List<Found> list = new List<Found>();
            Dictionary<string, Found> byCode = new Dictionary<string, Found>(StringComparer.OrdinalIgnoreCase);

            // 读取用户自定义 AI（优先级：Catalog > custom_agents > 自动发现）
            List<Cfg.CustomAgent> customs = Cfg.CustomAgents();
            Dictionary<string, Cfg.CustomAgent> customByCode = new Dictionary<string, Cfg.CustomAgent>(StringComparer.OrdinalIgnoreCase);
            foreach (Cfg.CustomAgent ca in customs)
            {
                if (Adapted(ca.Code)) continue; // Catalog 优先于 custom_agents
                customByCode[ca.Code] = ca;
                Remember(ca.Code, ca.Display);
            }

            Process[] procs;
            try { procs = Process.GetProcesses(); }
            catch { procs = new Process[0]; }

            try
            {
            foreach (Process p in procs)
            {
                string pname = "";
                try { pname = p.ProcessName; } catch { continue; }
                if (pname.Length == 0) continue;

                // 先按进程名粗判，避免对每个进程都读 MainModule（几十个 DoubaoWork 子进程会拖慢扫描）
                string nameCode = CodeOfProcess(pname);
                if (nameCode.Length == 0) continue;
                string ppath = "";
                string code;
                if (nameCode == "chatgpt" || nameCode == "codex")
                {
                    code = ResolveLiveProcessCode(p, pname, out ppath);
                }
                else
                {
                    Found known;
                    if (!byCode.TryGetValue(nameCode, out known) || known.ExePath.Length == 0) ppath = TryProcessPath(p);
                    code = CodeOfProcessPath(pname, ppath);
                }
                if (code.Length == 0) continue;

                Found f;
                if (!byCode.TryGetValue(code, out f))
                {
                    f = new Found();
                    f.Code = code;
                    f.Source = Adapted(code) ? "catalog" : "custom";
                    byCode[code] = f;
                    list.Add(f);
                }
                f.Running = true;
                if (f.Process.Length == 0) f.Process = pname;
                if (f.ExePath.Length == 0) f.ExePath = ppath;
                Cfg.CustomAgent caMatch;
                if (f.ExePath.Length == 0 && customByCode.TryGetValue(code, out caMatch) && caMatch.ExePath.Length > 0)
                    f.ExePath = caMatch.ExePath;
            }

            foreach (Found f in list)
            {
                if (f.ExePath.Length > 0)
                {
                    try { f.InstallPath = Path.GetDirectoryName(f.ExePath); }
                    catch { }
                }
                if (f.InstallPath.Length == 0) f.InstallPath = GuessInstall(f.Code);
                f.Installed = f.InstallPath.Length > 0;
            }

            // 装了但没开着的也要列出来：先看注册表（Copilot 这种），再看目录和 MSIX
            List<string[]> regs = ReadInstalled();
            // 仅当 codex 与 chatgpt 均已运行才跳过 OpenAI MSIX 包仓库（去掉只看 codex 的短路，防止漏扫 ChatGPT-Desktop）
            Dictionary<string, string> appx = (byCode.ContainsKey("codex") && byCode.ContainsKey("chatgpt"))
                ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                : ReadAppxInstalled();
            foreach (string code in Known())
            {
                if (byCode.ContainsKey(code)) continue;

                string dir = "";
                string exe = "";
                foreach (string[] row in Catalog)
                {
                    if (Norm(row[0]) != Norm(code)) continue;
                    string[] aliases = row[2].Split(';');
                    foreach (string[] reg in regs)
                    {
                        if (!NameMatchReg(reg[0], aliases)) continue;
                        ResolveInstallPathAndExe(reg[1], reg[2], out dir, out exe);
                        if (dir.Length > 0 || exe.Length > 0) break;
                    }
                    break;
                }
                if (dir.Length == 0) dir = GuessInstall(code);
                string appxDir;
                bool appxFound = appx.TryGetValue(code, out appxDir);
                if (dir.Length == 0 && appxFound) dir = appxDir;
                if (dir.Length == 0 && !appxFound) continue;
                Found f2 = new Found();
                f2.Code = code;
                f2.Running = false;
                f2.Installed = true;
                f2.InstallPath = dir;
                f2.ExePath = exe;
                f2.Source = "catalog";
                byCode[code] = f2;
                list.Add(f2);
            }

            // 未运行的用户自定义 AI：跨重启持久化保留在主看板（优先级高于自动发现）
            foreach (Cfg.CustomAgent ca in customs)
            {
                if (byCode.ContainsKey(ca.Code)) continue;
                string cdir = "";
                if (ca.ExePath.Length > 0)
                {
                    try
                    {
                        if (File.Exists(ca.ExePath)) cdir = Path.GetDirectoryName(ca.ExePath);
                        else if (Directory.Exists(ca.ExePath)) cdir = ca.ExePath;
                    }
                    catch { }
                }
                Found fc = new Found();
                fc.Code = ca.Code;
                fc.Process = ca.ProcessName;
                fc.ExePath = ca.ExePath;
                fc.Running = false;
                fc.Installed = (ca.ExePath.Length > 0 && File.Exists(ca.ExePath)) || cdir.Length > 0;
                fc.InstallPath = cdir;
                fc.Source = "custom";
                byCode[ca.Code] = fc;
                list.Add(fc);
            }

            // 名单外的新 agent：从注册表发现高置信项（带 DisplayIcon 兜底）
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Found f in list) seen.Add(Norm(f.Code));

            foreach (string[] reg in regs)
            {
                string display = CleanName(reg[0]);
                if (!LooksLikeAi(display)) continue;
                string code = Norm(display);
                if (code.Length == 0 || seen.Contains(code)) continue;
                // 已经在已知名单里的，别重复
                bool known = false;
                foreach (string k in Known()) if (Norm(k) == code) { known = true; break; }
                if (known) continue;
                if (IsDuplicateCode(code, seen)) continue;

                string regDir;
                string regExe;
                ResolveInstallPathAndExe(reg[1], reg[2], out regDir, out regExe);

                Found f3 = new Found();
                f3.Code = code;
                f3.Running = false;
                f3.Installed = true;
                f3.InstallPath = regDir;
                f3.ExePath = regExe;
                f3.AutoDiscovered = true;
                f3.Source = "registry";
                lock (discoveredLock) discovered[code] = display;
                byCode[code] = f3;
                list.Add(f3);
                seen.Add(code);
            }

            // 名单外正在运行的可见窗口进程：若已在注册表发现列表中，原地合并 Running=true + Process/ExePath，不再直接跳过
            try
            {
                foreach (Process p in procs)
                {
                    string pn = "";
                    IntPtr mw = IntPtr.Zero;
                    try { pn = p.ProcessName; mw = p.MainWindowHandle; } catch { continue; }
                    if (mw == IntPtr.Zero) continue;
                    string cleaned = CleanName(pn);
                    if (cleaned.Length < 2 || !LooksLikeAi(cleaned)) continue;
                    string code = Norm(cleaned);
                    if (code.Length == 0) continue;

                    string procExe = TryProcessPath(p);

                    // 先查是否命中已有非 Catalog 条目（按 code、stem 或 ExePath 合并运行态）
                    Found existing = null;
                    if (byCode.TryGetValue(code, out existing))
                    {
                        if (!Adapted(existing.Code))
                        {
                            existing.Running = true;
                            if (existing.Process.Length == 0) existing.Process = pn;
                            if (existing.ExePath.Length == 0 && procExe.Length > 0) existing.ExePath = procExe;
                            if (existing.InstallPath.Length == 0 && existing.ExePath.Length > 0)
                            {
                                try { existing.InstallPath = Path.GetDirectoryName(existing.ExePath); } catch { }
                            }
                        }
                        continue;
                    }

                    // 按 ExePath 或词干匹配已从注册表扫到的非 Catalog 条目
                    string stem = StripTrivialSuffix(code);
                    foreach (Found item in list)
                    {
                        if (Adapted(item.Code)) continue;
                        bool pathHit = procExe.Length > 0 && item.ExePath.Length > 0 &&
                            string.Equals(procExe, item.ExePath, StringComparison.OrdinalIgnoreCase);
                        bool stemHit = stem.Length >= 4 &&
                            string.Equals(StripTrivialSuffix(item.Code), stem, StringComparison.OrdinalIgnoreCase);
                        if (pathHit || stemHit) { existing = item; break; }
                    }
                    if (existing != null)
                    {
                        existing.Running = true;
                        if (existing.Process.Length == 0) existing.Process = pn;
                        if (existing.ExePath.Length == 0 && procExe.Length > 0) existing.ExePath = procExe;
                        if (existing.InstallPath.Length == 0 && existing.ExePath.Length > 0)
                        {
                            try { existing.InstallPath = Path.GetDirectoryName(existing.ExePath); } catch { }
                        }
                        continue;
                    }

                    bool known = false;
                    foreach (string k in Known()) if (Norm(k) == code) { known = true; break; }
                    if (known) continue;
                    if (IsDuplicateCode(code, seen)) continue;

                    Found f4 = new Found();
                    f4.Code = code;
                    f4.Process = pn;
                    f4.Running = true;
                    f4.Installed = true;
                    f4.ExePath = procExe;
                    if (procExe.Length > 0)
                    {
                        try { f4.InstallPath = Path.GetDirectoryName(procExe); } catch { }
                    }
                    f4.AutoDiscovered = true;
                    f4.Source = "process";
                    lock (discoveredLock) discovered[code] = cleaned;
                    byCode[code] = f4;
                    list.Add(f4);
                    seen.Add(code);
                }
            }
            catch { }

            // 一级目录模糊扫描 + 非 OpenAI 商店包扫描：
            // 1) 命中已在主列表的 AI -> 追加到其 DataPaths（不重复建卡）
            // 2) 未命中主列表的疑似项 -> 仅进入「疑似 AI（待你确认）」队列，不直接污染主看板
            List<Found> pending = new List<Found>();
            HashSet<string> pendingSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            list = MergeByCanonical(list);
            byCode.Clear();
            seen.Clear();
            foreach (Found item in list)
            {
                string ck = Norm(Canonical(item.Code));
                if (ck.Length > 0) { byCode[ck] = item; seen.Add(ck); }
                seen.Add(Norm(item.Code));
            }

            ScanFuzzyDirectories(list, byCode, seen, pending, pendingSeen);
            ReadOtherAppxPending(list, byCode, seen, pending, pendingSeen);
            lock (CacheLock) { cachedPending = pending; }

            return list;
            }
            finally { DisposeProcesses(procs); }
        }

        static void ScanFuzzyDirectories(
            List<Found> mainList,
            Dictionary<string, Found> byCode,
            HashSet<string> seen,
            List<Found> pending,
            HashSet<string> pendingSeen)
        {
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string localPrograms = string.IsNullOrEmpty(localAppData) ? "" : Path.Combine(localAppData, "Programs");
            string progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string progFiles86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

            // (rootPath, dotOnly, isInstallRoot)
            string[] roots = new string[] { userProfile, appData, localAppData, localPrograms, progFiles, progFiles86 };
            bool[] dotOnly = new bool[] { true, false, false, false, false, false };
            bool[] isInstallRoot = new bool[] { false, false, false, true, true, true };

            for (int r = 0; r < roots.Length; r++)
            {
                string root = roots[r];
                if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                string[] subdirs;
                try { subdirs = Directory.GetDirectories(root); }
                catch { continue; }

                foreach (string fullDir in subdirs)
                {
                    string dirName = "";
                    try { dirName = Path.GetFileName(fullDir); } catch { continue; }
                    if (string.IsNullOrEmpty(dirName)) continue;
                    if (dotOnly[r] && !dirName.StartsWith(".", StringComparison.Ordinal)) continue;

                    string cleanDir = dirName.TrimStart('.');
                    if (cleanDir.Length < 2) continue;
                    // 跳过系统/开始菜单/缓存通用目录
                    string lowDir = cleanDir.ToLowerInvariant();
                    if (lowDir == "microsoft" || lowDir == "windows" || lowDir == "start menu" ||
                        lowDir == "package cache" || lowDir == "packages" || lowDir == "temp" ||
                        lowDir == "cache" || lowDir == "common files") continue;

                    // 先检查是否对应主列表里已存在的 AI（挂到 DataPaths，不重复建卡）
                    string can = Canonical(cleanDir);
                    string normClean = Norm(cleanDir);
                    Found owner = null;
                    if (can.Length > 0 && byCode.TryGetValue(can, out owner))
                    {
                        AddDataPath(owner, fullDir);
                        continue;
                    }
                    if (normClean.Length > 0 && byCode.TryGetValue(normClean, out owner))
                    {
                        AddDataPath(owner, fullDir);
                        continue;
                    }
                    // 对带连字符的目录（如 .trae-cn / .deepseek-harness）去掉连字符再对照一次
                    string noDash = Norm(cleanDir.Replace("-", "").Replace("_", ""));
                    string canNoDash = Canonical(noDash);
                    if (canNoDash.Length > 0 && byCode.TryGetValue(canNoDash, out owner))
                    {
                        AddDataPath(owner, fullDir);
                        continue;
                    }
                    if (noDash.Length > 0 && byCode.TryGetValue(noDash, out owner))
                    {
                        AddDataPath(owner, fullDir);
                        continue;
                    }

                    // 未在主列表 -> 只有高置信 AI 词才进入「疑似 AI（待你确认）」
                    if (!LooksLikeAi(cleanDir)) continue;
                    string pcode = noDash.Length > 0 ? noDash : normClean;
                    if (pcode.Length == 0) continue;
                    if (IsDuplicateCode(pcode, seen)) continue;
                    if (IsDuplicateCode(pcode, pendingSeen)) continue;

                    Found fp = new Found();
                    fp.Code = pcode;
                    fp.Running = false;
                    fp.Installed = true;
                    fp.AutoDiscovered = true;
                    fp.PendingConfirm = true;
                    fp.Source = "fuzzy_dir";
                    if (isInstallRoot[r]) fp.InstallPath = fullDir;
                    else AddDataPath(fp, fullDir);
                    string fExe = FindPrimaryExeInDir(fullDir, cleanDir);
                    if (fExe.Length > 0)
                    {
                        fp.ExePath = fExe;
                        try
                        {
                            fp.Process = Path.GetFileNameWithoutExtension(fExe);
                            if (fp.InstallPath.Length == 0) fp.InstallPath = Path.GetDirectoryName(fExe);
                        }
                        catch { }
                    }
                    string existingCode;
                    string conflictReason;
                    if (ResolveExistingProductIdentity(pcode, fp.ExePath, fullDir, fp.Process, mainList, out existingCode, out conflictReason))
                    {
                        Found existingOwner;
                        if (byCode.TryGetValue(existingCode, out existingOwner)) AddDataPath(existingOwner, fullDir);
                        continue;
                    }
                    lock (discoveredLock)
                    {
                        if (!discovered.ContainsKey(pcode)) discovered[pcode] = cleanDir;
                    }
                    pending.Add(fp);
                    pendingSeen.Add(pcode);
                }
            }
        }

        static void ReadOtherAppxPending(List<Found> mainList, Dictionary<string, Found> byCode, HashSet<string> seen, List<Found> pending, HashSet<string> pendingSeen)
        {
            string sub = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(sub))
                {
                    if (k == null) return;
                    foreach (string name in k.GetSubKeyNames())
                    {
                        string officialCode;
                        if (IsOfficialOpenAiPackageFullName(name, out officialCode)) continue;
                        string low = name.ToLowerInvariant();
                        if (low.StartsWith("microsoft.", StringComparison.Ordinal) ||
                            low.StartsWith("windows.", StringComparison.Ordinal) ||
                            low.StartsWith("nvidia", StringComparison.Ordinal) ||
                            low.StartsWith("intel", StringComparison.Ordinal) ||
                            low.StartsWith("realtek", StringComparison.Ordinal) ||
                            low.StartsWith("adobe", StringComparison.Ordinal)) continue;

                        int us = name.IndexOf('_');
                        string family = us > 0 ? name.Substring(0, us) : name;
                        int dot = family.LastIndexOf('.');
                        string shortName = (dot >= 0 && dot + 1 < family.Length) ? family.Substring(dot + 1) : family;
                        if (!LooksLikeAi(shortName) && !LooksLikeAi(family)) continue;

                        string pcode = Norm(shortName);
                        if (pcode.Length == 0 || IsDuplicateCode(pcode, seen) || IsDuplicateCode(pcode, pendingSeen)) continue;

                        string dir = "";
                        try
                        {
                            using (RegistryKey one = k.OpenSubKey(name))
                            {
                                if (one != null)
                                {
                                    object v = one.GetValue("PackageRootFolder");
                                    if (v != null) dir = v.ToString();
                                }
                            }
                        }
                        catch { }

                        Found fp = new Found();
                        fp.Code = pcode;
                        fp.Running = false;
                        fp.Installed = true;
                        fp.InstallPath = dir;
                        fp.AutoDiscovered = true;
                        fp.PendingConfirm = true;
                        fp.Source = "appx_pending";
                        if (dir.Length > 0)
                        {
                            string aExe = FindPrimaryExeInDir(dir, shortName);
                            if (aExe.Length > 0)
                            {
                                fp.ExePath = aExe;
                                try { fp.Process = Path.GetFileNameWithoutExtension(aExe); } catch { }
                            }
                        }
                        string existingCode;
                        string conflictReason;
                        if (ResolveExistingProductIdentity(pcode, fp.ExePath, dir, fp.Process, mainList, out existingCode, out conflictReason))
                        {
                            Found existingOwner;
                            if (dir.Length > 0 && byCode.TryGetValue(existingCode, out existingOwner)) AddDataPath(existingOwner, dir);
                            continue;
                        }
                        lock (discoveredLock)
                        {
                            if (!discovered.ContainsKey(pcode)) discovered[pcode] = shortName;
                        }
                        pending.Add(fp);
                        pendingSeen.Add(pcode);
                    }
                }
            }
            catch { }
        }

        static string GuessInstall(string code)
        {
            foreach (string[] row in Catalog)
            {
                if (Norm(row[0]) != Norm(code)) continue;
                foreach (string alias in row[2].Split(';'))
                {
                    string dir = SearchInstalled(alias);
                    if (dir.Length > 0) return dir;
                }
            }
            return "";
        }

        static bool SameName(string a, string b) { return Norm(a) == Norm(b); }

        // 注册表里的显示名匹配：包含即算（"Microsoft Copilot" 里有 "Copilot"），两字中文（如「文心」）放行
        static bool NameMatchReg(string display, string[] aliases)
        {
            string d = Norm(display);
            if (d.Length == 0) return false;
            foreach (string a in aliases)
            {
                string k = Norm(a);
                if (k.Length < MinKeywordLen(k)) continue;
                if (d == k) return true;
                // 短名字（Zed、Kimi、文心 这种）只认精确或开头，防止误匹配
                if (k.Length <= 5) { if (d.StartsWith(k, StringComparison.OrdinalIgnoreCase)) return true; continue; }
                if (d.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        // 真去找：目录名对得上、而且里面确实有 exe，才算「装了」
        static string SearchInstalled(string name)
        {
            string[] keys = new string[] { name, name.Replace(" ", ""), name + " CN", name.Replace(" ", "") + "CN" };
            List<string> roots = new List<string>();
            string[] special = new string[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
            };
            foreach (string s in special) if (!string.IsNullOrEmpty(s) && Directory.Exists(s)) roots.Add(s);
            try
            {
                foreach (DriveInfo d in DriveInfo.GetDrives())
                {
                    if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
                    roots.Add(d.RootDirectory.FullName);
                }
            }
            catch { }

            foreach (string root in roots)
            {
                foreach (string key in keys)
                {
                    try
                    {
                        foreach (string dir in Directory.GetDirectories(root, "*", SearchOption.TopDirectoryOnly))
                        {
                            if (!SameName(Path.GetFileName(dir), key)) continue;
                            if (HasExe(dir)) return dir;
                        }
                    }
                    catch { }
                }
                try
                {
                    string programs = Path.Combine(root, "Programs");
                    if (Directory.Exists(programs))
                    {
                        foreach (string key in keys)
                        {
                            foreach (string dir in Directory.GetDirectories(programs, "*", SearchOption.TopDirectoryOnly))
                            {
                                if (!SameName(Path.GetFileName(dir), key)) continue;
                                if (HasExe(dir)) return dir;
                            }
                        }
                    }
                }
                catch { }
            }
            return "";
        }

        static bool HasExe(string dir)
        {
            try
            {
                foreach (string f in Directory.GetFiles(dir, "*.exe", SearchOption.TopDirectoryOnly)) return true;
                foreach (string sub in Directory.GetDirectories(dir))
                {
                    try
                    {
                        foreach (string f in Directory.GetFiles(sub, "*.exe", SearchOption.TopDirectoryOnly)) return true;
                    }
                    catch { }
                }
            }
            catch { }
            return false;
        }
    }

    // ---------------- 一张条 ----------------

    // 产物路径的存在状态：0 字节文件不算交付，读失败也不当成“没有”
}
