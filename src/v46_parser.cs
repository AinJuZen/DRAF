// 严父 DRAF · 工单与回执文本解析（Parser）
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
    static class Parser
    {
        public static string Field(string text, string key)
        {
            if (string.IsNullOrEmpty(text)) return "";
            Match m = Regex.Match(text, "^[ \\t]*" + Regex.Escape(key) + "[：:][ \\t]*(.*)$", RegexOptions.Multiline);
            if (!m.Success) return Section(text, key);   // 没有头部字段就退到 ## 小节写法
            string v = m.Groups[1].Value.Trim();
            if (v.Length > 0) return v;
            return Section(text, key);
        }

        public static string Section(string text, string key)
        {
            if (string.IsNullOrEmpty(text)) return "";
            Match m = Regex.Match(text, "(?ms)^##\\s*" + Regex.Escape(key) + "\\s*$(.*?)(?=^##\\s|\\z)");
            if (!m.Success) return "";
            foreach (string raw in m.Groups[1].Value.Split('\n'))
            {
                string s = raw.Trim().Trim('\r').Trim();
                if (s.Length == 0) continue;
                if (s.StartsWith(">") || s.StartsWith("<!--")) continue;
                return s;
            }
            return "";
        }

        public static string FirstOf(string text, params string[] keys)
        {
            foreach (string k in keys)
            {
                string v = Field(text, k);
                if (v.Length > 0) return v;
            }
            return "";
        }

        // 一次把头部字段读成字典；缺失的字段仍回退到 FirstOf 的 ## 小节写法
        public static Dictionary<string, string> HeaderMap(string text)
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(text)) return map;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                int i = 0;
                while (i < line.Length && (line[i] == ' ' || line[i] == '\t')) i++;
                if (i >= line.Length) continue;
                int cut = -1;
                for (int j = i; j < line.Length; j++)
                {
                    if (line[j] == ':' || line[j] == '：') { cut = j; break; }
                }
                if (cut <= i) continue;
                string key = line.Substring(i, cut - i).Trim();
                if (key.Length == 0) continue;
                if (map.ContainsKey(key)) continue;   // 首个匹配优先，和 Field 一致
                map[key] = line.Substring(cut + 1).Trim();
            }
            return map;
        }

        public static string FirstFrom(Dictionary<string, string> headers, string text, params string[] keys)
        {
            if (headers != null)
            {
                foreach (string k in keys)
                {
                    string v;
                    if (headers.TryGetValue(k, out v) && v.Length > 0) return v;
                }
            }
            return FirstOf(text, keys);
        }

        // 字段允许冒号、空白或紧接绝对路径，避免把“地址簿”“路径说明”识别成字段。
        // “东西在哪”额外允许非模板/示例类的中文括号备注（如“东西在哪（备注）”），但不放行“（参考模板）”。
        const string FieldBoundary = @"(?=$|[ \t:：“「""]|\x60|[A-Za-z]:[\\/]|\\\\)";
        const string WhereNote = @"(?:[ \t]*[（(](?![^）)\r\n]*(?:模板|示例|样例|参考))[^）)\r\n]{1,16}[）)])?";
        const string DeliveryHeading = @"[ \t]*#{1,6}[ \t]*东西在哪" + WhereNote + FieldBoundary + @"[ \t]*[:：]?[ \t]*";

        public static List<string> Paths(string text)
        {
            List<string> found = new List<string>();
            if (string.IsNullOrEmpty(text)) return found;

            // 统一行尾换行符（含纯 CR），再按行做 O(n) 围栏配对与提取
            if (text.IndexOf('\r') >= 0) text = text.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] lines = text.Split('\n');
            bool[] fenced = ComputeFenceMask(lines);

            // 1) “东西在哪”小节：跳过围栏内的示例标题，提取标题同行内容与正文多行列表（直到下一个未围栏 Markdown 标题或文末）
            for (int i = 0; i < lines.Length; i++)
            {
                if (fenced[i]) continue;
                Match hm = Regex.Match(lines[i], @"^" + DeliveryHeading + @"(.*)$");
                if (!hm.Success) continue;
                CollectLine(hm.Groups[1].Value, found);
                int j = i + 1;
                while (j < lines.Length)
                {
                    if (!fenced[j] && Regex.IsMatch(lines[j], @"^[ \t]*#{1,6}[ \t]+")) break;
                    if (!fenced[j]) CollectLine(lines[j], found);
                    j++;
                }
                i = j - 1;
            }

            // 2) 显式字段行：东西在哪（可带非示例括号备注） / 东西在 / 产物位置 / 输出位置 / 路径 / 地址
            for (int li2 = 0; li2 < lines.Length; li2++)
            {
                if (fenced[li2]) continue;
                string line = CleanLine(lines[li2]);
                if (line.Length == 0) continue;
                Match hm = Regex.Match(line, @"^" + DeliveryHeading + @"(.*)$");
                if (hm.Success) { CollectLine(hm.Groups[1].Value, found); continue; }
                Match lm = Regex.Match(line, @"^(?:东西在哪" + WhereNote + @"|(?:东西在|产物位置|输出位置|路径|地址))" + FieldBoundary + @"\s*[:：]?\s*(.*)$");
                if (lm.Success) CollectLine(lm.Groups[1].Value, found);
            }

            // 3) 没有显式字段：兜底只认「整行就是一个绝对路径」（允许前面带很短的标签），
            //    不把散文里引用的参考文件/模板当成交付地址（否则没交付的单会被判“已完成”）
            if (found.Count == 0) CollectWholeLines(lines, fenced, found);
            return found;
        }

        // 兜底用：整行必须本身是绝对路径；允许「产物：E:\x\y.md」这种短标签前缀
        static void CollectWholeLines(string[] lines, bool[] fenced, List<string> found)
        {
            if (lines == null || lines.Length == 0) return;
            bool exampleSection = false;
            for (int li3 = 0; li3 < lines.Length; li3++)
            {
                if (fenced[li3]) continue;
                string s = CleanLine(lines[li3]).Trim();
                if (s.Length == 0) continue;
                if (s.StartsWith("#"))
                {
                    // 明说是「示例 / 参考模板」的“东西在哪”小节：其后的独占行路径不算交付
                    exampleSection = Regex.IsMatch(s, @"^#{1,6}[ \t]*东西在哪[ \t]*[（(][^）)\r\n]*(?:模板|示例|样例|参考)");
                    continue;
                }
                if (exampleSection) continue;
                if (s.StartsWith("<!--") || s.StartsWith("|")) continue;
                if (IsExampleTripleBacktickSpan(s)) continue;
                string direct = CleanPath(s);
                if (IsPureAbsolute(direct)) { AddPath(found, direct); continue; }
                int cut = s.IndexOfAny(new char[] { ':', '：' });
                if (cut > 0 && cut <= 8)
                {
                    // 模板/示例/参考型标签（如“地址（参考模板）：”）不是交付标签，兜底不认；
                    // 普通带括号备注（如“交付（已完成）：”）仍按短标签处理
                    string label = s.Substring(0, cut);
                    if (Regex.IsMatch(label, @"(?:模板|示例|样例|参考)")) continue;
                    string after = s.Substring(cut + 1).Trim();
                    if (IsExampleTripleBacktickSpan(after)) continue;
                    string rest = CleanPath(after);
                    if (IsPureAbsolute(rest)) AddPath(found, rest);
                }
            }
        }

        static bool IsPureAbsolute(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            if (s.IndexOf('\t') >= 0 || s.IndexOf('|') >= 0 || s.IndexOf(',') >= 0) return false;
            if (!AbsolutePath(s)) return false;
            if (s.IndexOf(' ') >= 0) return File.Exists(s) || Directory.Exists(s);
            return true;
        }

        static string CleanLine(string raw)
        {
            string s = (raw ?? "").Trim().Trim('\r').Trim();
            int i = 0;
            while (i < s.Length && (s[i] == '-' || s[i] == '*' || s[i] == '>' || s[i] == ' ' || s[i] == '\t')) i++;
            return s.Substring(i).Trim();
        }

        // 剥离引用块（>）与无序列表（- / * / +）容器前缀，用于识别嵌套在列表或引用里的围栏开闭行
        static string StripFenceContainer(string raw)
        {
            string s = (raw ?? "").Trim();
            while (s.Length > 0)
            {
                if (s[0] == '>')
                {
                    s = s.Substring(1).TrimStart(' ', '\t');
                    continue;
                }
                if ((s[0] == '-' || s[0] == '*' || s[0] == '+') && s.Length >= 2 && (s[1] == ' ' || s[1] == '\t'))
                {
                    s = s.Substring(2).TrimStart(' ', '\t');
                    continue;
                }
                break;
            }
            return s;
        }

        // 围栏长度（行首 ≥3 个相同反引号或波浪号）；四反引号围栏里的 ``` 不算收尾
        static int FenceRun(string s)
        {
            if (s.Length < 3 || (s[0] != '`' && s[0] != '~')) return 0;
            int n = 0;
            while (n < s.Length && s[n] == s[0]) n++;
            return n >= 3 ? n : 0;
        }

        // 判断是否为合法围栏起行（遵循 CommonMark：反引号围栏的 info 字符串不能再含反引号，避免把行内 ```示例``` 误判为围栏）
        static bool TryParseFenceOpener(string stripped, out char fenceChar, out int runLen, out bool hasInfo)
        {
            fenceChar = '\0';
            runLen = FenceRun(stripped);
            hasInfo = false;
            if (runLen == 0) return false;
            fenceChar = stripped[0];
            string info = stripped.Substring(runLen).Trim();
            if (fenceChar == '`' && info.IndexOf('`') >= 0) return false;
            hasInfo = info.Length > 0;
            return true;
        }

        static bool IsPureFenceCloser(string stripped, out char fenceChar, out int runLen)
        {
            fenceChar = '\0';
            runLen = FenceRun(stripped);
            if (runLen == 0 || runLen != stripped.Length) return false;
            fenceChar = stripped[0];
            return true;
        }

        static bool IsSectionHeadingLine(string stripped)
        {
            return Regex.IsMatch(stripped, @"^#{2,6}[ \t]+");
        }

        // O(n) 预计算围栏掩码：
        // - 逆序统计后文可用收尾围栏的最大长度（分别统计“至文末”与“至下一 ##..###### 小节标题前”），
        //   彻底消除未闭合围栏的 O(n^2) 回溯；
        // - 裸围栏遇到 ##..###### 小节标题不跨节配对，但放行单 # 注释行；
        // - 带语言标记的围栏（如 ```markdown）允许内部出现 ## 标题，直到真正收尾围栏。
        static bool[] ComputeFenceMask(string[] lines)
        {
            int n = lines.Length;
            bool[] fenced = new bool[n];
            if (n == 0) return fenced;

            string[] stripped = new string[n];
            int[] maxTickAny = new int[n];
            int[] maxTildeAny = new int[n];
            int[] maxTickSec = new int[n];
            int[] maxTildeSec = new int[n];

            int curTickAny = 0, curTildeAny = 0;
            int curTickSec = 0, curTildeSec = 0;
            for (int i = n - 1; i >= 0; i--)
            {
                string st = StripFenceContainer(lines[i]);
                stripped[i] = st;
                maxTickAny[i] = curTickAny;
                maxTildeAny[i] = curTildeAny;
                maxTickSec[i] = curTickSec;
                maxTildeSec[i] = curTildeSec;

                char cc;
                int cr;
                if (IsPureFenceCloser(st, out cc, out cr))
                {
                    if (cc == '`')
                    {
                        if (cr > curTickAny) curTickAny = cr;
                        if (cr > curTickSec) curTickSec = cr;
                    }
                    else
                    {
                        if (cr > curTildeAny) curTildeAny = cr;
                        if (cr > curTildeSec) curTildeSec = cr;
                    }
                }
                else if (IsSectionHeadingLine(st))
                {
                    curTickSec = 0;
                    curTildeSec = 0;
                }
            }

            for (int i = 0; i < n; i++)
            {
                char oc;
                int olen;
                bool hasInfo;
                if (!TryParseFenceOpener(stripped[i], out oc, out olen, out hasInfo)) continue;

                // 围栏起行本身跳过；仅在存在可配对收尾时才屏蔽整个块，未闭合围栏不吞后文
                fenced[i] = true;
                int avail = hasInfo
                    ? (oc == '`' ? maxTickAny[i] : maxTildeAny[i])
                    : (oc == '`' ? maxTickSec[i] : maxTildeSec[i]);
                if (avail < olen) continue;

                int cj = -1;
                for (int k = i + 1; k < n; k++)
                {
                    char cc;
                    int cr;
                    if (IsPureFenceCloser(stripped[k], out cc, out cr) && cc == oc && cr >= olen)
                    {
                        cj = k;
                        break;
                    }
                    if (!hasInfo && IsSectionHeadingLine(stripped[k])) break;
                }
                if (cj > i)
                {
                    for (int k = i + 1; k <= cj; k++) fenced[k] = true;
                    i = cj;
                }
            }
            return fenced;
        }

        // 行内三反引号包裹的不存在示例路径（如 - ```C:\NotExistDir\demo.txt```）跳过；
        // 单反引号行内路径或磁盘上真实存在的路径仍正常放行。
        static bool IsExampleTripleBacktickSpan(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            string t = s.Trim();
            if (t.Length < 7 || !t.StartsWith("```") || !t.EndsWith("```")) return false;
            int openLen = 0;
            while (openLen < t.Length && t[openLen] == '`') openLen++;
            int closeLen = 0;
            while (closeLen < t.Length && t[t.Length - 1 - closeLen] == '`') closeLen++;
            if (openLen < 3 || closeLen < 3 || openLen + closeLen >= t.Length) return false;
            string inner = t.Substring(openLen, t.Length - openLen - closeLen).Trim();
            if (inner.Length == 0 || inner.IndexOf('`') >= 0) return false;
            string cleaned = CleanPath(inner);
            if (cleaned.Length > 0 && (File.Exists(cleaned) || Directory.Exists(cleaned))) return false;
            return true;
        }

        static void CollectLine(string rawLine, List<string> found)
        {
            if (string.IsNullOrEmpty(rawLine)) return;
            string s = CleanLine(rawLine);
            if (s.Length == 0) return;
            if (s.StartsWith("<!--") || s.StartsWith("#") || s.StartsWith("|")) return;
            if (IsExampleTripleBacktickSpan(s)) return;
            foreach (string one in s.Split('|'))
            {
                if (IsExampleTripleBacktickSpan(one)) continue;
                List<string> abs = ExtractPaths(one);
                if (abs.Count > 0)
                {
                    foreach (string p in abs) AddPath(found, p);
                    continue;
                }
                string p2 = CleanPath(one);
                if (p2.Length == 0) continue;
                if (p2.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                    p2.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                    p2.StartsWith("file://", StringComparison.OrdinalIgnoreCase)) continue;
                // 相对路径（带斜杠）保留，仍走“地址不全”判定；纯散文不当作路径
                if (p2.IndexOf('\\') >= 0 || p2.IndexOf('/') >= 0) AddPath(found, p2);
            }
        }

        static bool IsRemarkParen(string inside)
        {
            if (string.IsNullOrEmpty(inside)) return false;
            return Regex.IsMatch(inside, @"^(?:已验收|已确认|已完成|已交付|已提交|已更新|已归档|待验收|待确认|待复核|备注|说明|见下|见上|如上|如下|参考|可选|暂定|推荐|附|注|含.*|共\d+.*|约\d+.*)$");
        }

        static bool HasFileExtension(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            int slash = Math.Max(path.LastIndexOf('\\'), path.LastIndexOf('/'));
            int dot = path.LastIndexOf('.');
            if (dot <= slash + 1 || dot >= path.Length - 1) return false;
            int extLen = path.Length - dot - 1;
            if (extLen < 1 || extLen > 8) return false;
            for (int i = dot + 1; i < path.Length; i++)
            {
                char c = path[i];
                if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')))
                    return false;
            }
            return true;
        }

        static List<string> ExtractPaths(string s)
        {
            List<string> list = new List<string>();
            if (string.IsNullOrEmpty(s)) return list;
            foreach (Match m in Regex.Matches(s, @"(?:[A-Za-z]:[\\/]|\\\\)[^\r\n|,]*"))
            {
                string p = CleanPath(m.Value);
                if (p.Length == 0) continue;
                if (!File.Exists(p) && !Directory.Exists(p))
                {
                    // 优先从右向左在分隔符处试探真实存在的最长路径前缀，
                    // 避免把 Program Files (x86) 或 方案（终版）.md 提前截断
                    string matched = null;
                    char[] seps = new char[] { ' ', '（', '(', '，', '。', '；', ';', '、', '）', ')', '】', ']', '》' };
                    int pos = p.Length;
                    while (pos > 2)
                    {
                        int idx = p.LastIndexOfAny(seps, pos - 1);
                        if (idx <= 2) break;
                        string cand = CleanPath(p.Substring(0, idx));
                        if (cand.Length > 2 && (File.Exists(cand) || Directory.Exists(cand)))
                        {
                            // 命中项后面若还像路径片段（含斜杠等），说明只是把不存在的文件截成了父目录，继续往左找；
                            // 仅当后面是以空白或中文标点开头的备注时才接受。
                            string suf = p.Substring(idx);
                            char sc = suf.Length > 0 ? suf[0] : ' ';
                            bool noteLike = (sc == ' ' || sc == '\t' || sc == '（' || sc == '，' || sc == '。' || sc == '；' || sc == '、' || sc == '】' || sc == '》') && suf.IndexOf('\\') < 0 && suf.IndexOf('/') < 0;
                            if (noteLike) { matched = cand; break; }
                            pos = idx;
                            continue;
                        }
                        pos = idx;
                    }
                    if (matched != null)
                    {
                        p = matched;
                    }
                    else
                    {
                        // 磁盘上找不到时，只按中文备注标点截断，保留英文括号/方括号路径；
                        // （终版）.md 等文件名括号保留，但行尾“（已验收）”等状态备注括号截断。
                        int cut = -1;
                        for (int ci = 0; ci < p.Length; ci++)
                        {
                            char ch = p[ci];
                            if ("（，。；、】》".IndexOf(ch) < 0) continue;
                            if (ch == '（')
                            {
                                int close = p.IndexOf('）', ci + 1);
                                if (close > ci)
                                {
                                    string inside = p.Substring(ci + 1, close - ci - 1).Trim();
                                    bool pathLike = false;
                                    if (close == p.Length - 1)
                                    {
                                        pathLike = !IsRemarkParen(inside);
                                    }
                                    else
                                    {
                                        char after = p[close + 1];
                                        if (after == '\\' || after == '/' || after == '.') pathLike = true;
                                    }
                                    if (!pathLike && inside.IndexOf('.') >= 0) pathLike = true;
                                    if (pathLike) continue;
                                }
                            }
                            cut = ci;
                            break;
                        }
                        if (cut > 2) p = CleanPath(p.Substring(0, cut));
                        // 没有标点时，仅当前半段以“）”结尾或带有明确文件扩展名，才把尾部的“ 中文备注”裁掉，
                        // 避免误切无扩展名的中英混排文件名（如“报告 final 备注”或“我的 项目 终版”）。
                        int sp = p.LastIndexOf(' ');
                        if (sp > 2)
                        {
                            string head = p.Substring(0, sp);
                            if (head[head.Length - 1] == '）' || HasFileExtension(head))
                            {
                                string tail = p.Substring(sp + 1);
                                if (tail.Length > 0 && tail.IndexOf('\\') < 0 && tail.IndexOf('/') < 0 && tail.IndexOf('.') < 0 && Regex.IsMatch(tail, "[\\u4e00-\\u9fff]"))
                                    p = head.TrimEnd();
                            }
                        }
                    }
                }
                if (p.Length > 0) AddPath(list, p);
            }
            return list;
        }

        static string CleanPath(string s)
        {
            string p = (s ?? "").Trim().Trim('\r');
            p = p.Trim('`', '"', '\'', ' ', '\t', '<', '>', '*', '_');
            return p.TrimEnd(':', '：', ';', '；', '。', '，', '、');
        }

        static void AddPath(List<string> list, string p)
        {
            if (string.IsNullOrEmpty(p)) return;
            foreach (string old in list)
                if (string.Equals(old, p, StringComparison.OrdinalIgnoreCase)) return;
            list.Add(p);
        }

        public static bool AbsolutePath(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            if (s.Length >= 3 && char.IsLetter(s[0]) && s[1] == ':' && (s[2] == '\\' || s[2] == '/')) return true;
            return s.StartsWith(@"\\");
        }

        public static string IdOf(string file)
        {
            string name = Path.GetFileNameWithoutExtension(file);
            Match m = Regex.Match(name, "^(?:YF|T)-\\d{8}-\\d{3,}", RegexOptions.IgnoreCase);
            return m.Success ? m.Value.ToUpperInvariant() : "";
        }

        public static string SuffixOf(string file)
        {
            string name = Path.GetFileNameWithoutExtension(file);
            Match m = Regex.Match(name, "^(?:YF|T)-\\d{8}-\\d{3,}(.*)$", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.Trim().ToLowerInvariant() : "";
        }

        // 回执放错格也认：只看文件名后缀（回执/reply/receipt）。
        // 正文里的“东西在哪”不再参与分类，避免派单正文中出现这四个字被误判为回执。
        public static bool LooksLikeReply(string file, string text)
        {
            string suffix = SuffixOf(file);
            return suffix.IndexOf("回执", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   suffix.IndexOf("reply", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   suffix.IndexOf("receipt", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }

    // ---------------- 认人 ----------------

}
