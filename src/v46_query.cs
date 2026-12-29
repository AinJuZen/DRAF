using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace YanFu
{
    // Snapshot only. Do not call configuration selection or live scanning here.
    static class SnapshotQuery
    {
        static string Quote(string s)
        {
            var b = new StringBuilder("\"");
            foreach(char c in s)
                if (c < 32 || c > 126 || c == '"' || c == '\\') b.Append("\\u").Append(((int)c).ToString("x4"));
                else b.Append(c);
            return b.Append('"').ToString();
        }
        // 与 Desk.Cell 严格可逆：仅当连续反斜杠紧邻 '|' 时，将 m 个 '\' 还原为 m/2 个 '\' 再接 '|'；
        // 同时兼容旧台账把 "a\|b" 写成 "a\\|b" 的偶数反斜杠格式，其余反斜杠（含 UNC 路径）原样保留。
        static string UnescapeCell(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf('\\') < 0) return s;
            var b = new StringBuilder(s.Length);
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
                        b.Append('\\', run / 2);
                        b.Append('|');
                        i++;
                    }
                    else
                    {
                        b.Append('\\', run);
                    }
                }
                else
                {
                    b.Append(s[i]);
                    i++;
                }
            }
            return b.ToString();
        }
        static FileAttributes Plain(string path)
        {
            FileAttributes a = File.GetAttributes(path);
            if ((a & FileAttributes.ReparsePoint) != 0) throw new UnauthorizedAccessException();
            return a;
        }
        static string Read(string path)
        {
            FileAttributes a = Plain(path);
            if ((a & FileAttributes.Directory) != 0) throw new InvalidDataException();
            using (var f = new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite | FileShare.Delete))
            {
                if (f.Length > 2097152) throw new InvalidDataException();
                using (var reader = new StreamReader(f,new UTF8Encoding(false,true),true))
                    try { return reader.ReadToEnd(); }
                    catch(DecoderFallbackException) { throw new InvalidDataException(); }   // 并发截断在多字节 UTF-8 中间 → rc=4 unsupported_snapshot（不是 rc=2 invalid_arguments）
            }
        }
        static bool TaskFolder(string path)
        {
            string name = Path.GetFileName(path);
            if (Desk.IsReserved(name) || name.StartsWith(".")) return false;
            Plain(path);
            foreach (string f in new string[]{"readme.md","state.ini","ledger.md","agents","产出"})
            {
                try {
                    bool dir = (Plain(Path.Combine(path,f)) & FileAttributes.Directory)!=0;
                    if (dir == (f=="agents" || f=="产出")) return true;
                } catch(FileNotFoundException) {}
                  catch(UnauthorizedAccessException) {}
            }
            return false;
        }
        static string Workspace(string path)
        {
            if (!Regex.IsMatch(path,@"^[a-zA-Z]:[\\/]") || path.IndexOf(':',2)>=0) throw new ArgumentException();
            var d = new DirectoryInfo(Path.GetFullPath(path));
            if (d.Parent == null || new DriveInfo(d.Root.FullName).DriveType != DriveType.Fixed) throw new ArgumentException();
            for (var part=d;part!=null;part=part.Parent) Plain(part.FullName);
            if (!Desk.IsOwnIndexText(Read(Path.Combine(d.FullName,"index.md")))) throw new InvalidDataException();
            return d.FullName;
        }
        // A directory locator, never an authorization token or permanent identity.
        static string TaskId(string root,string name)
        {
            // Windows 路径大小写不敏感：盘符/目录名大小写不同、尾斜杠有无，都算同一个 task_id
            string key=Path.Combine(root,name).ToLowerInvariant();
            using(var h=System.Security.Cryptography.SHA256.Create()) {
                byte[] digest=h.ComputeHash(Encoding.UTF8.GetBytes(key));
                return "t-"+BitConverter.ToString(digest,0,12).Replace("-","").ToLowerInvariant();
            }
        }
        internal sealed class Missing : IOException {
            public Missing(string code) : base(code) {}
        }
        public static string Run(string[] args)
        {
            string root=Workspace(args[2]);
            var rows=new List<string>();
            bool list=args[0]=="tasks";
            string task=list ? null : args[4];
            if(list || args[3]=="--task-id") {
                if(!list && !Regex.IsMatch(task,@"\At-[0-9a-f]{24}\z")) throw new ArgumentException();
                var rawNames=new List<string>();
                var entryPairs=new List<KeyValuePair<string,string>>();
                var entries=new List<string>();
                var seen=new HashSet<string>(StringComparer.Ordinal);
                string found=null;
                int total=0;
                string[] subs=Directory.GetDirectories(root);
                Array.Sort(subs,StringComparer.Ordinal);
                foreach(string sub in subs) {
                    string name=Path.GetFileName(sub);
                    string id=TaskId(root,name);
                    if(!list && id!=task) continue;
                    bool isTask;
                    try { isTask=TaskFolder(sub); }
                    catch(UnauthorizedAccessException) { if(!list) throw; continue; }   // Junction/受限目录：列表时跳过，不影响其它任务
                    catch(IOException) { if(!list) throw; continue; }
                    catch(System.Security.SecurityException) { if(!list) throw; continue; }
                    if(!isTask) continue;
                    if(!seen.Add(id)) throw new InvalidDataException();
                    found=name;
                    if(!list) continue;
                    total++;
                    if(entryPairs.Count>=4096) continue;   // 超过 4096 条时截断输出并标记 truncated，避免整份列表失败
                    rawNames.Add(name);
                    entryPairs.Add(new KeyValuePair<string,string>(id,name));
                }
                if(list) {
                    rawNames.Sort(StringComparer.Ordinal);
                    entryPairs.Sort(delegate(KeyValuePair<string,string> x, KeyValuePair<string,string> y) {
                        int cmp=StringComparer.Ordinal.Compare(x.Key,y.Key);
                        return cmp!=0 ? cmp : StringComparer.Ordinal.Compare(x.Value,y.Value);
                    });
                    foreach(string n in rawNames) rows.Add(Quote(n));
                    foreach(KeyValuePair<string,string> kv in entryPairs)
                        entries.Add("{\"task_id\":"+Quote(kv.Key)+",\"name\":"+Quote(kv.Value)+"}");
                    string tail=total>4096 ? (",\"truncated\":true,\"total_tasks\":"+total) : "";
                    return "{\"scope\":\"direct_task_folders\",\"tasks\":["+String.Join(",",rows.ToArray())+
                        "],\"task_entries\":["+String.Join(",",entries.ToArray())+"]"+tail+"}\n";
                }
                if(found==null) throw new Missing("task_not_found");
                task=found;
            }
            if (String.IsNullOrWhiteSpace(task) || task.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
                task.TrimEnd(' ','.')!=task || task.StartsWith(".") || Desk.IsReserved(task)) throw new ArgumentException();
            string dir=Path.Combine(root,task);
            try {
                if(!TaskFolder(dir)) throw new Missing("task_not_found");
            } catch(FileNotFoundException) { throw new Missing("task_not_found"); }
              catch(DirectoryNotFoundException) { throw new Missing("task_not_found"); }
            string data;
            try {
            data=Read(Path.Combine(dir,"ledger.md")).Replace("\r\n","\n").Replace("\r","\n");
            } catch(FileNotFoundException) { throw new Missing("ledger_missing"); }
              catch(DirectoryNotFoundException) { throw new Missing("task_not_found"); }
            const string begin="<!-- yf:auto:start -->", end="<!-- yf:auto:end -->";
            int a=data.IndexOf(begin,StringComparison.Ordinal), b=data.IndexOf(end,StringComparison.Ordinal);
            if(a<0 || b<=a || a!=data.LastIndexOf(begin,StringComparison.Ordinal) || b!=data.LastIndexOf(end,StringComparison.Ordinal)) throw new InvalidDataException();
            string[] lines=data.Substring(a,b-a).Split('\n');
            if(lines.Length<6 || lines[0]!=begin || lines[3]!="| 编号 | 派单人 | 接单人 | 工单标题 | 产物位置 | 创建时间 | 修改时间 | 状态 |" ||
                lines[4]!="|---|---|---|---|---|---|---|---|") throw new InvalidDataException();
            var m=Regex.Match(lines[1],@"^> 最后变化：([0-9]{4}-[0-9]{2}-[0-9]{2} [0-9]{2}:[0-9]{2}) · 共 ([0-9]{1,6}) 个工单 · 只重写这一段$");
            if(!m.Success) throw new InvalidDataException();
            int count=Int32.Parse(m.Groups[2].Value);
            if(count>lines.Length-5) throw new InvalidDataException();
            for(int i=5;i<lines.Length;i++) {
                string line=lines[i];
                if(i>=count+5) {
                    if(line.TrimStart().StartsWith("|")) throw new InvalidDataException();
                    continue;
                }
                if(!line.StartsWith("| ") || !line.EndsWith(" |") || line.Length<4) throw new InvalidDataException();
                string[] cells=line.Substring(2,line.Length-4).Split(new string[]{" | "},StringSplitOptions.None);
                if(cells.Length!=8 || cells[0].Length==0 || cells[7].Length==0) throw new InvalidDataException();
                rows.Add("{\"id\":"+Quote(UnescapeCell(cells[0]))+",\"assignee\":"+Quote(UnescapeCell(cells[2]))+
                    ",\"title\":"+Quote(UnescapeCell(cells[3]))+",\"where\":"+Quote(UnescapeCell(cells[4]))+
                    ",\"created\":"+Quote(UnescapeCell(cells[5]))+",\"modified\":"+Quote(UnescapeCell(cells[6]))+
                    ",\"handoff_candidate\":"+(cells[7]=="已完成"?"true":"false")+",\"display_status\":"+Quote(UnescapeCell(cells[7]))+"}");
            }
            return "{\"source\":\"ledger.md\",\"live\":false,\"may_be_stale\":true,\"delivery_verified\":false,\"acceptance_verified\":false,\"last_change_local\":"+
                Quote(m.Groups[1].Value)+",\"tickets\":["+String.Join(",",rows.ToArray())+"]}\n";
        }
    }
}
