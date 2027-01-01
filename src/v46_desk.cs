// 严父 DRAF · 任务扫描与台账生成（Presence / Ticket / AgentView / Desk）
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
    public enum Presence { Missing, Empty, Ok, Unreadable }

    class Ticket
    {
        public string Id = "";
        public string Code = "";          // 执行格（一张单只属于一个格）
        public string Who = "";
        public string What = "";
        public string Where = "";
        public string When = "";
        public string Status = "";
        public string SaidStatus = "";    // 回执里 AI 自称的状态，只展示，不参与判定
        public string UserStatus = "";    // 用户确认的状态（已提交 / 已处理），从 .yf-status.tsv 读
        public bool HasReply;
        public bool Claimed;             // AI 领了单（文件挪进 在做\，或写了 .claim）
        public string ClaimPath = "";    // .claim 边车路径
        public DateTime ClaimAt;         // 程序第一次看见领单的时刻，用于 24 小时疑似卡住
        public bool Stuck;               // 领了超过 24 小时还没回，只做提示，不新增状态
        public string Sender = "";       // 派单人（写单的那个 AI）
        public string Created = "";      // 创建时间
        public string Modified = "";     // 文件最后改动时间
        public bool Duplicate;          // 只做标记，不覆盖状态
        public bool BadName;            // 文件名不合规，仍要显示出来，不能静默消失
        public string SendPath = "";
        public string ReplyPath = "";
        public string SendText = "";      // 扫描时读过的原文，后面不再重复读盘
        public string ReplyText = "";
        public Dictionary<string, string> SendHeaders;
        public Dictionary<string, string> ReplyHeaders;
        public List<string> Extra = new List<string>();
    }

    class AgentView
    {
        public string Code = "";
        public string Name = "";
        public bool Running;
        public bool Installed;
        public bool HasCell;
        public bool IsFather;
    }

    // ---------------- 工作区 / 任务 ----------------

    static class Desk
    {
        public const string ReadmeName = "readme.md";
        public const string LedgerName = "ledger.md";
        public const string IndexName = "index.md";
        public const string StateName = "state.ini";
        public const string AgentsName = "agents";
        public const string OutputName = "产出";
        public const string InboxName = "inbox";
        public const string OutboxName = "outbox";
        public const string LegacyTaskName = "旧任务（根目录）";
        public const string ArchiveName = "_归档";

        static readonly string[] Reserved = new string[]
        {
            IndexName, ReadmeName, LedgerName, StateName, AgentsName, OutputName, ArchiveName, "旧条"
        };

        public static bool IsReserved(string name)
        {
            foreach (string r in Reserved)
                if (string.Equals(r, name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        // ---- 工作区 ----

        // 只有带严父抬头、且不是用户自建的 index.md，才允许程序维护
        public static bool IsOwnIndexText(string text)
        {
            if (text == null) return false;
            string t = text.TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
            // 首行必须整行等于抬头，不能仅做前缀匹配（避免误认用户自建的同名变体）
            int nl = t.IndexOfAny(new char[] { '\r', '\n' });
            string firstLine = (nl >= 0 ? t.Substring(0, nl) : t).TrimEnd();   // 忽略行尾空白，避免误锁自家工作区
            return string.Equals(firstLine, "# 严父工作区", StringComparison.Ordinal);
        }

        public static bool IsWorkspace(string path)
        {
            if (!Fs.DirExists(path)) return false;
            string idx = Path.Combine(path, IndexName);
            if (!Fs.FileExists(idx)) return false;
            bool readFailed;
            string idxText = Fs.ReadOr(idx, "", out readFailed);
            if (readFailed) return true;   // 读不到（占用/权限）不等于非严父工作区
            return IsOwnIndexText(idxText);
        }

        public static void EnsureWorkspace(string path)
        {
            string error;
            if (!TryEnsureWorkspace(path, out error)) throw new IOException(error);
        }

        // 返回 false 时不写任何文件，error 里带完整路径，供 UI 明确提示
        public static bool TryEnsureWorkspace(string path, out string error)
        {
            error = "";
            try
            {
                Directory.CreateDirectory(path);
                string idx = Path.Combine(path, IndexName);
                if (Directory.Exists(idx))
                {
                    error = "写不进工作区索引：index.md 是文件夹 · " + idx;
                    return false;
                }
                if (Fs.FileExists(idx))
                {
                    bool idxReadFailed;
                    string idxText = Fs.ReadOr(idx, "", out idxReadFailed);
                    if (idxReadFailed)
                    {
                        error = "工作区索引读不到（被占用或权限不足）：" + idx;
                        return false;
                    }
                    // 已有别人的 index.md：拒绝接管，一个字节都不动
                    if (!IsOwnIndexText(idxText))
                    {
                        error = "这个文件夹已有自己的 index.md，严父不接管：" + idx;
                        return false;
                    }
                    return true;
                }
                // 没有主文件但有 .tmp/.old：可能是用户自己的文件，不能拿来当原子写的中转
                if (Fs.FileExists(idx + ".tmp") || Fs.FileExists(idx + ".old"))
                {
                    error = "文件夹里已有 index.md 的临时/备份文件，严父不接管：" + path;
                    return false;
                }
                if (!WriteIndexFile(idx, IndexText(path)))
                {
                    error = "写不进工作区索引：" + idx;
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                error = "工作区索引没建：" + path + " · " + ex.Message;
                return false;
            }
        }

        // 索引用独立随机中转名，绝不碰用户可能已有的 index.md.tmp / index.md.old
        static bool WriteIndexFile(string idx, string text)
        {
            string tag = Guid.NewGuid().ToString("N").Substring(0, 8);
            string tmp = idx + ".yf-" + tag + ".tmp";
            string backup = idx + ".yf-" + tag + ".old";
            // 该路径绕过 Fs.Write 直接写盘，同样需要登记自写标记，
            //   否则自写的 index.md 会被 MainForm.IsSelfWrite 判成「别人写的」，多触发一次文件监听扫描。
            Fs.NoteSelfWrite(idx);
            Fs.NoteSelfWrite(tmp);
            Fs.NoteSelfWrite(backup);
            try
            {
                File.WriteAllText(tmp, text, Fs.Bom);
                if (File.Exists(idx))
                {
                    try { File.Replace(tmp, idx, backup); }
                    catch
                    {
                        // 受限环境（沙箱/网络盘/非 NTFS）下 File.Replace 可能失败：先把旧文件挪成 backup，
                        //   再把新文件挪进去；失败把 backup 挪回来（与 Fs.Write 的兜底同思路）
                        bool oldMoved = false;
                        try { File.Move(idx, backup); oldMoved = true; } catch { }
                        try { File.Move(tmp, idx); }
                        catch
                        {
                            if (oldMoved) { try { if (!File.Exists(idx) && File.Exists(backup)) File.Move(backup, idx); } catch { } }
                            throw;
                        }
                    }
                    try { if (File.Exists(backup)) File.Delete(backup); } catch { }
                }
                else
                {
                    File.Move(tmp, idx);
                }
                return File.Exists(idx);
            }
            catch (Exception ex)
            {
                Program.Log("索引写入失败：" + idx + " · " + ex.Message);
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                return false;
            }
        }

        public static bool RefreshIndex(string path)
        {
            string idx = Path.Combine(path, IndexName);
            if (!Fs.FileExists(idx)) return false;              // 不替陌生目录补索引
            bool idxReadFailed;
            string old = Fs.ReadOr(idx, "", out idxReadFailed);
            if (idxReadFailed)
            {
                Program.Log("索引读不到（被占用或权限不足）：" + idx);
                return false;
            }
            if (!IsOwnIndexText(old))
            {
                Program.Log("索引跳过（不是严父的 index.md）：" + idx);
                return false;
            }
            string text = IndexText(path);
            if (old == text) return true;
            return WriteIndexFile(idx, text);
        }

        public static string IndexText(string path)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# 严父工作区");
            sb.AppendLine();
            sb.AppendLine("> 这里放任务。每个任务一个子文件夹，单、台账、产出都在自己的文件夹里。");
            sb.AppendLine("> 这份 index.md 由程序自动维护，给 AI 只读用，别手改。");
            sb.AppendLine();
            sb.AppendLine("## 任务");
            sb.AppendLine();
            List<Task> tasks = Tasks(path, null);
            if (tasks.Count == 0) sb.AppendLine("（还没有任务）");
            foreach (Task t in tasks)
            {
                string father = Supervisor(t.Path);
                sb.AppendLine("- `" + t.Name + "\\`" +
                    (father.Length > 0 ? "　主管：" + Scanner.DisplayName(father) : ""));
            }
            sb.AppendLine();
            return sb.ToString();
        }

        // 工作区里有哪些任务
        public static List<Task> Tasks(string workspace, Workspace owner)
        {
            bool failed;
            return Tasks(workspace, owner, out failed);
        }

        // failed：目录枚举抛异常（盘抖/权限），调用方据此区分“真没任务”和“这轮没读到”
        public static List<Task> Tasks(string workspace, Workspace owner, out bool failed)
        {
            List<Task> list = new List<Task>();
            failed = false;
            if (!Fs.DirExists(workspace)) return list;

            try
            {
                foreach (string dir in Directory.GetDirectories(workspace))
                {
                    string name = Path.GetFileName(dir);
                    if (IsReserved(name)) continue;
                    if (name.StartsWith(".")) continue;
                    if (!LooksLikeTask(dir)) continue;
                    Task t = new Task();
                    t.Path = dir;
                    t.Name = name;
                    t.Owner = owner;
                    list.Add(t);
                }
            }
            catch (Exception ex) { failed = true; LogScan("任务目录枚举失败", workspace, ex); }

            // 老结构：数据躺在工作区根目录，聚成一条，不搬家
            if (list.Count == 0 && HasLegacyRoot(workspace))
            {
                Task t = new Task();
                t.Path = workspace;
                t.Name = LegacyTaskName;
                t.Legacy = true;
                t.Owner = owner;
                list.Add(t);
            }

            list.Sort(delegate (Task a, Task b)
            {
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }

        static bool LooksLikeTask(string dir)
        {
            if (Fs.FileExists(Path.Combine(dir, ReadmeName))) return true;
            if (Fs.FileExists(Path.Combine(dir, LedgerName))) return true;
            if (Fs.FileExists(Path.Combine(dir, StateName))) return true;
            if (Fs.DirExists(Path.Combine(dir, AgentsName))) return true;
            if (Fs.DirExists(Path.Combine(dir, OutputName))) return true;
            return false;
        }

        // 只有 readme.md、没有 agents/ledger/state/产出 的子文件夹：
        // 更像普通项目目录，不像严父任务。选工作区时用来提醒。
        public static List<string> SuspiciousTaskChildren(string workspace)
        {
            List<string> list = new List<string>();
            if (!Fs.DirExists(workspace)) return list;
            try
            {
                foreach (string dir in Directory.GetDirectories(workspace))
                {
                    string name = Path.GetFileName(dir);
                    if (IsReserved(name)) continue;
                    if (name.StartsWith(".")) continue;
                    try { if ((File.GetAttributes(dir) & FileAttributes.Hidden) != 0) continue; }
                    catch { continue; }
                    if (!Fs.FileExists(Path.Combine(dir, ReadmeName))) continue;
                    if (Fs.DirExists(Path.Combine(dir, AgentsName))) continue;
                    if (Fs.DirExists(Path.Combine(dir, OutputName))) continue;
                    if (Fs.FileExists(Path.Combine(dir, LedgerName))) continue;
                    if (Fs.FileExists(Path.Combine(dir, StateName))) continue;
                    list.Add(name);
                }
            }
            catch { }
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list;
        }

        // 老结构：根目录直接躺着 <代号>\inbox
        public static bool HasLegacyRoot(string workspace)
        {
            if (!Fs.DirExists(workspace)) return false;
            try
            {
                foreach (string dir in Directory.GetDirectories(workspace))
                {
                    string name = Path.GetFileName(dir);
                    if (IsReserved(name)) continue;
                    if (Fs.DirExists(Path.Combine(dir, InboxName))) return true;
                    if (Fs.DirExists(Path.Combine(dir, OutboxName))) return true;
                }
            }
            catch { }
            return false;
        }

        // ---- 任务 ----

        public static void EnsureTaskFolder(string taskPath)
        {
            Directory.CreateDirectory(taskPath);
            Directory.CreateDirectory(Path.Combine(taskPath, AgentsName));
            Directory.CreateDirectory(Path.Combine(taskPath, OutputName));

            string readme = Path.Combine(taskPath, ReadmeName);
            string ledger = Path.Combine(taskPath, LedgerName);
            string state = Path.Combine(taskPath, StateName);
            // 先整体预检：有同名文件夹挡路就一个文件都不写，避免半套任务
            if (Directory.Exists(readme)) throw new IOException("写不进必要文件（同名文件夹挡路）：" + readme);
            if (Directory.Exists(ledger)) throw new IOException("写不进必要文件（同名文件夹挡路）：" + ledger);
            if (Directory.Exists(state)) throw new IOException("写不进必要文件（同名文件夹挡路）：" + state);

            EnsureFile(readme, TaskReadme(taskPath), Fs.Bom);
            EnsureFile(ledger, LedgerIntro() + LedgerBlock(taskPath, new List<Ticket>()), Fs.Bom);
            EnsureFile(state,
                "supervisor=\r\ncreated=" + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "\r\n", Fs.NoBom);

            // 旧版遗留的边车文件补一次隐藏，升级后无需重建任务
            string statusFile = Path.Combine(taskPath, UserStatusName);
            if (File.Exists(statusFile)) Fs.MarkHidden(statusFile);
            string claimFile = Path.Combine(taskPath, ClaimTimeName);
            if (File.Exists(claimFile)) Fs.MarkHidden(claimFile);
        }

        // 必要文件写入失败时明确报错并带上路径，避免上层误报“建好了”
        static void EnsureFile(string path, string text, Encoding enc)
        {
            if (Directory.Exists(path))
                throw new IOException("写不进必要文件（同名文件夹挡路）：" + path);
            if (File.Exists(path)) return;
            if (!Fs.Write(path, text, enc) || !File.Exists(path))
                throw new IOException("写不进必要文件：" + path);
        }

        public static string TaskReadme(string taskPath)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# 这个任务怎么用");
            sb.AppendLine();
            sb.AppendLine("一个任务一个文件夹：单、台账、产出都在这儿。");
            sb.AppendLine("选一个 AI 当主管，活归它安排，结果也归它收。");
            sb.AppendLine();
            sb.AppendLine("```");
            sb.AppendLine("任务\\");
            sb.AppendLine("  readme.md       这一页");
            sb.AppendLine("  ledger.md       台账（程序自动生成）");
            sb.AppendLine("  agents\\<代号>\\");
            sb.AppendLine("    inbox\\        派给它的单");
            sb.AppendLine("    inbox\\在做\\   领走、正在干的单");
            sb.AppendLine("    outbox\\       回执");
            sb.AppendLine("  产出\\<编号>\\    这条活的产物");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("## 接单的 AI 做三件事");
            sb.AppendLine();
            sb.AppendLine("1. 看自己格子的 `inbox\\`，读单。");
            sb.AppendLine("2. 领单：把单从 `inbox\\` 挪进 `inbox\\在做\\`，或在 `inbox\\`、`inbox\\在做\\` 里写 `<编号>.claim`。");
            sb.AppendLine("3. 办完，往自己格子的 `outbox\\` 放一张同编号的回执。");
            sb.AppendLine();
            sb.AppendLine("回执四样别少：");
            sb.AppendLine();
            sb.AppendLine("1. 你干了什么（一句话）");
            sb.AppendLine("2. 怎么办的（只写跟常规做法不一样的地方）");
            sb.AppendLine("3. 什么时候（回执时间）");
            sb.AppendLine("4. 东西在哪 —— 从盘符开始的完整路径");
            sb.AppendLine();
            sb.AppendLine("`## 东西在哪` 下面写一行路径，或者直接写一行 `东西在哪：E:\\某个\\文件`，两种都认。");
            sb.AppendLine();
            sb.AppendLine("**不给地址，等于没交接。**");
            sb.AppendLine();
            sb.AppendLine("程序按这一行核对：");
            sb.AppendLine();
            sb.AppendLine("  不写这一行                             地址没写");
            sb.AppendLine("  只写相对路径，如 `产出\\结果.md`         地址不全");
            sb.AppendLine("  绝对路径指向的文件不存在，或文件夹是空的  地址失效");
            sb.AppendLine("  文件在但读不到（被占用/没权限）          地址读不到");
            sb.AppendLine("  文件在，但是 0 字节                     产物为空");
            sb.AppendLine("  路径存在、位置非空                     已完成");
            sb.AppendLine();
            sb.AppendLine("## 产物放哪");
            sb.AppendLine();
            sb.AppendLine("一个工单一个文件夹：`产出\\<编号>\\`。东西都放这里，回执里写这个文件夹里的绝对路径。");
            sb.AppendLine();
            sb.AppendLine("## 台账");
            sb.AppendLine();
            sb.AppendLine("`ledger.md` 一页表，最近的在上面；程序从文件算，不靠人填。");
            return sb.ToString();
        }

        public static string Supervisor(string taskPath)
        {
            string state = Path.Combine(taskPath, StateName);
            if (!Fs.FileExists(state)) return "";
            foreach (string raw in Fs.ReadOr(state, "").Split('\n'))
            {
                string s = raw.Trim().Trim('\r');
                int cut = s.IndexOf('=');
                if (cut <= 0) continue;
                if (!string.Equals(s.Substring(0, cut).Trim(), "supervisor", StringComparison.OrdinalIgnoreCase)) continue;
                return s.Substring(cut + 1).Trim();
            }
            return "";
        }

        public static bool SetSupervisor(string taskPath, string code)
        {
            EnsureTaskFolder(taskPath);
            string state = Path.Combine(taskPath, StateName);
            List<string> lines = new List<string>();
            bool done = false;
            foreach (string raw in Fs.ReadOr(state, "").Split('\n'))
            {
                string s = raw.Trim().Trim('\r');
                if (s.Length == 0) continue;
                int cut = s.IndexOf('=');
                if (cut > 0 && string.Equals(s.Substring(0, cut).Trim(), "supervisor", StringComparison.OrdinalIgnoreCase))
                {
                    lines.Add("supervisor=" + code);
                    done = true;
                }
                else lines.Add(s);
            }
            if (!done) lines.Add("supervisor=" + code);
            return Fs.Write(state, string.Join("\r\n", lines.ToArray()) + "\r\n", Fs.NoBom);
        }

        // ---- 格子 ----

        public static List<string> Cells(string taskPath, bool legacy)
        {
            bool ignored;
            return Cells(taskPath, legacy, out ignored);
        }

        // 目录存在（读不到/被占用也算存在）→ true；真没有 → false。
        // 不能再用 Fs.DirExists：权限拒绝时它也返回 false，会把“读不到”当成“没有”。
        static bool DirPresent(string path, ref bool incomplete)
        {
            try { return (File.GetAttributes(path) & FileAttributes.Directory) != 0; }
            catch (FileNotFoundException) { return false; }
            catch (DirectoryNotFoundException) { return false; }
            catch { incomplete = true; return true; }
        }

        // incomplete=true：格子目录读不到（权限/占用），不是“没有格子”。
        // 不能用 Fs.DirExists 提前返回，否则会把“读不到”吞成“没有”，导致工单静默消失。
        public static List<string> Cells(string taskPath, bool legacy, out bool incomplete)
        {
            incomplete = false;
            List<string> list = new List<string>();
            string root = legacy ? taskPath : Path.Combine(taskPath, AgentsName);
            string[] dirs;
            try { dirs = Directory.GetDirectories(root); }
            catch (DirectoryNotFoundException) { return list; }
            catch (Exception ex)
            {
                incomplete = true;
                LogScan("扫格子目录失败", root, ex);
                return list;
            }
            foreach (string dir in dirs)
            {
                string name = Path.GetFileName(dir);
                if (IsReserved(name)) continue;
                if (DirPresent(Path.Combine(dir, InboxName), ref incomplete) ||
                    DirPresent(Path.Combine(dir, OutboxName), ref incomplete))
                    list.Add(name);
            }
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list;
        }

        public static string CellDir(string taskPath, bool legacy, string code)
        {
            string root = legacy ? taskPath : Path.Combine(taskPath, AgentsName);
            // 老格子名（doubao）指向已有目录，不另开双胞胎
            string canon = Scanner.Canonical(code);
            string[] tryNames = new string[] { code, canon, Scanner.DisplayName(code) };
            foreach (string n in tryNames)
            {
                if (string.IsNullOrEmpty(n)) continue;
                string dir = Path.Combine(root, n);
                if (Fs.DirExists(dir)) return dir;
            }
            return Path.Combine(root, canon);
        }

        public static string EnsureCell(string taskPath, bool legacy, string code)
        {
            string dir = CellDir(taskPath, legacy, code);
            Directory.CreateDirectory(Path.Combine(dir, InboxName));
            Directory.CreateDirectory(Path.Combine(dir, OutboxName));
            return dir;
        }

        public static string OutputDir(string taskPath, string id)
        {
            if (string.IsNullOrEmpty(id)) return Path.Combine(taskPath, OutputName);
            return Path.Combine(taskPath, OutputName, id);
        }

        // ---- 归档任务 ----

        public static string ArchiveRoot(string workspace)
        {
            return Path.Combine(workspace, ArchiveName);
        }

        public static bool ArchiveTask(Task t)
        {
            if (t == null || t.Owner == null) return false;
            // 旧结构的根目录任务禁止归档，避免把整个工作区搬进 _归档
            if (Fs.Same(t.Path, t.Owner.Path) || Fs.IsWorkspaceRootPath(t.Path))
            {
                Program.Log("拒绝归档工作区根目录：" + t.Path);
                return false;
            }
            try
            {
                string root = ArchiveRoot(t.Owner.Path);
                Directory.CreateDirectory(root);
                string target = UniqueDirPath(Path.Combine(root, t.Name));
                Directory.Move(t.Path, target);
                NoteArchivedCount(t.Owner.Path, 1);
                return true;
            }
            catch (Exception ex)
            {
                Program.Log("归档失败：" + t.Path + " · " + ex.Message);
                return false;
            }
        }

        static string UniqueDirPath(string basePath)
        {
            if (!Fs.DirExists(basePath) && !File.Exists(basePath)) return basePath;
            string stamped = basePath + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
            if (!Fs.DirExists(stamped) && !File.Exists(stamped)) return stamped;
            for (int i = 2; i < 10000; i++)
            {
                string cand = stamped + "_" + i;
                if (!Fs.DirExists(cand) && !File.Exists(cand)) return cand;
            }
            return stamped + "_" + Guid.NewGuid().ToString("N").Substring(0, 6);
        }

        public static bool UnarchiveTask(string workspace, string archivedPath)
        {
            try
            {
                string target = UniqueDirPath(Path.Combine(workspace, Path.GetFileName(archivedPath)));
                Directory.Move(archivedPath, target);
                NoteArchivedCount(workspace, -1);
                return true;
            }
            catch (Exception ex)
            {
                Program.Log("恢复归档失败：" + archivedPath + " · " + ex.Message);
                return false;
            }
        }

        // 每个工作区里被归档的任务：返回 (工作区, 归档目录路径, 名字)
        public static List<KeyValuePair<string, string>> ArchivedTasks(List<Workspace> list)
        {
            List<KeyValuePair<string, string>> found = new List<KeyValuePair<string, string>>();
            foreach (Workspace w in list)
            {
                string root = ArchiveRoot(w.Path);
                if (!Fs.DirExists(root)) continue;
                try
                {
                    foreach (string dir in Directory.GetDirectories(root))
                        found.Add(new KeyValuePair<string, string>(w.Path, dir));
                }
                catch { }
            }
            return found;
        }

        // 归档任务数：内存里记一份，UI 线程绝不为了这个数字去枚举归档目录
        //（死共享盘上 Directory.Exists 一卡就是十几秒，整个窗口跟着假死）。
        // 后台快照数绝对数、带版本号回来校正；用户当场归档/恢复先 ±1，下一轮快照再对齐。
        static readonly object ArchivedCountLock = new object();
        static readonly Dictionary<string, int> ArchivedCounts =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, int> ArchivedCountEpochs =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        // 数一遍某工作区的归档任务；只在后台线程调
        public static int CountArchivedTasks(string workspace)
        {
            try
            {
                if (string.IsNullOrEmpty(workspace)) return 0;
                string root = ArchiveRoot(workspace);
                if (!Fs.DirExists(root)) return 0;
                return Directory.GetDirectories(root).Length;
            }
            catch { return -1; }   // 读不到：这轮不知道，别把旧数字冲成 0
        }

        // 版本号要在数之前取：数完这期间用户动过手，这批旧数就不要了
        public static int ArchivedCountEpoch(string workspace)
        {
            lock (ArchivedCountLock)
            {
                int e;
                ArchivedCountEpochs.TryGetValue(workspace ?? "", out e);
                return e;
            }
        }

        // 用户动作：先按 ±1 立刻反映，并抬版本号挡住“归档前发出、归档后回来”的旧快照
        public static void NoteArchivedCount(string workspace, int delta)
        {
            if (string.IsNullOrEmpty(workspace)) return;
            lock (ArchivedCountLock)
            {
                int v;
                ArchivedCounts.TryGetValue(workspace, out v);
                v += delta;
                if (v < 0) v = 0;
                ArchivedCounts[workspace] = v;
                int e;
                ArchivedCountEpochs.TryGetValue(workspace, out e);
                ArchivedCountEpochs[workspace] = e + 1;
            }
        }

        // 后台数回来的绝对数，回到 UI 线程再合并
        public static void MergeArchivedCount(string workspace, int count, int epoch)
        {
            if (string.IsNullOrEmpty(workspace) || count < 0) return;
            lock (ArchivedCountLock)
            {
                int e;
                if (ArchivedCountEpochs.TryGetValue(workspace, out e) && e != epoch) return;
                ArchivedCounts[workspace] = count;
            }
        }

        public static int ArchivedTaskCountSum(List<Workspace> list)
        {
            if (list == null) return 0;
            int n = 0;
            lock (ArchivedCountLock)
            {
                foreach (Workspace w in list)
                {
                    if (w == null || string.IsNullOrEmpty(w.Path)) continue;
                    int v;
                    if (ArchivedCounts.TryGetValue(w.Path, out v)) n += v;
                }
            }
            return n;
        }

        // ---- 用户确认状态 ----
        // 只有界面动作会写；但同一 Windows 用户下的进程仍能伪造，别把这里当安全边界。
        // 后续若将状态目录迁至 %APPDATA%\DRAF\status\，可从结构上避免外部误改。

        public const string UserStatusName = ".yf-status.tsv";

        public static string ReadUserStatus(string taskPath, string id, string code)
        {
            DateTime at;
            string stamp;
            return ReadUserStatus(taskPath, id, code, out at, out stamp);
        }

        public static string ReadUserStatus(string taskPath, string id, string code, out DateTime at)
        {
            string stamp;
            return ReadUserStatus(taskPath, id, code, out at, out stamp);
        }

        // 用户确认仅接受这两种取值；文件中出现其他值一律忽略
        static bool ValidUserStatus(string s)
        {
            return string.Equals(s, "已提交", StringComparison.Ordinal) ||
                   string.Equals(s, "已处理", StringComparison.Ordinal);
        }

        // at：用户确认的那一刻；stamp：确认时的回执指纹（第 5 列）
        // 回执后来又被改过（指纹对不上），这条确认就作废
        public static string ReadUserStatus(string taskPath, string id, string code, out DateTime at, out string stamp)
        {
            at = DateTime.MinValue;
            stamp = "";
            try
            {
                string file = Path.Combine(taskPath, UserStatusName);
                if (!File.Exists(file)) return "";
                foreach (string line in Fs.ReadLinesSafe(file))
                {
                    string[] f = line.Split('\t');
                    if (f.Length >= 3 && f[0].Equals(id, StringComparison.OrdinalIgnoreCase) &&
                        f[1].Equals(code, StringComparison.OrdinalIgnoreCase))
                    {
                        if (!ValidUserStatus(f[2]))
                        {
                            Program.LogEvery("用户状态非法|" + taskPath + "|" + f[2],
                                "用户状态非法，已忽略：" + taskPath + " · " + f[2], 60);
                            return "";
                        }
                        if (f.Length >= 4) DateTime.TryParse(f[3], out at);
                        if (f.Length >= 5) stamp = f[4];
                        return f[2];
                    }
                }
            }
            catch (Exception ex) { LogScan("用户状态读取失败", taskPath, ex); }
            return "";
        }

        // 一次读整份 tsv，扫描时按 id|code 查；重复 key 取首个，和 ReadUserStatus 一致
        public class UserStatusRow
        {
            public string Status = "";
            public DateTime At;
            public string Stamp = "";
        }

        public static Dictionary<string, UserStatusRow> ReadUserStatusMap(string taskPath)
        {
            bool ignored;
            return ReadUserStatusMap(taskPath, out ignored);
        }

        // failed=true：整表读失败（占用/权限），这一轮不能当成“没有任何确认”。
        public static Dictionary<string, UserStatusRow> ReadUserStatusMap(string taskPath, out bool failed)
        {
            failed = false;
            Dictionary<string, UserStatusRow> map = new Dictionary<string, UserStatusRow>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string file = Path.Combine(taskPath, UserStatusName);
                if (!File.Exists(file)) return map;
                bool readFailed;
                foreach (string line in Fs.ReadLinesSafe(file, out readFailed))
                {
                    string[] f = line.Split('\t');
                    if (f.Length < 3) continue;
                    string key = f[0] + "|" + f[1];
                    if (map.ContainsKey(key)) continue;
                    if (!ValidUserStatus(f[2]))
                    {
                        Program.LogEvery("用户状态非法|" + taskPath + "|" + f[2],
                            "用户状态非法，已忽略：" + taskPath + " · " + f[2], 60);
                        continue;
                    }
                    UserStatusRow r = new UserStatusRow();
                    r.Status = f[2];
                    if (f.Length >= 4) DateTime.TryParse(f[3], out r.At);
                    if (f.Length >= 5) r.Stamp = f[4];
                    map[key] = r;
                }
                if (readFailed) failed = true;
            }
            catch (Exception ex) { failed = true; LogScan("用户状态整表读取失败", taskPath, ex); }
            return map;
        }

        // 回执指纹：长度 + 最后写入（UTC）刻度 + 内容 MD5。
        // 同长度改写在同一时间戳粒度内也能识别；同时兼容旧版仅含前两段的指纹
        public static string ReplyStamp(string replyPath)
        {
            try
            {
                FileInfo f = new FileInfo(replyPath);
                if (!f.Exists) return "";
                string hash = "";
                try
                {
                    using (MD5 md5 = MD5.Create())
                    using (FileStream fs = new FileStream(replyPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        byte[] h = md5.ComputeHash(fs);
                        StringBuilder sb = new StringBuilder(h.Length * 2);
                        foreach (byte b in h) sb.Append(b.ToString("x2"));
                        hash = sb.ToString();
                    }
                }
                catch (Exception ex)
                {
                    // 读不到就返回空：调用方保留确认，不能把“被锁着”当成“回执改了”
                    Program.LogEvery("回执指纹读不到|" + replyPath,
                        "回执指纹读不到（可能被占用），本次不判定：" + replyPath + " · " + ex.Message, 60);
                    return "";
                }
                return f.Length + ":" + f.LastWriteTimeUtc.Ticks + ":" + hash;
            }
            catch (Exception ex)
            {
                Program.LogEvery("回执指纹读不到|" + replyPath,
                    "回执指纹读不到，本次不判定：" + replyPath + " · " + ex.Message, 60);
                return "";
            }
        }

        static bool StampMatches(string current, string stored)
        {
            if (string.Equals(current, stored, StringComparison.Ordinal)) return true;
            // 旧格式 len:ticks：新格式前两段一样就认，升级后老确认不丢
            if (stored.Length > 0 && stored.IndexOf(':') == stored.LastIndexOf(':'))
                return current.StartsWith(stored + ":", StringComparison.Ordinal);
            return false;
        }

        public static bool ClearUserStatus(string taskPath, string id, string code)
        {
            lock (TaskLock(taskPath))
            {
                try
                {
                    string file = Path.Combine(taskPath, UserStatusName);
                    if (!File.Exists(file)) return true;
                    bool readFailed;
                    List<string> lines = new List<string>(Fs.ReadLinesSafe(file, out readFailed));
                    if (readFailed)
                    {
                        Program.LogEvery("用户状态读取失败|" + file,
                            "用户状态读取失败，拒绝清除：" + file, 60);
                        return false;
                    }
                    int hit = -1;
                    for (int i = 0; i < lines.Count; i++)
                    {
                        string[] f = lines[i].Split('\t');
                        if (f.Length >= 2 && f[0].Equals(id, StringComparison.OrdinalIgnoreCase) &&
                            f[1].Equals(code, StringComparison.OrdinalIgnoreCase)) { hit = i; break; }
                    }
                    if (hit < 0) return true;
                    lines.RemoveAt(hit);
                    bool ok = Fs.Write(file, string.Join("\r\n", lines.ToArray()) + "\r\n", new UTF8Encoding(false));
                    if (ok) Fs.MarkHidden(file);
                    return ok;
                }
                catch (Exception ex) { LogScan("用户状态清除失败", taskPath, ex); return false; }
            }
        }

        public static bool WriteUserStatus(string taskPath, string id, string code, string status, string replyPath)
        {
            if (!ValidUserStatus(status))
            {
                Program.LogEvery("用户状态写入非法|" + taskPath + "|" + status,
                    "拒绝写入非法用户状态：" + taskPath + " · " + status, 60);
                return false;
            }
            lock (TaskLock(taskPath))
            {
                try
                {
                    string file = Path.Combine(taskPath, UserStatusName);
                    bool readFailed = false;
                    List<string> lines = File.Exists(file)
                        ? new List<string>(Fs.ReadLinesSafe(file, out readFailed))
                        : new List<string>();
                    if (readFailed)
                    {
                        Program.LogEvery("用户状态读取失败|" + file,
                            "用户状态读取失败，拒绝覆盖：" + file, 60);
                        return false;
                    }
                    string row = id + "\t" + code + "\t" + status + "\t" +
                                 DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\t" + ReplyStamp(replyPath);
                    bool found = false;
                    for (int i = 0; i < lines.Count; i++)
                    {
                        if (lines[i].Length == 0) continue;
                        string[] f = lines[i].Split('\t');
                        if (f.Length >= 2 && f[0].Equals(id, StringComparison.OrdinalIgnoreCase) &&
                            f[1].Equals(code, StringComparison.OrdinalIgnoreCase))
                        {
                            lines[i] = row;
                            found = true;
                            break;
                        }
                    }
                    if (!found) lines.Add(row);
                    bool ok = Fs.Write(file, string.Join("\r\n", lines.ToArray()) + "\r\n", new UTF8Encoding(false));
                    if (ok) Fs.MarkHidden(file);
                    return ok;
                }
                catch (Exception ex) { LogScan("用户状态写入失败", taskPath, ex); return false; }
            }
        }

        // ---- 领单时间（.yf-claim.tsv：程序第一次看见「在做」或 .claim 的时刻） ----
        // 不拿派单文件的修改时间推：文件挪进 在做\ 后，mtime 还是写单那一刻

        public const string ClaimTimeName = ".yf-claim.tsv";

        static Dictionary<string, DateTime> ReadClaimTimes(string taskPath, out bool failed)
        {
            failed = false;
            Dictionary<string, DateTime> map = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string file = Path.Combine(taskPath, ClaimTimeName);
                if (!File.Exists(file)) return map;
                bool readFailed;
                foreach (string line in Fs.ReadLinesSafe(file, out readFailed))
                {
                    string[] f = line.Split('\t');
                    long ticks;
                    if (f.Length >= 3 && long.TryParse(f[2], out ticks))
                        map[f[0] + "|" + f[1]] = new DateTime(ticks, DateTimeKind.Utc);
                }
                if (readFailed) failed = true;
            }
            catch (Exception ex) { failed = true; LogScan("领单边车读取失败", taskPath, ex); }
            return map;
        }

        static readonly object ClaimWriteLock = new object();

        static void WriteClaimTimes(string taskPath, Dictionary<string, DateTime> map)
        {
            lock (ClaimWriteLock)
            {
                try
                {
                    List<string> keys = new List<string>(map.Keys);
                    keys.Sort(StringComparer.OrdinalIgnoreCase);
                    StringBuilder sb = new StringBuilder();
                    foreach (string k in keys)
                        sb.AppendLine(k.Replace('|', '\t') + "\t" + map[k].Ticks);
                    string file = Path.Combine(taskPath, ClaimTimeName);
                    if (Fs.Write(file, sb.ToString(), new UTF8Encoding(false))) Fs.MarkHidden(file);
                }
                catch (Exception ex) { Program.Log("领单边车写入失败：" + ex.Message); }
            }
        }

        // ---- 轮询快照（后台线程只碰这里的数据，不碰控件） ----

        public class Snapshot
        {
            public DateTime At;
            public long Seq;         // 创建时刻取号：号的大小代表数据新旧
            public long Signature;   // 内容指纹：没变就不刷 UI
            public Dictionary<string, List<Ticket>> Tickets = new Dictionary<string, List<Ticket>>(StringComparer.OrdinalIgnoreCase);
            public List<SnapshotTask> Tasks = new List<SnapshotTask>();
            public List<Scanner.Found> Agents = new List<Scanner.Found>();
            public HashSet<string> FailedWorkspaces = new HashSet<string>(StringComparer.OrdinalIgnoreCase);   // 这轮目录枚举失败的
            // 工作区在不在、盘根通不通：后台扫描时记好，UI 线程不再碰盘
            public Dictionary<string, SnapshotWorkspace> Workspaces =
                new Dictionary<string, SnapshotWorkspace>(StringComparer.OrdinalIgnoreCase);
            // 各工作区归档任务数：后台数好，UI 线程只合并（侧栏不碰盘）
            public List<SnapshotArchived> Archived = new List<SnapshotArchived>();
            // 侧栏/AI 卡片/气泡要用的数据：后台一次备好，UI 线程不再现算
            public Dictionary<string, string> Supervisors =
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public Dictionary<string, List<string>> CellsByTask =
                new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            public List<string> HiddenAi = new List<string>();
        }

        public class SnapshotArchived
        {
            public string Path = "";
            public int Count;    // -1 = 这轮没数出来（读不到盘）
            public int Epoch;    // 数之前取的用户动作版本号
        }

        public class SnapshotWorkspace
        {
            public string Path = "";
            public bool Exists;
            public bool DriveOk;
        }

        public class SnapshotTask
        {
            public string WorkspacePath = "";
            public string TaskPath = "";
            public string TaskName = "";   // 侧栏直接用，省得 UI 线程再枚举一遍
            public bool Legacy;
            public int Pending;
            public int Done;
            public bool ScanFailed;   // 这一格扫描崩了，看板不能当成“本来就没单”
        }

        // 可反射独立调用：传工作区路径数组，返回一次全量扫描结果
        public static Snapshot BuildSnapshot(string[] workspacePaths)
        {
            Snapshot s = new Snapshot();
            s.At = DateTime.Now;
            s.Seq = Desk.NextLedgerSeq();   // 与数据产生同一时刻，发布晚也不影响新旧判断
            List<Task> allTasks = new List<Task>();
            List<string> taskWs = new List<string>();
            if (workspacePaths != null)
            {
                foreach (string wp in workspacePaths)
                {
                    if (string.IsNullOrEmpty(wp)) continue;
                    SnapshotWorkspace sw = new SnapshotWorkspace();
                    sw.Path = wp;
                    sw.Exists = Fs.DirExists(wp);
                    sw.DriveOk = sw.Exists || Fs.DriveAvailable(wp);
                    s.Workspaces[wp] = sw;
                    // 归档任务数只在这数（后台线程）；工作区本身都摸不到就跳过，别把旧数字冲成 0
                    if (sw.Exists)
                    {
                        SnapshotArchived sa = new SnapshotArchived();
                        sa.Path = wp;
                        sa.Epoch = ArchivedCountEpoch(wp);
                        sa.Count = CountArchivedTasks(wp);
                        s.Archived.Add(sa);
                    }
                    Workspace w = new Workspace();
                    w.Path = wp;
                    w.Name = Fs.Name(wp);
                    bool failed;
                    foreach (Task t in Tasks(wp, w, out failed))
                    {
                        allTasks.Add(t);
                        taskWs.Add(wp);
                    }
                    if (failed) s.FailedWorkspaces.Add(wp);
                }
            }

            // 任务之间互不共享文件，按任务并行扫；每格的领单边车写入另有锁
            List<Ticket>[] results = new List<Ticket>[allTasks.Count];
            bool[] scanFailed = new bool[allTasks.Count];
            if (allTasks.Count > 0)
            {
                System.Threading.Tasks.Parallel.For(0, allTasks.Count, delegate(int i)
                {
                    // 单个任务的损坏回执不拖垮整轮：该格记空，其余任务照常显示。
                    // 目录不可读但未抛异常时，同样标记 Scan.incomplete。
                    bool incomplete;
                    try
                    {
                        results[i] = Scan(allTasks[i].Path, allTasks[i].Legacy, out incomplete);
                        if (incomplete) scanFailed[i] = true;
                    }
                    catch (Exception ex)
                    {
                        results[i] = new List<Ticket>();
                        scanFailed[i] = true;
                        LogScan("任务扫描失败", allTasks[i].Path, ex);
                    }
                });
            }

            for (int i = 0; i < allTasks.Count; i++)
            {
                List<Ticket> tk = results[i] ?? new List<Ticket>();
                s.Tickets[allTasks[i].Path] = tk;
                SnapshotTask st = new SnapshotTask();
                st.WorkspacePath = taskWs[i];
                st.TaskPath = allTasks[i].Path;
                st.TaskName = allTasks[i].Name;
                st.Legacy = allTasks[i].Legacy;
                st.ScanFailed = scanFailed[i];
                // 主管和格子也在这里读：侧栏、AI 卡片、气泡都不该在 UI 线程碰盘
                string sup = "";
                try { sup = Supervisor(allTasks[i].Path); } catch { }
                s.Supervisors[allTasks[i].Path] = sup ?? "";
                try { s.CellsByTask[allTasks[i].Path] = Cells(allTasks[i].Path, allTasks[i].Legacy); }
                catch { s.CellsByTask[allTasks[i].Path] = new List<string>(); }
                foreach (Ticket x in tk)
                {
                    // 异常单同样计入待关注项，侧栏角标与气泡需正常提示
                    if (x.Status == "待执行" || x.Status == "执行中" ||
                        x.Status == "地址没写" || x.Status == "地址不全" ||
                        x.Status == "地址失效" || x.Status == "地址读不到" ||
                        x.Status == "产物为空" || x.Status == "撞号" ||
                        x.Status == "文件名异常" || x.BadName) st.Pending++;
                    else if (x.Status == "已完成" || x.Status == "已提交" || x.Status == "已处理") st.Done++;
                }
                s.Tasks.Add(st);
            }
            s.Agents = Scanner.ScanCached();
            s.HiddenAi = Cfg.HiddenAi();
            StringBuilder sig = new StringBuilder();
            foreach (SnapshotTask st in s.Tasks)
            {
                sig.Append(st.WorkspacePath).Append('|').Append(st.TaskPath).Append('|')
                   .Append(st.Pending).Append('|').Append(st.Done).Append('|')
                   .Append(st.ScanFailed ? '1' : '0').Append('\n');
                List<Ticket> list;
                if (s.Tickets.TryGetValue(st.TaskPath, out list))
                {
                    foreach (Ticket x in list)
                        sig.Append(x.Id).Append('|').Append(x.Code).Append('|').Append(x.Status).Append('|')
                           .Append(x.Sender).Append('|').Append(x.What).Append('|').Append(x.Where).Append('|')
                           .Append(x.When).Append('|').Append(x.Created).Append('|').Append(x.Modified).Append('|')
                           .Append(x.SaidStatus).Append('|').Append(x.UserStatus).Append('|')
                           .Append(x.Claimed ? '1' : '0').Append(x.Stuck ? '1' : '0')
                           .Append(x.Duplicate ? '1' : '0')
                           // 路径和正文摘要也进签名：只改正文（长度不变）/换文件名时看板也要刷新
                           .Append('|').Append(x.SendPath).Append('|').Append(x.ReplyPath).Append('|')
                           .Append(x.ClaimPath).Append('|')
                           .Append(Fnv1a64(x.SendText ?? "")).Append('|').Append(Fnv1a64(x.ReplyText ?? ""))
                           .Append('\n');
                }
            }
            foreach (Scanner.Found f in s.Agents)
                sig.Append(f.Code).Append('|').Append(f.Running ? '1' : '0')
                   .Append(f.Installed ? '1' : '0').Append('\n');
            // 归档数变了也要发布一轮：侧栏的「已归档任务 N」得跟着走
            foreach (SnapshotArchived a in s.Archived)
                sig.Append('@').Append(a.Path).Append('|').Append(a.Count).Append('\n');
            // 主管/格子/忽略表也进签名：侧栏和 AI 卡片读的是快照，这些变了必须发布
            foreach (SnapshotTask st in s.Tasks)
            {
                string sup = "";
                s.Supervisors.TryGetValue(st.TaskPath, out sup);
                sig.Append('^').Append(st.TaskPath).Append('|').Append(st.TaskName)
                   .Append('|').Append(sup);
                List<string> cells;
                if (s.CellsByTask.TryGetValue(st.TaskPath, out cells))
                    foreach (string c in cells) sig.Append(',').Append(c);
                sig.Append('\n');
            }
            foreach (string h in s.HiddenAi) sig.Append('~').Append(h);
            s.Signature = Fnv1a64(sig.ToString());
            return s;
        }

        // 64 位 FNV-1a：避免 int 哈希碰撞导致“内容变了但不刷新”
        static long Fnv1a64(string s)
        {
            unchecked
            {
                ulong h = 14695981039346656037UL;
                for (int i = 0; i < s.Length; i++)
                {
                    h ^= s[i];
                    h *= 1099511628211UL;
                }
                return (long)h;
            }
        }

        // ---- 扫描 ----

        // 同一个任务不并发扫：用户动作与后台快照撞上时排队，避免同写一份边车
        static readonly object TaskLocksGuard = new object();
        static readonly Dictionary<string, object> TaskLocks = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

        static object TaskLock(string path)
        {
            string k = path ?? "";
            try { k = Path.GetFullPath(k).TrimEnd('\\'); } catch { }
            lock (TaskLocksGuard)
            {
                object o;
                if (!TaskLocks.TryGetValue(k, out o)) { o = new object(); TaskLocks[k] = o; }
                return o;
            }
        }

        public static List<Ticket> Scan(string taskPath, bool legacy)
        {
            bool ignored;
            return Scan(taskPath, legacy, out ignored);
        }

        // incomplete=true：某一格目录读不到（权限/占用），这一轮结果不全，不能当“没单”。
        public static List<Ticket> Scan(string taskPath, bool legacy, out bool incomplete)
        {
            lock (TaskLock(taskPath)) { return ScanCore(taskPath, legacy, out incomplete); }
        }

        static List<Ticket> ScanCore(string taskPath, bool legacy, out bool incomplete)
        {
            incomplete = false;
            Dictionary<string, Ticket> map = new Dictionary<string, Ticket>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> dupIn = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> dupOut = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> seenIn = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> seenOut = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            bool claimReadFailed, statusReadFailed;
            Dictionary<string, DateTime> claimTimes = ReadClaimTimes(taskPath, out claimReadFailed);
            Dictionary<string, UserStatusRow> userStatuses = ReadUserStatusMap(taskPath, out statusReadFailed);
            if (claimReadFailed || statusReadFailed) incomplete = true;
            HashSet<string> liveClaims = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool claimDirty = false;

            bool cellsIncomplete;
            foreach (string code in Cells(taskPath, legacy, out cellsIncomplete))
            {
                if (cellsIncomplete) incomplete = true;
                string dir = CellDir(taskPath, legacy, code);
                ScanSide(Path.Combine(dir, InboxName), false, code, taskPath, map,
                    seenIn, dupIn, seenOut, dupOut, false, ref incomplete);
                ScanClaims(Path.Combine(dir, InboxName), code, map, ref incomplete);
                ScanSide(Path.Combine(dir, InboxName, "在做"), false, code, taskPath, map,
                    seenIn, dupIn, seenOut, dupOut, true, ref incomplete);
                ScanClaims(Path.Combine(dir, InboxName, "在做"), code, map, ref incomplete);

                ScanSide(Path.Combine(dir, OutboxName), true, code, taskPath, map,
                    seenIn, dupIn, seenOut, dupOut, false, ref incomplete);
            }
            if (cellsIncomplete) incomplete = true;

            // 派单和回执可能带不同后缀（如 001.md + 001.回执.md）：
            // 先按 id|code 配成一张，再算撞号，避免把同一张单拆成两行
            MergeReplyPairs(map);

            // 同一编号出现在两个格子里：不是一张单，是撞号
            Dictionary<string, int> idCount = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (Ticket t0 in map.Values)
            {
                if (t0.BadName) continue;   // 文件名不合规不参与撞号计数
                // 只有 .claim 没有派单/回执的是孤儿领单，不算第二张单
                if (t0.SendPath.Length == 0 && t0.ReplyPath.Length == 0) continue;
                int n0;
                idCount.TryGetValue(t0.Id, out n0);
                idCount[t0.Id] = n0 + 1;
            }

            List<Ticket> list = new List<Ticket>();
            foreach (Ticket t in map.Values)
            {
                if (t.HasReply)
                {
                    string text = t.ReplyText;
                    // 回执里 AI 自称的状态：只记下来，不参与判定
                    t.SaidStatus = Parser.FirstFrom(t.ReplyHeaders, text, "状态", "处理结果");

                    List<string> paths = Parser.Paths(text);
                    if (paths.Count == 0)
                    {
                        t.Status = "地址没写";
                    }
                    else
                    {
                        bool hasAbsolute = false, missing = false, empty = false, unreadable = false;
                        string firstOk = "", firstBad = "", firstEmpty = "";
                        foreach (string p in paths)
                        {
                            string rp = p;
                            if (!Parser.AbsolutePath(rp))
                            {
                                // 相对路径只在本单 产出\<编号>\ 里认；认不到仍算地址不全
                                if (t.BadName) continue;
                                rp = ResolveOutputPath(taskPath, t.Id, rp);
                                if (rp.Length == 0) continue;
                            }
                            hasAbsolute = true;
                            Presence pr = PresentState(rp);
                            if (pr == Presence.Missing || pr == Presence.Unreadable)
                            {
                                if (pr == Presence.Missing) missing = true;
                                else unreadable = true;
                                if (firstBad.Length == 0) firstBad = rp;
                                continue;
                            }
                            if (pr == Presence.Empty)
                            {
                                empty = true;
                                if (firstEmpty.Length == 0) firstEmpty = rp;
                                continue;
                            }
                            if (firstOk.Length == 0) firstOk = rp;
                        }
                        // 有路径失效就是地址失效；一个可核对的路径都没有才报地址不全。
                        // 相对路径先按本单产出目录解析，解析不到不猜。
                        // 路径失效时，“产物位置”优先展示失效的那一条，便于定位排查
                        t.Status = missing ? "地址失效"
                                : (unreadable ? "地址读不到"
                                : (empty ? "产物为空" : (hasAbsolute ? "已完成" : "地址不全")));
                        t.Where = firstBad.Length > 0 ? firstBad
                                : (firstEmpty.Length > 0 ? firstEmpty
                                : (firstOk.Length > 0 ? firstOk : paths[0]));
                    }
                }
                else
                {
                    t.Status = t.Claimed ? "执行中" : "待执行";
                }

                // 领单时间：程序第一次看见领单时记下（边车），不拿文件 mtime 推
                if (t.Claimed && !t.HasReply)
                {
                    string ck = t.Id + "|" + t.Code;
                    liveClaims.Add(ck);
                    DateTime seen;
                    if (!claimTimes.TryGetValue(ck, out seen))
                    {
                        seen = DateTime.UtcNow;
                        claimTimes[ck] = seen;
                        claimDirty = true;
                    }
                    t.ClaimAt = seen.ToLocalTime();
                }

                // 领了超过 24 小时还没回：只做提示，状态仍是执行中
                if (t.Claimed && !t.HasReply && t.ClaimAt != DateTime.MinValue &&
                    (DateTime.Now - t.ClaimAt).TotalHours >= 24) t.Stuck = true;

                // 用户确认过，才是 已提交 / 已处理；AI 自称不算
                // 回执后来又被改过 = 又交了一版，旧的用户确认自动作废
                // 优先比确认时记下的回执指纹；旧版 4 列 tsv 没有指纹，退回按时间比
                DateTime userAt = DateTime.MinValue;
                string userStamp = "";
                t.UserStatus = "";
                UserStatusRow ur;
                if (userStatuses.TryGetValue(t.Id + "|" + t.Code, out ur))
                {
                    t.UserStatus = ur.Status;
                    userAt = ur.At;
                    userStamp = ur.Stamp;
                }
                if (t.UserStatus.Length > 0 && t.ReplyPath.Length > 0)
                {
                    try
                    {
                        if (userStamp.Length > 0)
                        {
                            string currentStamp = ReplyStamp(t.ReplyPath);
                            // 指纹读不到（占用/权限）只跳过本次判定，不能当成“回执改了”把确认清掉
                            if (currentStamp.Length > 0 && !StampMatches(currentStamp, userStamp))
                                t.UserStatus = "";
                        }
                        else if (userAt != DateTime.MinValue)
                        {
                            if (File.GetLastWriteTime(t.ReplyPath) > userAt.AddSeconds(2)) t.UserStatus = "";
                        }
                        // 既没指纹也解析不出时间：认这条确认，不静默清空
                    }
                    catch { }
                }
                // 只有回执还在、且判定为已完成，才采信用户确认；异常/无回执一律作废
                if (t.UserStatus.Length > 0 && (t.ReplyPath.Length == 0 || !t.HasReply || t.Status != "已完成"))
                    t.UserStatus = "";
                if (t.UserStatus.Length > 0) t.Status = t.UserStatus;

                // 撞号优先于一切：一张单只属于一个格；文件名不合规不参与撞号
                int count;
                idCount.TryGetValue(t.Id, out count);
                if (!t.BadName && (count > 1 || dupIn.Contains(t.Id) ||
                    dupOut.Contains(t.Id)))
                    t.Duplicate = true;
                if (t.Duplicate) t.Status = "撞号";
                if (t.BadName) t.Status = "文件名异常";
                // 疑卡只属于执行中；撞号/已提交/已处理/异常都不加疑卡后缀
                if (t.Status != "执行中") t.Stuck = false;

                // 派单人：单子里写了就照写；没写就空着，不拿当前主管补
                string sendText = t.SendPath.Length > 0 ? t.SendText
                                : (t.ReplyPath.Length > 0 ? t.ReplyText : "");
                Dictionary<string, string> hdr = t.SendPath.Length > 0 ? t.SendHeaders : t.ReplyHeaders;
                t.Sender = Parser.FirstFrom(hdr, sendText, "派", "派单人", "来自", "发单人");
                t.Created = Parser.FirstFrom(hdr, sendText, "创建", "时间", "什么时候");
                if (t.Created.Length == 0) t.Created = t.When;
                list.Add(t);
            }

            // 撤销领单、已经回执的条目不再保留；下次再领从头计时。
            // 这一轮没扫全时不能判断谁真的撤销了：不动 .yf-claim.tsv，
            // 否则 ACL 或文件占用恢复后，24h「疑卡」计时会被意外重置。
            if (!incomplete)
            {
                List<string> staleClaims = new List<string>();
                foreach (string k in claimTimes.Keys)
                    if (!liveClaims.Contains(k)) staleClaims.Add(k);
                foreach (string k in staleClaims) { claimTimes.Remove(k); claimDirty = true; }
                if (claimDirty) WriteClaimTimes(taskPath, claimTimes);
            }

            list.Sort(delegate (Ticket a, Ticket b)
            {
                int c = string.Compare(b.Id, a.Id, StringComparison.OrdinalIgnoreCase);
                if (c != 0) return c;
                return string.Compare(a.Code, b.Code, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }

        // AI 领单时写 <编号>.claim：比“挪文件”轻，也不改原单文件名
        static void ScanClaims(string dir, string code, Dictionary<string, Ticket> map, ref bool incomplete)
        {
            string[] files;
            try { files = Directory.GetFiles(dir, "*.claim", SearchOption.TopDirectoryOnly); }
            catch (DirectoryNotFoundException) { return; }
            catch (Exception ex) { incomplete = true; LogScan("扫领单标记失败", dir, ex); return; }
            foreach (string file in files)
            {
                string id = Parser.IdOf(file);
                if (id.Length == 0) continue;
                string suffix = Parser.SuffixOf(file);
                string key = id + "|" + code + "|" + suffix;
                Ticket t;
                if (!map.TryGetValue(key, out t))
                {
                    // 派单带描述后缀（001_某任务.md）时 suffix 与 <编号>.claim 不同：
                    // 回退按 id|code 找同一格子里的派单，别新建一条空幽灵单（否则误判撞号）
                    string prefix = id + "|" + code + "|";
                    foreach (KeyValuePair<string, Ticket> kv in map)
                    {
                        if (kv.Value.SendPath.Length == 0) continue;
                        if (kv.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) { t = kv.Value; break; }
                    }
                }
                if (t == null)
                {
                    t = new Ticket();
                    t.Id = id;
                    t.Code = code;
                    map[key] = t;
                }
                t.Claimed = true;
                t.ClaimPath = file;
            }
        }

        static void ScanSide(string dir, bool sideIsReply, string code, string taskPath,
            Dictionary<string, Ticket> map, HashSet<string> seenOwn, HashSet<string> dupOwn,
            HashSet<string> seenReply, HashSet<string> dupReply, bool claimed, ref bool incomplete)
        {
            string[] files;
            try { files = Directory.GetFiles(dir, "*.md", SearchOption.TopDirectoryOnly); }
            catch (DirectoryNotFoundException) { return; }
            catch (Exception ex) { incomplete = true; LogScan("扫工单目录失败", dir, ex); return; }

            foreach (string file in files)
            {
                string id = Parser.IdOf(file);
                bool readFailed;
                string text = Fs.ReadOr(file, "", out readFailed);
                if (readFailed) incomplete = true;
                bool badName = id.Length == 0;
                if (badName)
                {
                    // 文件名不合规时仍需展示，避免整行静默消失
                    id = Path.GetFileNameWithoutExtension(file).Trim();
                    if (id.Length == 0) id = "未命名";
                    string stamp = "";
                    try { stamp = File.GetLastWriteTimeUtc(file).Ticks.ToString(); } catch { }
                    Program.LogOncePerStamp("文件名不合规|" + file, stamp,
                        "文件名不合规，已按异常显示：" + file);
                }

                // 放错到 inbox 的回执也能识别：先看文件名后缀，再看内容特征
                bool isReply = sideIsReply || Parser.LooksLikeReply(file, text);
                string suffix = Parser.SuffixOf(file);
                string key = (badName ? "?" : "") + id + "|" + code + "|" + suffix;
                HashSet<string> seen = isReply ? seenReply : seenOwn;
                HashSet<string> dup = isReply ? dupReply : dupOwn;
                if (!seen.Add(key) && !badName) dup.Add(id);

                Ticket t;
                if (!map.TryGetValue(key, out t))
                {
                    t = new Ticket();
                    t.Id = id;
                    t.Code = code;
                    t.BadName = badName;
                    map[key] = t;
                }

                Dictionary<string, string> h = Parser.HeaderMap(text);
                if (isReply)
                {
                    t.HasReply = true;
                    t.ReplyPath = file;
                    t.ReplyText = text;
                    t.ReplyHeaders = h;
                    string who = Parser.FirstFrom(h, text, "回", "承接", "给");
                    t.Who = who.Length > 0 ? who : code;
                    string w = Parser.FirstFrom(h, text, "干了什么", "标题", "结果", "要什么");
                    if (w.Length > 0) t.What = w;   // 回执没写标题时，保留派单标题
                    t.When = Parser.FirstFrom(h, text, "结束", "什么时候", "时间", "创建");
                    try { t.Modified = File.GetLastWriteTime(file).ToString("MM-dd HH:mm"); } catch { }
                }
                else
                {
                    t.SendPath = file;
                    t.SendText = text;
                    t.SendHeaders = h;
                    if (claimed)
                    {
                        t.Claimed = true;
                    }

                    try { t.Modified = File.GetLastWriteTime(file).ToString("MM-dd HH:mm"); } catch { }
                    if (t.Who.Length == 0) t.Who = Parser.FirstFrom(h, text, "给", "承接");
                    if (t.Who.Length == 0) t.Who = code;
                    if (t.What.Length == 0) t.What = Parser.FirstFrom(h, text, "标题", "要什么");
                    if (t.When.Length == 0) t.When = Parser.FirstFrom(h, text, "创建", "时间", "什么时候");
                    if (t.What.Length == 0) t.What = Parser.Section(text, "要什么");
                }
            }
        }

        // 同一格、同一编号的派单和回执配成一张（后缀不同也算同一张）
        static void MergeReplyPairs(Dictionary<string, Ticket> map)
        {
            Dictionary<string, List<KeyValuePair<string, Ticket>>> groups =
                new Dictionary<string, List<KeyValuePair<string, Ticket>>>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, Ticket> kv in map)
            {
                string g = kv.Value.Id + "|" + kv.Value.Code;
                List<KeyValuePair<string, Ticket>> list;
                if (!groups.TryGetValue(g, out list))
                {
                    list = new List<KeyValuePair<string, Ticket>>();
                    groups[g] = list;
                }
                list.Add(kv);
            }

            List<string> remove = new List<string>();
            foreach (List<KeyValuePair<string, Ticket>> group in groups.Values)
            {
                List<KeyValuePair<string, Ticket>> sends = new List<KeyValuePair<string, Ticket>>();     // 纯派单
                List<KeyValuePair<string, Ticket>> replies = new List<KeyValuePair<string, Ticket>>();   // 纯回执（自己没派单）
                List<KeyValuePair<string, Ticket>> orphans = new List<KeyValuePair<string, Ticket>>();   // 只有 .claim
                foreach (KeyValuePair<string, Ticket> kv in group)
                {
                    Ticket x = kv.Value;
                    if (x.HasReply && x.SendPath.Length > 0) continue;      // 已配好：不参与，避免吸收别人的派单
                    if (x.HasReply) replies.Add(kv);
                    else if (x.SendPath.Length > 0) sends.Add(kv);
                    else if (x.ClaimPath.Length > 0) orphans.Add(kv);
                }
                // 只有「唯一纯派单 + 唯一纯回执」才配；多张同号一律保留，
                // 交给撞号逻辑展示冲突，绝不静默删除真实派单
                if (sends.Count == 1 && replies.Count == 1)
                {
                    Ticket d = sends[0].Value;
                    Ticket r = replies[0].Value;
                    r.SendPath = d.SendPath;
                    r.SendText = d.SendText;
                    r.SendHeaders = d.SendHeaders;
                    if (r.What.Length == 0) r.What = d.What;
                    if (r.Who.Length == 0) r.Who = d.Who;
                    if (r.When.Length == 0) r.When = d.When;
                    if (r.Modified.Length == 0) r.Modified = d.Modified;
                    if (r.Sender.Length == 0) r.Sender = d.Sender;
                    if (r.Created.Length == 0) r.Created = d.Created;
                    remove.Add(sends[0].Key);
                }
                // 孤儿 .claim 只在组内“有派单/回执”的票据唯一时并入；有歧义就保留，别猜
                if (orphans.Count > 0)
                {
                    List<Ticket> hosts = new List<Ticket>();
                    foreach (KeyValuePair<string, Ticket> kv in group)
                        if (!remove.Contains(kv.Key) && (kv.Value.HasReply || kv.Value.SendPath.Length > 0))
                            hosts.Add(kv.Value);
                    if (hosts.Count == 1)
                    {
                        foreach (KeyValuePair<string, Ticket> kv in orphans)
                        {
                            Ticket o = kv.Value;
                            hosts[0].Claimed = hosts[0].Claimed || o.Claimed;
                            if (hosts[0].ClaimPath.Length == 0) hosts[0].ClaimPath = o.ClaimPath;
                            if (hosts[0].ClaimAt == default(DateTime)) hosts[0].ClaimAt = o.ClaimAt;
                            remove.Add(kv.Key);
                        }
                    }
                }
            }
            foreach (string key in remove) map.Remove(key);
        }

        // 0 字节文件：可见、不算完成、也不是地址失效，单列「产物为空」（Qoder 130 的第 3 条）
        // 读失败：报「地址读不到」，不降级成「地址失效」（Qoder 130 的“读不到≠没有”）
        public static Presence PresentState(string path)
        {
            if (string.IsNullOrEmpty(path)) return Presence.Missing;
            try
            {
                FileAttributes attr = File.GetAttributes(path);
                if ((attr & FileAttributes.Directory) != 0)
                {
                    // 只判断“目录里有没有东西”，不把整个目录的名字都取出来
                    using (IEnumerator<string> e = Directory.EnumerateFileSystemEntries(path).GetEnumerator())
                        return e.MoveNext() ? Presence.Ok : Presence.Missing;
                }
                // 真开一次读句柄：文件在但读不到（独占锁 / ACL 拒读）要报 Unreadable，
                // 不能只看 GetAttributes/Length，否则无法触发“地址读不到”分支
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    return fs.Length > 0 ? Presence.Ok : Presence.Empty;
                }
            }
            catch (FileNotFoundException) { return Presence.Missing; }
            catch (DirectoryNotFoundException) { return Presence.Missing; }
            catch (UnauthorizedAccessException) { return Presence.Unreadable; }
            catch (PathTooLongException) { return Presence.Unreadable; }
            catch (IOException) { return Presence.Unreadable; }
            catch { return Presence.Unreadable; }
        }

        // 回执只写相对路径时，只在本单产出目录认：产出\<编号>\...。
        // 别的工单产出、产出根本身、reparse point 一律不认；认不到不猜。
        static string ResolveOutputPath(string taskPath, string id, string rel)
        {
            if (string.IsNullOrEmpty(taskPath) || string.IsNullOrEmpty(id) || string.IsNullOrEmpty(rel)) return "";
            string clean = rel.Trim().Trim('"').Replace('/', '\\');
            if (clean.Length == 0) return "";
            // 回执里写 <绝对路径> 这类占位符时 Path.GetFileName 会抛“非法字符”，
            // 捕获单任务异常，避免通过 Parallel.For 拖垮整轮扫描导致看板空白。
            if (clean.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return "";
            if (clean.IndexOf('\\') < 0 && clean.IndexOf('.') < 0) return "";

            string ticketRoot = Path.Combine(Path.Combine(taskPath, "产出"), id);

            try
            {
                string full = Path.GetFullPath(Path.Combine(taskPath, clean));
                if ((Fs.FileExists(full) || Fs.DirExists(full)) && SafeCandidate(full, ticketRoot)) return full;
            }
            catch { }

            try
            {
                string name = "";
                try { name = Path.GetFileName(clean); } catch { return ""; }
                if (name.Length > 0 && name != "." && name != "..")
                {
                    string cand = Path.Combine(ticketRoot, name);
                    if ((Fs.FileExists(cand) || Fs.DirExists(cand)) && SafeCandidate(cand, ticketRoot)) return cand;
                }
            }
            catch { }

            try
            {
                string full = Path.GetFullPath(Path.Combine(ticketRoot, clean));
                if ((Fs.FileExists(full) || Fs.DirExists(full)) && SafeCandidate(full, ticketRoot)) return full;
            }
            catch { }
            return "";
        }

        // 只认本单产出目录里面、不是目录本身、且路径上没有 reparse point 的候选。
        static bool SafeCandidate(string full, string ticketRoot)
        {
            if (!Under(full, ticketRoot)) return false;
            if (SamePath(full, ticketRoot)) return false;
            return !HasReparsePoint(full, ticketRoot);
        }

        static bool Under(string full, string root)
        {
            try
            {
                string r = Path.GetFullPath(root).TrimEnd('\\') + "\\";
                string f = Path.GetFullPath(full);
                return f.StartsWith(r, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        static bool SamePath(string a, string b)
        {
            try
            {
                return string.Equals(Path.GetFullPath(a).TrimEnd('\\'),
                    Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        // 产出目录里若夹着 junction/symlink，Path.GetFullPath 不会拆开；逐个组件看 reparse point。
        static bool HasReparsePoint(string full, string root)
        {
            try
            {
                string r = Path.GetFullPath(root).TrimEnd('\\');
                if ((File.GetAttributes(r) & FileAttributes.ReparsePoint) != 0) return true;
                string f = Path.GetFullPath(full);
                if (!f.StartsWith(r + "\\", StringComparison.OrdinalIgnoreCase)) return true;
                string rest = f.Substring(r.Length).TrimStart('\\');
                string walk = r;
                foreach (string part in rest.Split('\\'))
                {
                    if (part.Length == 0) continue;
                    walk = Path.Combine(walk, part);
                    if ((File.GetAttributes(walk) & FileAttributes.ReparsePoint) != 0) return true;
                }
                return false;
            }
            catch { return true; }
        }

        // ---- 台账 ----

        // 台账写盘可能落在死盘上：放在后台写，且串行化，UI 线程不等
        static readonly object LedgerLock = new object();
        static readonly Dictionary<string, long> LedgerEpoch = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        static long ledgerSeq;   // 进程内单调序号，不受系统时钟回拨影响

        public static long NextLedgerSeq()
        {
            return System.Threading.Interlocked.Increment(ref ledgerSeq);
        }

        public static void RefreshLedger(string taskPath, List<Ticket> tickets)
        {
            // 用户动作：拿一个比后台快照更新的序号，立刻写
            RefreshLedgerAt(taskPath, tickets, NextLedgerSeq());
        }

        public static void RefreshLedgerSoon(string taskPath, List<Ticket> tickets)
        {
            List<Ticket> copy = new List<Ticket>(tickets);
            long seq = NextLedgerSeq();
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try { RefreshLedgerAt(taskPath, copy, seq); } catch { }
            });
        }

        // 只有明确建过任务（state.ini）或已有台账的目录才允许自动写台账；
        // 普通目录若仅偶然包含 产出\ 子目录，只允许扫描展示，禁止写入台账
        public static bool IsConfirmedTask(string taskPath)
        {
            if (string.IsNullOrEmpty(taskPath) || !Fs.DirExists(taskPath)) return false;
            if (Fs.FileExists(Path.Combine(taskPath, StateName))) return true;
            if (Fs.FileExists(Path.Combine(taskPath, LedgerName))) return true;
            return false;
        }

        public static void RefreshLedgerAt(string taskPath, List<Ticket> tickets, long epoch)
        {
            if (!IsConfirmedTask(taskPath))
            {
                Program.Log("台账跳过（未确认的任务目录）：" + taskPath);
                return;
            }
            lock (LedgerLock)
            {
                long last;
                if (epoch > 0 && LedgerEpoch.TryGetValue(taskPath, out last) && epoch < last) return;
                string file = Path.Combine(taskPath, LedgerName);
                string block = LedgerBlock(taskPath, tickets);
                string old = Fs.ReadOr(file, "");
                bool ok;
                if (old.Length == 0)
                {
                    ok = Fs.Write(file, LedgerIntro() + block, Fs.Bom);
                }
                else
                {
                    string next;
                    int a = old.IndexOf("<!-- yf:auto:start -->");
                    int b = old.IndexOf("<!-- yf:auto:end -->");
                    if (a >= 0 && b > a)
                    {
                        // 只比 yf:auto 段；段外手写内容不参与比较
                        string oldBlock = old.Substring(a, b + "<!-- yf:auto:end -->".Length - a);
                        if (SameLines(WithoutAutoTime(oldBlock), WithoutAutoTime(block.TrimEnd())))
                        {
                            CommitLedgerEpoch(taskPath, epoch);
                            return;
                        }
                        next = old.Substring(0, a) + block.TrimEnd() + old.Substring(b + "<!-- yf:auto:end -->".Length);
                    }
                    else
                    {
                        next = old.TrimEnd() + "\r\n" + block;
                        if (SameLines(next, old))
                        {
                            CommitLedgerEpoch(taskPath, epoch);
                            return;
                        }
                    }
                    ok = Fs.Write(file, next, Fs.Bom);
                }
                // 写盘失败不推进 epoch，下一轮还能重试；否则旧快照会被当成过期丢弃
                if (!ok) { Program.Log("台账写入失败：" + file); return; }
                CommitLedgerEpoch(taskPath, epoch);
            }
        }

        // epoch 只在写盘成功后推进；超过 512 个任务时淘汰序号最旧的一条，不清空全部保护
        static void CommitLedgerEpoch(string taskPath, long epoch)
        {
            if (epoch <= 0) return;
            if (LedgerEpoch.Count >= 512)
            {
                string oldestKey = null;
                long oldestVal = long.MaxValue;
                foreach (KeyValuePair<string, long> kv in LedgerEpoch)
                {
                    if (kv.Value < oldestVal) { oldestVal = kv.Value; oldestKey = kv.Key; }
                }
                if (oldestKey != null) LedgerEpoch.Remove(oldestKey);
            }
            LedgerEpoch[taskPath] = epoch;
        }

        static bool SameLines(string a, string b)
        {
            return string.Equals(NormLines(a), NormLines(b), StringComparison.Ordinal);
        }

        // 比台账时把“最后变化”的时间抹掉，只比内容；否则每分钟都会重写一次
        // 老台账用“自动更新”，两种前缀都认
        static string WithoutAutoTime(string s)
        {
            string t = NormLines(s);
            string prefix = "> 最后变化：";
            int i = t.IndexOf(prefix, StringComparison.Ordinal);
            if (i < 0)
            {
                prefix = "> 自动更新：";
                i = t.IndexOf(prefix, StringComparison.Ordinal);
            }
            if (i < 0) return t;
            int e = t.IndexOf('\n', i);
            if (e < 0) e = t.Length;
            string line = t.Substring(i, e - i);
            int dot = line.IndexOf(" · 共 ", StringComparison.Ordinal);
            string tail = dot >= 0 ? line.Substring(dot) : "";
            return t.Substring(0, i) + prefix + "<ts>" + tail + t.Substring(e);
        }

        static string NormLines(string s)
        {
            return (s ?? "").Replace("\r\n", "\n").Replace("\r", "\n");
        }

        static string LedgerIntro()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# 台账（自动生成，别手改）");
            sb.AppendLine();
            sb.AppendLine("> 由程序从各格的 `inbox` / `inbox\\在做` / `outbox` 算出来，不是手写文件。");
            sb.AppendLine("> 没有回执 = 待执行/执行中；回执地址没写/不全/失效/读不到、产物为空、文件名异常 = 要看一下；同编号撞号 = 两行都保留。");
            sb.AppendLine();
            return sb.ToString();
        }

        static string LedgerBlock(string taskPath, List<Ticket> tickets)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("<!-- yf:auto:start -->");
            sb.AppendLine("> 最后变化：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm") +
                          " · 共 " + tickets.Count + " 个工单 · 只重写这一段");
            sb.AppendLine();
            sb.AppendLine("| 编号 | 派单人 | 接单人 | 工单标题 | 产物位置 | 创建时间 | 修改时间 | 状态 |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|");
            foreach (Ticket t in tickets)
            {
                sb.AppendLine("| " + Cell(t.Id) + " | " + CellOr(t.Sender) + " | " +
                              WhoCell(t) + " | " + CellOr(t.What) + " | " +
                              CellOr(t.Where) + " | " + CellOr(t.Created) + " | " +
                              CellOr(t.Modified) + " | " +
                              Cell(t.Status) + " |");
            }
            sb.AppendLine();
            sb.AppendLine("> 根目录的 `.yf-status.tsv` / `.yf-claim.tsv` 已隐藏：前者记你确认的状态，后者记领单时间；删了会重算或丢记录。看不到时在资源管理器勾选「显示隐藏的项目」。");
            List<string> dups = new List<string>();
            foreach (Ticket t in tickets)
                if (t.Duplicate) dups.Add(t.Id);
            if (dups.Count > 0) sb.AppendLine("> 撞号（同编号在两个格子，或同一侧出现两张同号的单；派单+回执算同一张）：" +
                                              string.Join("、", dups.ToArray()));
            sb.AppendLine("<!-- yf:auto:end -->");
            return sb.ToString();
        }

        // Markdown 表格单元格转义（与 SnapshotQuery.UnescapeCell 严格可逆）：
        // 仅当连续 k 个 '\' 紧邻 '|' 时写为 (2k+1) 个 '\' 再接 '|'；
        // 其余反斜杠（含普通路径 C:\a\b 与 UNC 路径 \\server\share）在台账中保持原样显示。
        static string Cell(string s)
        {
            if (s == null) return "";
            s = s.Replace("\r", " ").Replace("\n", " ");
            if (s.IndexOf('|') < 0) return s.Trim();
            StringBuilder sb = new StringBuilder(s.Length + 8);
            int i = 0;
            while (i < s.Length)
            {
                if (s[i] == '\\')
                {
                    int start = i;
                    while (i < s.Length && s[i] == '\\') i++;
                    int run = i - start;
                    if (i < s.Length && s[i] == '|')
                    {
                        sb.Append('\\', run * 2 + 1);
                        sb.Append('|');
                        i++;
                    }
                    else
                    {
                        sb.Append('\\', run);
                    }
                }
                else if (s[i] == '|')
                {
                    sb.Append("\\|");
                    i++;
                }
                else
                {
                    sb.Append(s[i]);
                    i++;
                }
            }
            return sb.ToString().Trim();
        }

        // 空字段统一显示 —，避免“没有”和“没读到”在表格里分不清
        public static string CellOr(string s)
        {
            string v = Cell(s);
            return v.Length > 0 ? v : "—";
        }

        // 扫盘日志：同一路径同一异常每分钟只写一条，持久故障不刷屏
        static void LogScan(string what, string path, Exception ex)
        {
            Program.LogEvery(what + "|" + path + "|" + ex.Message, what + "：" + path + " · " + ex.Message, 60);
        }

        // 接单人一列：没写 → —；接单人是从格子代号兜底来的、名单里又没这个代号 → 代号（未识别）。
        // 仅影响展示文案，不改变任何状态判定
        public static string WhoCell(Ticket t)
        {
            string raw = Cell(t.Who);
            if (raw.Length == 0) return "—";
            string dn = Cell(Scanner.DisplayName(t.Who));
            if (dn.Length == 0) dn = raw;
            if (string.Equals(raw, Cell(t.Code), StringComparison.OrdinalIgnoreCase) &&
                !Scanner.IsKnown(t.Who))
                return dn + "（未识别）";
            return dn;
        }
    }

    // ---------------- 按钮 ----------------

}
