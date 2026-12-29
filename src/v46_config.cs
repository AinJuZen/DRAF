// 严父 DRAF · 配置与数据模型（Workspace / Task / Cfg）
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
    class Workspace
    {
        public override string ToString() { return Name ?? ""; }

        public string Path = "";
        public string Name = "";
        public bool Hidden;
    }

    class Task
    {
        public string Path = "";
        public string Name = "";
        public Workspace Owner;
        public bool Legacy;
    }

    static class Cfg
    {
        public const string FileName = "config.ini";

        // 启动期配置问题（例如备份失败）：界面起来后提示一次，之后清空
        public static string StartupNotice = "";

        public static string ExeDir()
        {
            try { return Path.GetDirectoryName(Application.ExecutablePath); }
            catch { return Environment.CurrentDirectory; }
        }

        static string pathFileCache;

        public static string PathFile()
        {
            if (pathFileCache != null) return pathFileCache;
            string exeDir = ExeDir();
            pathFileCache = PickConfigPath(
                Path.Combine(exeDir, FileName), CanWriteDir(exeDir),
                LocalConfigFile(), LegacyConfigFiles());
            return pathFileCache;
        }

        // 配置选择：先看“谁有 workspaces”，再看存在性与可写性。
        // 不能因便携配置已存在就直接返回：此前在旧目录调整过配置的用户，
        // 便携文件里可能只有 float 之类的键，workspaces 还在 %APPDATA%。
        static string PickConfigPath(string portable, bool exeWritable, string local, string[] legacy)
        {
            List<string> all = AllConfigs(portable, local, legacy);
            string chosen = NewestWithWorkspaces(all);
            if (chosen.Length > 0)
            {
                // 目标：选中的是本地→本地；便携且可写→便携；否则按可写性
                string target;
                if (SamePath(chosen, local)) target = local;
                else if (SamePath(chosen, portable) && exeWritable) target = portable;
                else target = exeWritable ? portable : local;

                bool ok = true;
                if (!SamePath(target, chosen))
                    ok = MergeConfig(target, chosen,
                        ConfigLabel(chosen, portable, local), ConfigLabel(target, portable, local));

                // workspaces 是列表：所有配置里的条目都并进来，按路径去重，hidden 取或。
                // 并集只做一次：目标侧记 merged_from=源|mtime，源侧备份失败也不重复并
                foreach (string p in all)
                {
                    if (p.Length == 0 || !File.Exists(p) || SamePath(p, target)) continue;
                    if (!HasWorkspaces(p))
                    {
                        Program.Log("配置：跳过没有 workspaces 的 " + ConfigLabel(p, portable, local));
                        continue;
                    }
                    if (AlreadyMerged(target, p))
                    {
                        Program.Log("配置：源不比上次迁移新，跳过并集 " + ConfigLabel(p, portable, local));
                        continue;
                    }
                    if (!MergeWorkspaces(target, p, portable, local)) continue;
                    MarkMerged(target, p);   // 记账写在目标侧：源侧备份失败也不影响
                    // 源文件只备份不改名，保证旧版本回退时仍可读取 %APPDATA%
                    BackupConfig(p, portable, local);
                }
                // 只有合并到“非目标”时才把目标顶到最新；
                // 目标本身不动，保留用户手动改配置的时间
                if (!SamePath(target, chosen)) { try { File.SetLastWriteTimeUtc(target, DateTime.UtcNow); } catch { } }
                return ok ? target : chosen;
            }

            // 没有任何配置带 workspaces：按存在性/可写性走
            if (File.Exists(portable) && exeWritable) return portable;
            if (File.Exists(local)) return local;
            if (File.Exists(portable))
                return MigrateConfig(portable, local, "便携配置", "本地配置") ? local : portable;
            foreach (string old in legacy)
            {
                if (!File.Exists(old)) continue;
                return MigrateConfig(old, local, ConfigLabel(old, portable, local), "本地配置") ? local : old;
            }
            if (exeWritable) return portable;
            try { Directory.CreateDirectory(Path.GetDirectoryName(local)); } catch { }
            return local;
        }

        static List<string> AllConfigs(string portable, string local, string[] legacy)
        {
            List<string> all = new List<string>();
            all.Add(portable);
            all.Add(local);
            foreach (string p in legacy) all.Add(p);
            return all;
        }

        static string LocalConfigFile()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(Path.Combine(local, "YanFu"), FileName);
        }

        static string[] LegacyConfigFiles()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return new string[]
            {
                Path.Combine(Path.Combine(appData, "DRAF"), FileName),
                Path.Combine(Path.Combine(appData, "Drill严父"), FileName)
            };
        }

        // 有 workspaces/projects 的配置里，选修改时间最新的；并列时先枚举的便携胜
        static string NewestWithWorkspaces(List<string> all)
        {
            string best = "";
            DateTime bestAt = DateTime.MinValue;
            foreach (string p in all)
            {
                try
                {
                    if (!File.Exists(p) || !HasWorkspaces(p)) continue;
                    DateTime t = File.GetLastWriteTimeUtc(p);
                    if (best.Length == 0 || t > bestAt) { best = p; bestAt = t; }
                }
                catch { }
            }
            return best;
        }

        static bool HasWorkspaces(string path)
        {
            try
            {
                string p = path;
                if (!File.Exists(p) && File.Exists(p + ".old")) p = p + ".old";   // 写入中断只剩备份
                foreach (string raw in Fs.ReadLinesSafe(p))
                {
                    string line = raw.Trim();
                    int cut = line.IndexOf('=');
                    if (cut <= 0) continue;
                    string k = line.Substring(0, cut).Trim().ToLowerInvariant();
                    string v = line.Substring(cut + 1).Trim();
                    if ((k == "workspaces" || k == "projects") && v.Length > 0) return true;
                }
            }
            catch { }
            return false;
        }

        static bool SamePath(string a, string b)
        {
            try
            {
                return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        static string ConfigLabel(string path, string portable, string local)
        {
            if (SamePath(path, portable)) return "便携配置";
            if (SamePath(path, local)) return "本地配置";
            string dir = "";
            try { dir = Path.GetFileName(Path.GetDirectoryName(path)); } catch { }
            return string.IsNullOrEmpty(dir) ? "%APPDATA% 老配置" : "%APPDATA%\\" + dir;
        }

        // 把 source 的标量“只补缺失”，workspaces/projects 做列表并集
        static bool MergeConfig(string target, string source, string sourceLabel, string targetLabel)
        {
            try
            {
                List<string> lines = new List<string>();
                bool targetReadFailed = false;
                if (File.Exists(target)) lines.AddRange(Fs.ReadLinesSafe(target, out targetReadFailed));
                // 目标配置存在但读不到：不能当成“空配置”去重建，否则写回只剩 merged_from 一行
                if (targetReadFailed)
                {
                    Program.LogEvery("配置读取失败|" + target, "配置读取失败，拒绝合并改写：" + target, 60);
                    return false;
                }
                bool sourceReadFailed = false;
                string[] sourceLines = Fs.ReadLinesSafe(source, out sourceReadFailed);
                if (sourceReadFailed)
                {
                    Program.LogEvery("配置读取失败|" + source, "源配置读不到，本次不合并：" + source, 60);
                    return false;
                }
                bool changed = false;
                foreach (string raw in sourceLines)
                {
                    string line = raw.Trim();
                    int cut = line.IndexOf('=');
                    if (cut <= 0) continue;
                    string key = line.Substring(0, cut).Trim();
                    string val = line.Substring(cut + 1).Trim();
                    if (IsListKey(key))
                    {
                        changed |= MergeWorkspaceKey(lines, key, val);
                        continue;
                    }
                    if (string.Equals(key, "hidden_ai", StringComparison.OrdinalIgnoreCase))
                    {
                        changed |= MergeListKey(lines, key, val, true);
                        continue;
                    }
                    if (string.Equals(key, "custom_agents", StringComparison.OrdinalIgnoreCase))
                    {
                        changed |= MergeListKey(lines, key, val, false);
                        continue;
                    }
                    int at = IndexOfKey(lines, key);
                    if (at >= 0)
                    {
                        if (ValueOf(lines[at]).Length == 0) { lines[at] = line; changed = true; }
                        continue;
                    }
                    lines.Add(line);
                    changed = true;
                }
                if (changed && !WriteAtomic(target, string.Join("\r\n", lines.ToArray()) + "\r\n"))
                {
                    Program.LogEvery("配置合并失败|" + target, "配置合并失败：写入 " + target + " 失败", 60);
                    return false;
                }
                Program.Log("配置已从 " + sourceLabel + " 合并到 " + targetLabel);
                return true;
            }
            catch (Exception ex)
            {
                Program.LogEvery("配置合并失败|" + ex.Message, "配置合并失败：" + ex.Message, 60);
                return false;
            }
        }

        // 只并 workspaces/projects，不动其它键；成功返回 true
        static bool MergeWorkspaces(string target, string source, string portable, string local)
        {
            try
            {
                List<string> lines = new List<string>();
                bool targetReadFailed = false;
                if (File.Exists(target)) lines.AddRange(Fs.ReadLinesSafe(target, out targetReadFailed));
                // 同 MergeConfig：读不到就拒绝写，别拿空列表重建目标配置
                if (targetReadFailed)
                {
                    Program.LogEvery("配置读取失败|" + target, "配置读取失败，拒绝合并 workspaces：" + target, 60);
                    return false;
                }
                bool changed = false;
                foreach (string key in new string[] { "workspaces", "projects" })
                {
                    string val = ReadKey(source, key);
                    if (val.Length == 0) continue;
                    changed |= MergeWorkspaceKey(lines, key, val);
                }
                // hidden_ai / custom_agents 同样做并集合并，避免静默丢失自定义 AI 或忽略表
                changed |= MergeListKey(lines, "hidden_ai", ReadKey(source, "hidden_ai"), true);
                changed |= MergeListKey(lines, "custom_agents", ReadKey(source, "custom_agents"), false);
                if (changed && !WriteAtomic(target, string.Join("\r\n", lines.ToArray()) + "\r\n"))
                {
                    Program.LogEvery("workspaces 合并失败|" + target, "workspaces 合并失败：写入 " + target + " 失败", 60);
                    return false;
                }
                Program.Log("配置：workspaces 已合并 " + ConfigLabel(source, portable, local) +
                            " → " + ConfigLabel(target, portable, local));
                return true;
            }
            catch (Exception ex)
            {
                Program.LogEvery("workspaces 合并失败|" + ex.Message, "workspaces 合并失败：" + ex.Message, 60);
                return false;
            }
        }

        static bool IsListKey(string key)
        {
            return string.Equals(key, "workspaces", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(key, "projects", StringComparison.OrdinalIgnoreCase);
        }

        static bool MergeWorkspaceKey(List<string> lines, string key, string sourceValue)
        {
            int at = IndexOfKey(lines, key);
            string existing = at >= 0 ? ValueOf(lines[at]) : "";
            string union = UnionWorkspaces(existing, sourceValue);
            string line = key + "=" + union;
            if (at >= 0)
            {
                if (lines[at] == line) return false;
                lines[at] = line;
                return true;
            }
            lines.Add(line);
            return true;
        }

        // 自定义 AI 与忽略表均属列表型配置，合并时做并集避免条目丢失
        static bool MergeListKey(List<string> lines, string key, string sourceValue, bool hiddenList)
        {
            if (string.IsNullOrEmpty(sourceValue)) return false;
            int at = IndexOfKey(lines, key);
            string existing = at >= 0 ? ValueOf(lines[at]) : "";
            string union = hiddenList ? UnionHiddenAi(existing, sourceValue) : UnionCustomAgents(existing, sourceValue);
            string line = key + "=" + union;
            if (at >= 0)
            {
                if (lines[at] == line) return false;
                lines[at] = line;
                return true;
            }
            lines.Add(line);
            return true;
        }

        static string UnionHiddenAi(string a, string b)
        {
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> outList = new List<string>();
            foreach (string raw in ((a ?? "") + "," + (b ?? "")).Split(','))
            {
                string v = Scanner.Norm(raw);
                if (v.Length == 0 || !seen.Add(v)) continue;
                outList.Add(v);
            }
            return string.Join(",", outList.ToArray());
        }

        static string UnionCustomAgents(string a, string b)
        {
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> outRows = new List<string>();
            // 必须复用读端「按记录边界重组」解析逻辑；直接按 ';' 盲切会把含分号的异常记录拆碎
            // 幽灵 code 去重键，吞掉对方合法记录，或把同一个 AI 变成多条。
            List<string> recs = new List<string>();
            recs.AddRange(SplitCustomAgentRecords(a));
            recs.AddRange(SplitCustomAgentRecords(b));
            foreach (string raw in recs)
            {
                string row = raw.Trim();
                if (row.Length == 0) continue;
                string[] f = row.Split('|');
                string code = f.Length > 0 ? f[0].Trim() : "";
                if (f.Length == 5 && string.Equals(f[4].Trim(), CustomRecordEncodedVersion, StringComparison.Ordinal))
                    code = DecodeCustomField(code);
                string key = Scanner.Norm(Scanner.Canonical(code));
                if (key.Length == 0 || !seen.Add(key)) continue;
                outRows.Add(row);
            }
            string result = string.Join(";", outRows.ToArray());
            // 完整性护栏：合并结果必须能被同一解析器回读出相同条数，否则保留目标原值
            // 绝不让合并把配置写成自己读不回来的形态。
            if (SplitCustomAgentRecords(result).Count != outRows.Count)
            {
                Program.Log("custom_agents 合并自检失败（合并结果回读条数对不上），保留原值");
                return a ?? "";
            }
            return result;
        }

        // 按路径去重；同路径保留第一个名字，hidden 取或
        static string UnionWorkspaces(string a, string b)
        {
            Dictionary<string, string[]> map = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            List<string> order = new List<string>();
            AddWorkspaceEntries(a, map, order);
            AddWorkspaceEntries(b, map, order);
            StringBuilder sb = new StringBuilder();
            foreach (string key in order)
            {
                string[] e = map[key];
                if (sb.Length > 0) sb.Append(';');
                sb.Append(e[0]).Append('|').Append(e[1]).Append('|').Append(e[2]);
            }
            return sb.ToString();
        }

        static void AddWorkspaceEntries(string raw, Dictionary<string, string[]> map, List<string> order)
        {
            if (string.IsNullOrEmpty(raw)) return;
            foreach (string part in raw.Split(';'))
            {
                string[] f = part.Split('|');
                string path = f.Length > 0 ? f[0].Trim() : "";
                if (path.Length == 0) continue;
                string name = f.Length > 1 ? f[1].Trim() : "";
                bool hidden = f.Length > 2 && f[2].Trim() == "1";
                string key = WsKey(path);
                string[] old;
                if (map.TryGetValue(key, out old))
                {
                    if (old[1].Length == 0 && name.Length > 0) old[1] = name;
                    if (hidden) old[2] = "1";
                    continue;
                }
                map[key] = new string[] { path, name, hidden ? "1" : "0" };
                order.Add(key);
            }
        }

        // 去重键：与 Fs.Same 同口径（全路径、去尾斜杠、不区分大小写）
        static string WsKey(string path)
        {
            try { return Path.GetFullPath(path).TrimEnd('\\').ToLowerInvariant(); }
            catch { return (path ?? "").Trim().TrimEnd('\\').ToLowerInvariant(); }
        }

        static string ReadKey(string path, string key)
        {
            try
            {
                foreach (string raw in Fs.ReadLinesSafe(path))
                {
                    int cut = raw.IndexOf('=');
                    if (cut <= 0) continue;
                    if (string.Equals(raw.Substring(0, cut).Trim(), key, StringComparison.OrdinalIgnoreCase))
                        return raw.Substring(cut + 1).Trim();
                }
            }
            catch { }
            return "";
        }

        static int IndexOfKey(List<string> lines, string key)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                int cut = lines[i].IndexOf('=');
                if (cut <= 0) continue;
                if (string.Equals(lines[i].Substring(0, cut).Trim(), key, StringComparison.OrdinalIgnoreCase)) return i;
            }
            return -1;
        }

        static string ValueOf(string line)
        {
            int cut = line.IndexOf('=');
            return cut < 0 ? "" : line.Substring(cut + 1).Trim();
        }

        static bool MigrateConfig(string from, string to, string sourceLabel, string targetLabel)
        {
            try
            {
                string text = Fs.ReadTextSafe(from);
                if (!WriteAtomic(to, text))
                {
                    Program.LogEvery("配置迁移失败|" + to, "配置迁移失败：写入 " + to + " 失败", 60);
                    return false;
                }
                Program.Log("配置已从 " + sourceLabel + " 迁移到 " + targetLabel);
                return true;
            }
            catch (Exception ex)
            {
                Program.LogEvery("配置迁移失败|" + ex.Message, "配置迁移失败：" + ex.Message, 60);
                return false;
            }
        }

        // 原子写：统一委托给 Fs.Write（.tmp + .old 备份 + 失败回滚）
        static bool WriteAtomic(string target, string text)
        {
            return WriteAtomic(target, text, new UTF8Encoding(false));
        }

        // 指定编码写：统一走 Fs.Write 的强回退链（.old 备份 + 失败回滚），
        // 不再用只 File.Replace/File.Copy 的弱实现。
        static bool WriteAtomic(string target, string text, Encoding enc)
        {
            return Fs.Write(target, text, enc ?? new UTF8Encoding(false));
        }

        // 只备份不改名，保证旧版本回退时仍可读取 %APPDATA% 原文件
        static void BackupConfig(string path, string portable, string local)
        {
            try
            {
                string backup = path + ".migrated";
                File.Copy(path, backup, true);
                Program.Log("配置：已备份 " + ConfigLabel(path, portable, local) + " → .migrated（原文件保留）");
            }
            catch (Exception ex)
            {
                StartupNotice = "配置备份失败，原配置仍保留；不影响使用（详见运行日志）";
                Program.LogEvery("配置备份失败|" + ex.Message, "配置备份失败：" + ex.Message, 60);
            }
        }

        // 兼容旧迁移记账：源不比 .migrated 备份新时，视为已合并过。
        // 现在只作兼容兜底，主记账看目标侧 merged_from
        static bool SourceNewerThanBackup(string path)
        {
            try
            {
                string backup = path + ".migrated";
                if (!File.Exists(backup)) return true;
                return File.GetLastWriteTimeUtc(path) > File.GetLastWriteTimeUtc(backup);
            }
            catch { return true; }
        }

        // 目标侧记账：merged_from=源路径|源mtime tick;源路径|tick
        // 放在目标配置里，源侧备份写不进去也能记住“已经并过”
        static bool AlreadyMerged(string target, string source)
        {
            string stamp = SourceStamp(source);
            if (stamp.Length == 0) return false;
            Dictionary<string, string> map = ReadMerged(target);
            string old;
            if (map.TryGetValue(source, out old) && old == stamp) return true;
            // 兼容旧版迁移标记：目标尚未记录 merged_from 时，仍检查源侧 .migrated；
            // 判定已并过就顺手把旧记账升级到目标侧，免得以后备份被删又复活
            if (map.Count == 0)
            {
                bool done = !SourceNewerThanBackup(source);
                if (done) MarkMerged(target, source);
                return done;
            }
            return false;
        }

        static void MarkMerged(string target, string source)
        {
            string stamp = SourceStamp(source);
            if (stamp.Length == 0) return;
            try
            {
                Dictionary<string, string> map = ReadMerged(target);
                map[source] = stamp;
                StringBuilder sb = new StringBuilder();
                foreach (KeyValuePair<string, string> kv in map)
                {
                    if (sb.Length > 0) sb.Append(';');
                    sb.Append(kv.Key).Append('|').Append(kv.Value);
                }
                SetKeyInFile(target, "merged_from", sb.ToString());
            }
            catch (Exception ex)
            {
                Program.LogEvery("merged记账失败|" + ex.Message, "配置合并记账失败：" + ex.Message, 60);
            }
        }

        // 读目标配置里的 merged_from（路径不区分大小写）
        static Dictionary<string, string> ReadMerged(string target)
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string raw = ReadKey(target, "merged_from");
            foreach (string part in raw.Split(';'))
            {
                int cut = part.IndexOf('|');
                if (cut <= 0) continue;
                string p = part.Substring(0, cut).Trim();
                string t = part.Substring(cut + 1).Trim();
                if (p.Length > 0 && t.Length > 0) map[p] = t;
            }
            return map;
        }

        static string SourceStamp(string path)
        {
            try { return File.GetLastWriteTimeUtc(path).Ticks.ToString(); }
            catch { return ""; }
        }

        // 直接改目标文件里的一个键（此时 PathFile 还没定，不能走 SetMany）
        static void SetKeyInFile(string path, string key, string value)
        {
            List<string> lines = new List<string>();
            bool readFailed = false;
            if (File.Exists(path)) lines.AddRange(Fs.ReadLinesSafe(path, out readFailed));
            // 读不到就拒绝写：否则会把整份配置覆盖成只剩这一个键
            if (readFailed)
            {
                Program.LogEvery("配置读取失败|" + path, "配置读取失败，拒绝改写：" + path, 60);
                return;
            }
            int at = IndexOfKey(lines, key);
            string line = key + "=" + value;
            if (at >= 0) lines[at] = line;
            else lines.Add(line);
            string text = string.Join("\r\n", lines.ToArray()) + "\r\n";
            try
            {
                // 内容没变不写盘；用 ReadLinesSafe 重建再比，无 BOM 的 UTF-16 也能正确比对
                if (File.Exists(path) && string.Join("\r\n", Fs.ReadLinesSafe(path)) + "\r\n" == text) return;
            }
            catch { }
            // 写回原编码：别把用户的 UTF-16 / 带 BOM 的配置悄悄改成无 BOM UTF-8
            WriteAtomic(path, text, DetectWriteEncoding(path));
        }

        // 按现有文件的 BOM/NUL 分布决定写回编码；新文件仍是 UTF-8 无 BOM
        static Encoding DetectWriteEncoding(string path)
        {
            try
            {
                if (!File.Exists(path)) return new UTF8Encoding(false);
                byte[] b = File.ReadAllBytes(path);
                if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF)
                    return new UTF8Encoding(true);
                if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE)
                    return Encoding.Unicode;              // UTF-16 LE，带 BOM
                if (b.Length >= 2 && b[0] == 0xFE && b[1] == 0xFF)
                    return Encoding.BigEndianUnicode;     // UTF-16 BE，带 BOM
                if (b.Length >= 4 && (b.Length % 2) == 0)
                {
                    int nul = 0, nulOdd = 0;
                    for (int i = 0; i < b.Length; i++)
                    {
                        if (b[i] != 0) continue;
                        nul++;
                        if ((i & 1) == 1) nulOdd++;
                    }
                    // 与 Fs.ReadLinesSafe 同一套启发式：无 BOM 的 UTF-16 保持无 BOM
                    if (nul * 8 >= b.Length)
                        return nulOdd * 2 >= nul
                            ? new UnicodeEncoding(false, false)
                            : new UnicodeEncoding(true, false);
                }
                // 无 BOM 的 GBK：严格 UTF-8 解不开、严格 GBK 能解开时，写回 GBK，
                // 保留原有编码，避免将中文配置静默改写为 UTF-8。
                // 其他单字节编码（如 cp1251）会被 GBK 往返保持原字节；读侧本来就不支持，
                // 不会因写回再损失一层信息。
                try { new UTF8Encoding(false, true).GetString(b); }
                catch (DecoderFallbackException)
                {
                    try
                    {
                        Encoding strictGbk = Encoding.GetEncoding(936,
                            EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
                        strictGbk.GetString(b);
                        return Encoding.GetEncoding(936);
                    }
                    catch { }
                }
            }
            catch { }
            return new UTF8Encoding(false);
        }

        static bool CanWriteDir(string dir)
        {
            try
            {
                string cfg = Path.Combine(dir, FileName);
                // 已有配置：只开一下读写句柄，不在 exe 目录落探针文件
                if (File.Exists(cfg))
                {
                    try
                    {
                        using (FileStream fs = new FileStream(cfg, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite)) { }
                        return true;
                    }
                    catch
                    {
                        // 配置文件只读/被占用但目录可写：退回探针二次判断，别把配置悄悄挪走
                        string probe2 = Path.Combine(dir, ".yf-write-test.tmp");
                        using (FileStream fs = new FileStream(probe2, FileMode.Create, FileAccess.Write, FileShare.None)) { }
                        File.Delete(probe2);
                        return true;
                    }
                }
                string probe = Path.Combine(dir, ".yf-write-test.tmp");
                using (FileStream fs = new FileStream(probe, FileMode.Create, FileAccess.Write, FileShare.None)) { }
                File.Delete(probe);
                return true;
            }
            catch { return false; }
        }

        // 主文件缺失时先尝试把 .old 挪回来；挪不回来就直接读 .old。
        // ReadAll 和 SetMany 共用，避免“先 Get 再 Set 才保得住”的不对称。
        static string ConfigReadPath(string path)
        {
            if (File.Exists(path)) return path;
            string old = path + ".old";
            if (!File.Exists(old)) return path;
            try { File.Move(old, path); } catch { }
            return File.Exists(path) ? path : old;
        }

        static List<KeyValuePair<string, string>> ReadAll()
        {
            List<KeyValuePair<string, string>> list = new List<KeyValuePair<string, string>>();
            try
            {
                string p = ConfigReadPath(PathFile());
                if (!File.Exists(p)) return list;
                bool readFailed = false;
                foreach (string raw in Fs.ReadLinesSafe(p, out readFailed))
                {
                    string s = raw.Trim();
                    int cut = s.IndexOf('=');
                    if (cut <= 0) continue;
                    list.Add(new KeyValuePair<string, string>(
                        s.Substring(0, cut).Trim(), s.Substring(cut + 1).Trim()));
                }
                // 读失败不能静默：上层会按默认值跑（工作区列表看着像被清空）
                if (readFailed)
                    Program.LogEvery("配置读取失败|" + p, "配置读取失败（占用/权限），本次按默认值运行：" + p, 60);
            }
            catch (Exception ex)
            {
                Program.LogEvery("配置读取失败|" + ex.Message, "配置读取失败：" + ex.Message, 60);
            }
            return list;
        }

        // 我不想看到的 AI（只是不显示，软件还在）
        public static List<string> HiddenAi()
        {
            List<string> list = new List<string>();
            string raw = Get("hidden_ai", "");
            foreach (string s in raw.Split(','))
            {
                string v = Scanner.Norm(s);
                if (v.Length > 0 && !list.Contains(v)) list.Add(v);
            }
            return list;
        }

        // 解除忽略：手动加回来 / 设为主管时用；返回 false = 配置没写进去
        public static bool UnhideAi(string code)
        {
            List<string> list = HiddenAi();
            string v = Scanner.Norm(Scanner.Canonical(code));
            if (!list.Remove(v)) return true;   // 本来就没忽略，不用写
            return SetHiddenAi(list);
        }

        public static bool SetHiddenAi(List<string> list)
        {
            List<string> clean = new List<string>();
            foreach (string s in list)
            {
                string v = Scanner.Norm(s);
                if (v.Length > 0 && !clean.Contains(v)) clean.Add(v);
            }
            return Set("hidden_ai", string.Join(",", clean.ToArray()));
        }

        // 用户手动添加或从「疑似 AI」确认的自定义 AI：落 config.ini 的 custom_agents
        // 旧记录（4 字段无标记）：code|display|exePath|procName（严格按原文读取，绝不做百分号解码）
        // 仅在字段含 ; 或 | 时启用 5 字段显式版本标记 v2：code|encDisplay|encExePath|encProcName|v2
        public class CustomAgent
        {
            public string Code = "";
            public string Display = "";
            public string ExePath = "";
            public string ProcessName = "";
        }

        const string CustomRecordEncodedVersion = "v2";

        static bool HasForbiddenCustomControlChars(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            return s.IndexOf('\r') >= 0 || s.IndexOf('\n') >= 0 || s.IndexOf('\0') >= 0;
        }

        static bool NeedsCustomEncoding(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            return s.IndexOf(';') >= 0 || s.IndexOf('|') >= 0;
        }

        static string EncodeCustomField(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string t = s.Trim();
            StringBuilder sb = new StringBuilder(t.Length);
            for (int i = 0; i < t.Length; i++)
            {
                char c = t[i];
                if (c == '%') sb.Append("%25");
                else if (c == ';') sb.Append("%3B");
                else if (c == '|') sb.Append("%7C");
                else if (c == '\r') sb.Append("%0D");
                else if (c == '\n') sb.Append("%0A");
                else sb.Append(c);
            }
            return sb.ToString();
        }

        static string DecodeCustomField(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            StringBuilder sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '%' && i + 2 < s.Length)
                {
                    string hex = s.Substring(i + 1, 2).ToUpperInvariant();
                    if (hex == "25") { sb.Append('%'); i += 2; continue; }
                    if (hex == "3B") { sb.Append(';'); i += 2; continue; }
                    if (hex == "7C") { sb.Append('|'); i += 2; continue; }
                    if (hex == "0D") { sb.Append('\r'); i += 2; continue; }
                    if (hex == "0A") { sb.Append('\n'); i += 2; continue; }
                }
                sb.Append(s[i]);
            }
            return sb.ToString().Trim();
        }

        // ';' 既可能是记录分隔符，也可能是历史异常写入的 code 内容。
        // 重组规则（按「像一条记录才收」）：
        //   - 4 字段 = 旧式记录；5 字段且末段 v2 = v2 记录；
        //   - 都不像就把下一段拼回来再判（兼容历史含 ';' 的异常 code）；
        //   - 但拼接只会让 '|' 变多：字段数一旦 > 5 就永远不可能再合法 →
        //     立刻把已累积的当畸形记录吐出、从当前段重新开始（不吞并下一条）；
        //   - 空段直接丢弃（避免连续或前导 ';' 污染下一条代号）。
        static List<string> SplitCustomAgentRecords(string raw)
        {
            List<string> recs = new List<string>();
            if (string.IsNullOrEmpty(raw)) return recs;
            string cur = "";
            foreach (string segRaw in raw.Split(';'))
            {
                string seg = segRaw;
                if (seg.Trim().Length == 0) continue;
                string probe = cur.Length > 0 ? (cur + ";" + seg) : seg;
                string[] pf = probe.Split('|');
                if (pf.Length > 5 && cur.Length > 0)
                {
                    recs.Add(cur.Trim());
                    cur = seg;
                }
                else
                {
                    cur = probe;
                }
                string[] f = cur.Split('|');
                bool valid = f.Length == 4 || (f.Length == 5 && string.Equals(f[4].Trim(), CustomRecordEncodedVersion, StringComparison.Ordinal));
                if (valid)
                {
                    recs.Add(cur.Trim());
                    cur = "";
                }
            }
            if (cur.Trim().Length > 0) recs.Add(cur.Trim());
            return recs;
        }

        static readonly object CustomCacheLock = new object();
        static List<CustomAgent> cachedCustomAgents;
        static string cachedCustomPath = "";
        static long cachedCustomTicks = -1;
        static long cachedCustomLen = -1;

        static void InvalidateCustomCache()
        {
            lock (CustomCacheLock)
            {
                cachedCustomAgents = null;
                cachedCustomPath = "";
                cachedCustomTicks = -1;
                cachedCustomLen = -1;
            }
        }

        static List<CustomAgent> CloneCustomAgents(List<CustomAgent> src)
        {
            List<CustomAgent> copy = new List<CustomAgent>(src.Count);
            foreach (CustomAgent ca in src)
            {
                CustomAgent c = new CustomAgent();
                c.Code = ca.Code;
                c.Display = ca.Display;
                c.ExePath = ca.ExePath;
                c.ProcessName = ca.ProcessName;
                copy.Add(c);
            }
            return copy;
        }

        public static List<CustomAgent> CustomAgents()
        {
            string readPath = "";
            long ticks = -1;
            long len = -1;
            try
            {
                readPath = ConfigReadPath(PathFile());
                if (!string.IsNullOrEmpty(readPath) && File.Exists(readPath))
                {
                    FileInfo fi = new FileInfo(readPath);
                    ticks = fi.LastWriteTimeUtc.Ticks;
                    len = fi.Length;
                }
            }
            catch { }

            lock (CustomCacheLock)
            {
                if (cachedCustomAgents != null &&
                    string.Equals(cachedCustomPath, readPath, StringComparison.OrdinalIgnoreCase) &&
                    cachedCustomTicks == ticks &&
                    cachedCustomLen == len)
                {
                    return CloneCustomAgents(cachedCustomAgents);
                }
            }

            List<CustomAgent> list = new List<CustomAgent>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string raw = Get("custom_agents", "");
            if (!string.IsNullOrEmpty(raw))
            {
                foreach (string entry in SplitCustomAgentRecords(raw))
                {
                    string line = entry.Trim();
                    if (line.Length == 0) continue;
                    string[] parts = line.Split('|');
                    if (parts.Length == 0) continue;
                    bool isEncodedV2 = parts.Length == 5 &&
                        string.Equals(parts[4].Trim(), CustomRecordEncodedVersion, StringComparison.Ordinal);
                    string rawCode = isEncodedV2 ? DecodeCustomField(parts[0]) : parts[0].Trim();
                    string code = Scanner.Norm(Scanner.Canonical(rawCode));
                    if (code.Length == 0 || !seen.Add(code)) continue;
                    CustomAgent ca = new CustomAgent();
                    ca.Code = code;
                    string disp = parts.Length > 1 ? (isEncodedV2 ? DecodeCustomField(parts[1]) : parts[1].Trim()) : "";
                    ca.Display = disp.Length > 0 ? disp : rawCode;
                    ca.ExePath = parts.Length > 2 ? (isEncodedV2 ? DecodeCustomField(parts[2]) : parts[2].Trim()) : "";
                    ca.ProcessName = parts.Length > 3 ? (isEncodedV2 ? DecodeCustomField(parts[3]) : parts[3].Trim()) : "";
                    if (ca.ProcessName.Length == 0 && ca.ExePath.Length > 0)
                    {
                        try { ca.ProcessName = Path.GetFileNameWithoutExtension(ca.ExePath).Trim(); } catch { }
                    }
                    list.Add(ca);
                }
            }

            lock (CustomCacheLock)
            {
                cachedCustomAgents = CloneCustomAgents(list);
                cachedCustomPath = readPath ?? "";
                cachedCustomTicks = ticks;
                cachedCustomLen = len;
            }
            return list;
        }

        public static bool SetCustomAgents(List<CustomAgent> list)
        {
            List<string> rows = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (list != null)
            {
                foreach (CustomAgent ca in list)
                {
                    if (ca == null) continue;
                    string code = Scanner.Norm(Scanner.Canonical(ca.Code));
                    if (code.Length == 0 || !seen.Add(code)) continue;
                    string rawDisp = string.IsNullOrEmpty(ca.Display) ? code : ca.Display.Trim();
                    string rawExe = (ca.ExePath ?? "").Trim();
                    string rawProc = (ca.ProcessName ?? "").Trim();
                    if (HasForbiddenCustomControlChars(rawDisp) || HasForbiddenCustomControlChars(rawExe) || HasForbiddenCustomControlChars(rawProc))
                    {
                        LastSaveCustomError = "自定义 AI 字段包含非法换行或控制字符，不能无损保存。";
                        return false;
                    }
                    if (rawProc.Length == 0 && rawExe.Length > 0)
                    {
                        try { rawProc = Path.GetFileNameWithoutExtension(rawExe).Trim(); } catch { }
                    }
                    bool needEncode = NeedsCustomEncoding(code) || code.IndexOf('%') >= 0 || NeedsCustomEncoding(rawDisp) || NeedsCustomEncoding(rawExe) || NeedsCustomEncoding(rawProc);
                    if (needEncode)
                    {
                        rows.Add(EncodeCustomField(code) + "|" + EncodeCustomField(rawDisp) + "|" + EncodeCustomField(rawExe) + "|" + EncodeCustomField(rawProc) + "|" + CustomRecordEncodedVersion);
                    }
                    else
                    {
                        rows.Add(code + "|" + rawDisp + "|" + rawExe + "|" + rawProc);
                    }
                }
            }
            bool ok = Set("custom_agents", string.Join(";", rows.ToArray()));
            InvalidateCustomCache();
            return ok;
        }

        public static string LastSaveCustomError = "";
        // 仅用于隔离故障注入测试的内部钩子（生产路径恒为 null）
        internal static Func<string, bool> TestUnhideAiOverride = null;
        internal static Func<List<CustomAgent>, bool> TestRollbackSetCustomAgentsOverride = null;

        public static bool SaveCustomAgent(string code, string display, string exePath, string procName)
        {
            string err;
            return TrySaveCustomAgent(code, display, exePath, procName, out err);
        }

        public static bool TrySaveCustomAgent(string code, string display, string exePath, string procName, out string err)
        {
            err = "";
            LastSaveCustomError = "";
            if (HasForbiddenCustomControlChars(code) || HasForbiddenCustomControlChars(display) ||
                HasForbiddenCustomControlChars(exePath) || HasForbiddenCustomControlChars(procName))
            {
                err = "自定义 AI 字段包含非法换行或控制字符，不能保存。";
                LastSaveCustomError = err;
                return false;
            }
            string norm = Scanner.Norm(Scanner.Canonical(code));
            if (norm.Length == 0)
            {
                err = "自定义 AI 代号不能为空。";
                LastSaveCustomError = err;
                return false;
            }
            string cleanExe = (exePath ?? "").Trim();
            string cleanProc = (procName ?? "").Trim();
            string exeDir = "";
            if (cleanExe.Length > 0)
            {
                try { exeDir = Path.GetDirectoryName(cleanExe) ?? ""; } catch { }
            }

            // 无论 exe 是否为空，统一执行已有产品身份核对并输出明确冲突对象
            if (Scanner.Adapted(norm))
            {
                err = "已存在「" + Scanner.DisplayName(norm) + "」（" + norm + "），无需重复加入。";
                LastSaveCustomError = err;
                return false;
            }
            string existingCode;
            string reason;
            if (Scanner.ResolveExistingProductIdentity(norm, cleanExe, exeDir, cleanProc, Scanner.ScanCached(), out existingCode, out reason) &&
                !string.Equals(existingCode, norm, StringComparison.OrdinalIgnoreCase))
            {
                err = "已存在「" + Scanner.DisplayName(existingCode) + "」（" + existingCode + "），无需重复加入。";
                LastSaveCustomError = err;
                return false;
            }

            // 拒绝保存无 exe 的自定义 AI，避免产生永久不可运行的僵尸项
            if (cleanExe.Length == 0)
            {
                err = "未提供可执行文件（.exe）路径，不能保存无程序自定义 AI。";
                LastSaveCustomError = err;
                return false;
            }

            List<CustomAgent> list = CustomAgents();
            CustomAgent target = null;
            foreach (CustomAgent ca in list)
            {
                if (string.Equals(ca.Code, norm, StringComparison.OrdinalIgnoreCase)) { target = ca; break; }
            }
            if (target == null)
            {
                target = new CustomAgent();
                target.Code = norm;
                list.Add(target);
            }
            if (!string.IsNullOrEmpty(display)) target.Display = display.Trim();
            else if (target.Display.Length == 0) target.Display = code.Trim();
            target.ExePath = cleanExe;
            if (cleanProc.Length > 0) target.ProcessName = cleanProc;
            else if (target.ProcessName.Length == 0 && target.ExePath.Length > 0)
            {
                try { target.ProcessName = Path.GetFileNameWithoutExtension(target.ExePath); } catch { }
            }
            if (!SetCustomAgents(list))
            {
                err = "配置没保存成功（配置文件可能只读或不可写），详见运行日志。";
                LastSaveCustomError = err;
                return false;
            }
            return true;
        }

        // 手动添加与疑似确认共用的“保存 custom_agents + 解除忽略”事务封装。
        // UnhideAi 失败时按前置快照完整恢复（新增则删除、更新则还原旧字段），并校验补偿返回值；
        // 补偿也失败时如实报告磁盘实际残留，绝不假报回滚成功，且强制刷新缓存使其与磁盘一致。
        public static bool TrySaveCustomAgentAndUnhide(string code, string display, string exePath, string procName, out string err)
        {
            err = "";
            LastSaveCustomError = "";
            string norm = Scanner.Norm(Scanner.Canonical(code));
            List<CustomAgent> beforeList = CustomAgents();
            CustomAgent existedBefore = null;
            foreach (CustomAgent ca in beforeList)
            {
                if (string.Equals(ca.Code, norm, StringComparison.OrdinalIgnoreCase))
                {
                    existedBefore = ca;
                    break;
                }
            }

            string saveErr;
            if (!TrySaveCustomAgent(code, display, exePath, procName, out saveErr))
            {
                InvalidateCustomCache();
                Scanner.InvalidateScanCache();
                err = saveErr.Length > 0 ? saveErr : "保存自定义 AI 失败（配置文件可能只读或不可写），请检查运行日志。";
                LastSaveCustomError = err;
                return false;
            }

            bool unhid = TestUnhideAiOverride != null ? TestUnhideAiOverride(code) : UnhideAi(code);
            if (unhid)
            {
                Scanner.InvalidateScanCache();
                return true;
            }

            bool rolledBack = TestRollbackSetCustomAgentsOverride != null
                ? TestRollbackSetCustomAgentsOverride(CloneCustomAgents(beforeList))
                : SetCustomAgents(beforeList);
            InvalidateCustomCache();
            Scanner.InvalidateScanCache();

            if (rolledBack)
            {
                err = existedBefore != null
                    ? "配置没保存成功：忽略表没更新，已恢复「" + existedBefore.Display + "」的原有配置，请检查运行日志。"
                    : "配置没保存成功：忽略表没更新，已回滚本次添加，请检查运行日志。";
            }
            else
            {
                err = existedBefore != null
                    ? "配置部分写入：忽略表更新失败，且恢复「" + existedBefore.Display + "」原有配置也失败；磁盘上残留已更新的自定义 AI（" + norm + "）且仍处于忽略状态，请检查 config.ini 与运行日志。"
                    : "配置部分写入：忽略表更新失败，且回滚删除也失败；磁盘上残留新增的自定义 AI（" + norm + "）且仍处于忽略状态，请检查 config.ini 与运行日志。";
            }
            LastSaveCustomError = err;
            return false;
        }

        public static bool RemoveCustomAgent(string code)
        {
            string norm = Scanner.Norm(Scanner.Canonical(code));
            if (norm.Length == 0) return false;
            List<CustomAgent> list = CustomAgents();
            int removed = list.RemoveAll(delegate(CustomAgent ca)
            {
                return string.Equals(ca.Code, norm, StringComparison.OrdinalIgnoreCase);
            });
            if (removed == 0) return true;
            return SetCustomAgents(list);
        }

        // 开发者模式：设置窗里 Ctrl+Shift+D 切换，存在 config.ini 的 dev
        public static bool Dev { get { return Get("dev", "0") == "1"; } }

        public static string Get(string key, string fallback)
        {
            foreach (KeyValuePair<string, string> kv in ReadAll())
                if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase)) return kv.Value;
            return fallback;
        }

        public static bool Set(string key, string value)
        {
            List<KeyValuePair<string, string>> one = new List<KeyValuePair<string, string>>();
            one.Add(new KeyValuePair<string, string>(key, value ?? ""));
            return SetMany(one);
        }

        public static bool SetMany(List<KeyValuePair<string, string>> pairs)
        {
            try
            {
                string target = PathFile();
                string readPath = ConfigReadPath(target);
                List<string> lines = new List<string>();
                HashSet<string> written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                int readableKeys = 0;
                int suspiciousLines = 0;
                bool readFailed = false;
                // 先按原文保留注释、空行和顺序；只改命中的 key
                if (File.Exists(readPath))
                {
                    foreach (string raw in Fs.ReadLinesSafe(readPath, out readFailed))
                    {
                        string s = raw.Trim();
                        if (s.Length == 0 || s[0] == '#' || s[0] == ';') { lines.Add(raw); continue; }
                        int cut = s.IndexOf('=');
                        // 只有真正的二进制/替换字符才算可疑；“这一行没有等号”是正常文本，原样保留
                        if (raw.IndexOf('\0') >= 0 || raw.IndexOf('\uFFFD') >= 0)
                        {
                            suspiciousLines++;
                            lines.Add(raw);
                            continue;
                        }
                        if (cut <= 0) { lines.Add(raw); continue; }
                        string key = s.Substring(0, cut).Trim();
                        if (!KeyLooksReadable(key))
                        {
                            suspiciousLines++;
                            lines.Add(raw);
                            continue;
                        }
                        readableKeys++;
                        KeyValuePair<string, string> hit = new KeyValuePair<string, string>();
                        bool found = false;
                        foreach (KeyValuePair<string, string> p in pairs)
                        {
                            if (!string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase)) continue;
                            hit = p;
                            found = true;
                            break;
                        }
                        if (!found) { lines.Add(raw); continue; }
                        if (written.Contains(key)) { lines.Add(raw); continue; }   // 同键多行只改第一处，后面的原样保留
                        lines.Add(hit.Key + "=" + hit.Value);
                        written.Add(key);
                    }
                }
                // 文件存在但读不到：不能当成“空配置”去覆盖，否则会把 workspaces 全清掉。
                if (readFailed)
                {
                    Program.LogEvery("配置写入拒绝|" + target,
                        "配置写入拒绝：原配置读不到（占用/权限），本次未写盘", 60);
                    return false;
                }
                // 文件存在但读不出一个合法 key，说明多半是编码没认对（例如无 BOM 的 UTF-16 中文）。
                // 宁可这次不保存并留日志，也不要把乱码行原样拼回去写坏用户配置。
                if (File.Exists(readPath) && readableKeys == 0 && suspiciousLines > 0)
                {
                    Program.LogEvery("配置写入拒绝|" + target,
                        "配置写入拒绝：读不出合法 key=value，疑似编码损坏，本次未写盘", 60);
                    return false;
                }
                foreach (KeyValuePair<string, string> p in pairs)
                {
                    if (written.Contains(p.Key)) continue;
                    lines.Add(p.Key + "=" + p.Value);
                    written.Add(p.Key);
                }
                string text = string.Join("\r\n", lines.ToArray()) + "\r\n";
                try
                {
                    // 内容没变就不写：保住用户手动改配置的时间，也少一次磁盘写
                    if (File.Exists(target) && Fs.ReadTextSafe(target) == text) return true;
                }
                catch { }
                // 写回原编码：别把用户的 UTF-16 / 带 BOM 配置悄悄改成无 BOM UTF-8
                return Fs.Write(target, text, DetectWriteEncoding(target));
            }
            catch (Exception ex)
            {
                Program.LogEvery("配置写入失败|" + ex.Message, "配置写入失败：" + ex.Message, 60);
                return false;
            }
        }

        static bool KeyLooksReadable(string key)
        {
            if (key.Length == 0) return false;
            foreach (char c in key)
            {
                if (c == '\uFFFD' || c == '\0' || c < 0x20 || c == 0x7F) return false;
            }
            return true;
        }

        public static List<Workspace> LoadWorkspaces()
        {
            List<Workspace> list = new List<Workspace>();
            string raw = Get("workspaces", "");
            string legacy = Get("projects", "");
            // 两键合并：旧配置可能只有 projects，不能因为 workspaces 非空就不看它
            if (legacy.Length > 0) raw = UnionWorkspaces(raw, legacy);
            if (raw.Length > 0)
            {
                foreach (string part in raw.Split(';'))
                {
                    string[] f = part.Split('|');
                    if (f.Length == 0 || f[0].Trim().Length == 0) continue;
                    Workspace w = new Workspace();
                    w.Path = f[0].Trim();
                    w.Name = f.Length > 1 ? f[1].Trim() : "";
                    w.Hidden = f.Length > 2 && f[2].Trim() == "1";
                    if (w.Name.Length == 0) w.Name = Fs.Name(w.Path);
                    bool dup = false;
                    foreach (Workspace x in list) if (Fs.Same(x.Path, w.Path)) { dup = true; break; }
                    if (!dup) list.Add(w);
                }
            }
            if (list.Count == 0)
            {
                string desk = Get("desk", "");
                if (desk.Length > 0 && desk != "驿站")
                {
                    Workspace w = new Workspace();
                    w.Path = desk;
                    w.Name = Fs.Name(desk);
                    list.Add(w);
                }
            }
            return list;
        }

        public static bool SaveWorkspaces(List<Workspace> list, string current)
        {
            StringBuilder sb = new StringBuilder();
            foreach (Workspace w in list)
            {
                if (sb.Length > 0) sb.Append(';');
                sb.Append(Clean(w.Path)).Append('|').Append(Clean(w.Name)).Append('|')
                  .Append(w.Hidden ? "1" : "0");
            }
            List<KeyValuePair<string, string>> pairs = new List<KeyValuePair<string, string>>();
            pairs.Add(new KeyValuePair<string, string>("workspaces", sb.ToString()));
            // projects 已并进 workspaces：清空旧键，免得以后每次读取又把它并回来
            pairs.Add(new KeyValuePair<string, string>("projects", ""));
            pairs.Add(new KeyValuePair<string, string>("current", current ?? ""));
            if (!string.IsNullOrEmpty(current)) pairs.Add(new KeyValuePair<string, string>("desk", current));
            return SetMany(pairs);
        }

        static string Clean(string s)
        {
            return (s ?? "").Replace('|', ' ').Replace(';', ' ').Trim();
        }

        public static Workspace FindWs(List<Workspace> list, string path)
        {
            foreach (Workspace w in list) if (Fs.Same(w.Path, path)) return w;
            return null;
        }
    }

    // ---------------- 解析 ----------------

}
