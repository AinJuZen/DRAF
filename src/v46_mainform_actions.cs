// 严父 DRAF · v38l · 拆分版
// 多文件 partial，编译仍是一个 exe，零依赖，.NET Framework 4，WinForms。
//
// 层级：工作区（一个文件夹）→ 任务（一个子文件夹）→ 格子的 inbox/outbox + 产出
// 口径：主管是角色；现在由用户叫来的 AI 担任。
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Text;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;


namespace YanFu
{
    public partial class MainForm
    {
        // ---------- 动作 ----------

        // status_hint 缓存 5 秒：既不每次设状态都读盘，也不至于改了配置要重启（V39 P3-5 / DSH P4）
        bool statusHintKnown;
        DateTime statusHintAt;
        bool statusHintOn = true;
        bool StatusHintOn()
        {
            if (!statusHintKnown || (DateTime.Now - statusHintAt).TotalSeconds >= 5)
            {
                statusHintOn = Cfg.Get("status_hint", "1") != "0";
                statusHintKnown = true;
                statusHintAt = DateTime.Now;
            }
            return statusHintOn;
        }

        void SetStatus(string text, bool warn)
        {
            if (lblStatus == null || IsDisposed || Disposing) return;
            if (!StatusHintOn()) { lblStatus.Text = ""; return; }
            statusSticky = text ?? "";
            statusStickyWarn = warn;
            // 普通/成功状态不要清掉还没走完的失败提示（SetCfgSafe / SetStatusNotice），
            // 否则“配置没保存成功”会被下一句“已删除”顶掉。
            bool noticeShowing = statusNotices.Count > 0 ||
                                 (statusNoticeTimer != null && statusNoticeTimer.Enabled);
            if (!warn && noticeShowing) return;
            statusNotices.Clear();
            if (statusNoticeTimer != null) statusNoticeTimer.Stop();
            lblStatus.Text = statusSticky;
            lblStatus.ForeColor = warn ? Theme.Warning : Theme.Sub;
        }

        // 临时提示：8 秒后自动回到上一条常规状态，不把操作提示顶掉
        void SetStatusNotice(string text)
        {
            if (lblStatus == null || IsDisposed || Disposing) return;
            if (!StatusHintOn()) return;
            if (string.IsNullOrEmpty(text)) return;
            if (lblStatus.Text == text || statusNotices.Contains(text)) return;
            if (statusNotices.Count >= 3) statusNotices.RemoveAt(0);
            statusNotices.Add(text);
            if (statusNoticeTimer != null && statusNoticeTimer.Enabled) return;
            PumpStatusNotice();
        }

        void PumpStatusNotice()
        {
            if (statusNotices.Count == 0) { ShowStickyStatus(); return; }
            string one = statusNotices[0];
            statusNotices.RemoveAt(0);
            lblStatus.Text = one;
            lblStatus.ForeColor = Theme.Warning;
            if (statusNoticeTimer == null)
            {
                statusNoticeTimer = new Timer();
                statusNoticeTimer.Interval = 8000;
                statusNoticeTimer.Tick += delegate { statusNoticeTimer.Stop(); PumpStatusNotice(); };
            }
            statusNoticeTimer.Stop();
            statusNoticeTimer.Start();
        }

        void ShowStickyStatus()
        {
            if (lblStatus == null) return;
            lblStatus.Text = statusSticky;
            lblStatus.ForeColor = statusStickyWarn ? Theme.Warning : Theme.Sub;
        }

        void NewWorkspace()
        {
            Workspace made = AskNewWorkspace();
            if (made != null) { LoadWorkspace(made.Path); SetStatus("建好了：" + made.Name, false); }
        }

        // 建一个工作区并返回它；取消返回 null
        Workspace AskNewWorkspace()
        {
            if (previewMode)
            {
                // 试玩只该用临时目录，不能借“新建工作区”往用户真实盘写 index.md
                SetStatus("试玩里不建真实工作区；结束试玩后再建", true);
                return null;
            }
            while (true)
            {
                using (FolderBrowserDialog f = new FolderBrowserDialog())
                {
                    f.Description = "选一个空文件夹当工作区。程序只往里补一个 index.md，不删不改。";
                    if (f.ShowDialog(this) != DialogResult.OK) return null;

                    string path = f.SelectedPath;
                    if (!ConfirmSuspiciousWorkspace(path)) continue;

                    string name = Fs.Name(path);   // 文件夹叫什么，工作区就叫什么，不再多问一遍
                    bool hadIndex = Fs.FileExists(Path.Combine(path, "index.md"));

                    try { Desk.EnsureWorkspace(path); }
                    catch (Exception ex)
                    {
                        if (!hadIndex) { try { File.Delete(Path.Combine(path, "index.md")); } catch { } }
                        SetStatus("工作区没建：新文件夹写不进 index.md（" + ex.Message + "）", true);
                        continue;
                    }
                    Workspace w = Cfg.FindWs(workspaces, path);
                    bool added = false;
                    string oldName = "";
                    bool oldHidden = false;
                    if (w == null)
                    {
                        w = new Workspace();
                        w.Path = path;
                        workspaces.Add(w);
                        added = true;
                    }
                    else
                    {
                        oldName = w.Name;
                        oldHidden = w.Hidden;
                    }
                    w.Name = name;
                    w.Hidden = false;
                    if (!SaveWorkspacesSafe(path))
                    {
                        if (added) workspaces.Remove(w);
                        else { w.Name = oldName; w.Hidden = oldHidden; }
                        if (!hadIndex) { try { File.Delete(Path.Combine(path, "index.md")); } catch { } }
                        SetStatus("工作区没建：配置保存失败，详见运行日志", true);
                        return null;
                    }
                    return w;
                }
            }
        }

        // 选工作区时的护栏：项目根目录里“只有 readme.md”的子文件夹会被当成任务，
        // 提醒一次；真正带 agents/ledger/state/产出 的子文件夹（已建好的任务）不算。
        bool ConfirmSuspiciousWorkspace(string path)
        {
            List<string> looks = Desk.SuspiciousTaskChildren(path);
            if (looks.Count == 0) return true;

            StringBuilder sample = new StringBuilder();
            int show = Math.Min(5, looks.Count);
            for (int i = 0; i < show; i++)
            {
                if (i > 0) sample.Append("、");
                sample.Append(looks[i]);
            }
            if (looks.Count > show) sample.Append(" 等");

            return MessageBox.Show(this,
                "这个文件夹下有 " + looks.Count + " 个子文件夹只有 readme.md，会被严父当成任务：\n" +
                sample.ToString() + "。\n\n" +
                "如果这是项目根目录，建议改选一个空文件夹；否则看板会混进这些子目录。\n\n" +
                "仍要把这里当工作区吗？",
                "选工作区", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        int wizardStep;   // 0=不在向导里；1/2/3=第几步
        bool previewMode;  // true = 正在预览首次进入，绝不写配置

        // 预览模式下所有配置写入都走这里，防止“只看一眼”改到真实 config.ini
        bool SaveWorkspacesSafe(string current)
        {
            if (previewMode) return true;
            if (Cfg.SaveWorkspaces(workspaces, current)) return true;
            SetStatusNotice("配置没保存成功，重启后这次改动会丢；详见运行日志");
            return false;
        }

        public bool SetCfgSafe(string key, string value)
        {
            if (previewMode) return true;
            if (Cfg.Set(key, value)) return true;
            SetStatusNotice("配置没保存成功，重启后这次改动会丢；详见运行日志");
            return false;
        }
        SoftButton btnExitPreview;
        SoftButton btnNewTaskBig;
        SoftButton btnHidden;
        Panel statusPanel;
        List<Workspace> backupWs;
        string backupPath;

        // 看一眼「第一次打开」是什么样，不碰现有数据
        public void PreviewFirstRun()
        {
            if (previewMode) return;
            previewMode = true;
            if (btnExitPreview != null) btnExitPreview.Visible = true;
            backupWs = new List<Workspace>(workspaces);
            backupPath = ws != null ? ws.Path : "";

            workspaces.Clear();
            ws = null;
            task = null;
            pendingWs = "";
            tickets.Clear();
            if (side != null) side.Reload(workspaces);
            ShowPage();
        }

        // 试气泡：不用真交活也能看效果；只在这次显示里临时当“开着”，不改配置
        bool bubbleTest;
        public void TestBubble()
        {
            bubbleTest = true;
            try
            {
                ApplySwitches();
                EnsureBall();                 // 球没出来就先建一个
                if (bubble != null) bubble.Hide();

                string a = "测试 · 气泡长这样";
                string b = "这件是测试，不是真的交活";
                FlashBubble(a, b);
                // 设置窗马上要关了，那边会调一次 ApplySwitches；
                // eventBubble 已经上锁，这里不用再管
            }
            finally { bubbleTest = false; }

            bool shown = bubble != null && bubble.Visible;
            SetStatus(shown
                ? "气泡应该在球旁边（5 秒后消失）"
                : "气泡没弹出来：检查「桌面浮窗」是不是关着的", !shown);
        }

        public void ExitPreview()
        {
            if (!previewMode) return;
            previewMode = false;
            if (btnExitPreview != null) btnExitPreview.Visible = false;
            workspaces = backupWs != null ? backupWs : new List<Workspace>();
            string back = backupPath;
            if (back.Length == 0 && workspaces.Count > 0) back = workspaces[0].Path;
            if (back.Length > 0) LoadWorkspace(back);
            else { ws = null; side.Reload(workspaces); ShowPage(); }
        }

        // 用临时目录走一遍引导：全程不碰用户配置，结束后删掉临时目录并回原来的工作区
        public void StartWizardDemo()
        {
            // 目录名必须唯一：同一秒重复进试玩/上次被强杀留下的同名目录，不能被这次结束语误删
            string root = Path.Combine(Path.GetTempPath(),
                "严父试玩_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" +
                Guid.NewGuid().ToString("N").Substring(0, 6));
            try { Directory.CreateDirectory(root); }
            catch (Exception ex) { SetStatus("建不了试玩目录：" + ex.Message, true); return; }

            Workspace made = new Workspace();
            made.Path = root;
            made.Name = "试玩";
            bool hadIndex = Fs.FileExists(Path.Combine(root, "index.md"));
            try { Desk.EnsureWorkspace(root); }
            catch (Exception ex)
            {
                if (!hadIndex) { try { File.Delete(Path.Combine(root, "index.md")); } catch { } }
                try { Directory.Delete(root, true); } catch { }
                SetStatus("建不了试玩工作区：" + ex.Message, true);
                return;
            }

            List<Workspace> keepList = workspaces;
            bool keepPreview = previewMode;
            string back = Cfg.Get("current", "");
            try
            {
                // 试玩只在一份临时列表里跑，绝不写进真实配置（previewMode 会拒绝所有配置写盘）
                workspaces = new List<Workspace>();
                workspaces.Add(made);
                previewMode = true;
                LoadWorkspace(root);

                wizardStep = 2;
                NewTask(made);
                if (task != null)
                {
                    wizardStep = 3;
                    PickFather();
                }
            }
            finally
            {
                wizardStep = 0;
                // 先卸监视器：Windows 下被 FileSystemWatcher 占着句柄，临时目录会删不干净
                try { DisarmFsWatcher(); } catch { }
                workspaces = keepList;
                previewMode = keepPreview;
                try { Directory.Delete(root, true); } catch { }
                if (!previewMode)
                {
                    string backPath = back;
                    if (backPath.Length == 0 || Cfg.FindWs(workspaces, backPath) == null)
                        backPath = workspaces.Count > 0 ? workspaces[0].Path : "";
                    if (backPath.Length > 0) LoadWorkspace(backPath);
                    else { ws = null; task = null; tasks = new List<Task>(); side.Reload(workspaces); ShowPage(); }
                }
            }
        }

        // 第一次用：三步串起来，中途取消就停在原地
        void FirstRunWizard()
        {
            wizardStep = 1;
            Workspace made = AskNewWorkspace();
            if (made == null) return;
            LoadWorkspace(made.Path);

            // 第二步：建第一个任务
            wizardStep = 2;
            NewTask(made);
            if (task == null) { wizardStep = 0; return; }   // 第二步取消了，就停在刚建好的工作区

            // 第三步：叫一个 AI 来当主管
            wizardStep = 3;
            if (Desk.Supervisor(task.Path).Length == 0) PickFather();
            wizardStep = 0;
        }

        // 欢迎页主按钮：真没有工作区 → 首次向导；有但打不开 → 重试第一个能读到的
        void WelcomeAction()
        {
            if (workspaces.Count == 0) { FirstRunWizard(); return; }
            int visible = 0;
            foreach (Workspace w in workspaces) if (!w.Hidden) visible++;
            if (visible == 0) { FirstRunWizard(); return; }   // 都归档了，按钮是“新建工作区”

            // 优先接回刚才掉线的那个，其次找第一个能读到的
            string pick = "";
            if (pendingWs.Length > 0 && !SnapshotSaysDriveDown(pendingWs) && Fs.DirExists(pendingWs)) pick = pendingWs;
            if (pick.Length == 0)
                foreach (Workspace w in workspaces)
                    if (!w.Hidden && !SnapshotSaysDriveDown(w.Path) && Fs.DirExists(w.Path)) { pick = w.Path; break; }
            if (pick.Length > 0)
            {
                LoadWorkspace(pick);
                SetStatus("已重新打开：「" + (ws != null ? ws.Name : "") + "」", false);
                return;
            }
            SetStatus("还是打不开：检查盘是否连上、文件夹权限后再试", true);
        }

        void NewTask(Workspace w)
        {
            List<Workspace> visible = new List<Workspace>();
            foreach (Workspace x in workspaces) if (!x.Hidden) visible.Add(x);
            if (visible.Count == 0) { SetStatus("先建一个工作区", true); return; }
            if (w == null || w.Hidden) w = ws != null ? ws : visible[0];

            // 建在哪个工作区，让用户自己挑；不默认塞进最近建的那个
            string name = "";
            using (NewTaskForm f = new NewTaskForm(visible, w, delegate { return AskNewWorkspace(); }))
            {
                f.Head = wizardStep == 2 ? "第 2 步 / 共 3 步 · 建任务" : "新建任务";
                if (f.ShowDialog(this) != DialogResult.OK) return;
                name = f.TaskName;
                w = f.Workspace;
            }
            if (w == null) return;
            name = (name ?? "").Trim();
            string nameErr = TaskNameError(name);
            if (nameErr != null) { SetStatus(nameErr, true); return; }

            string wsErr;
            if (!Desk.TryEnsureWorkspace(w.Path, out wsErr))
            {
                SetStatus("这个工作区不能建任务：" + wsErr, true);
                return;
            }

            string path = Path.Combine(w.Path, name);
            if (Fs.DirExists(path) || Fs.FileExists(path))
            {
                MessageBox.Show(this, "这个工作区里已经有叫「" + name + "」的了。", "新建任务",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                Desk.EnsureTaskFolder(path);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this,
                    "现在：新建任务没成功。\n原因：" + ex.Message +
                    "\n下一步：确认工作区文件夹可写、任务名不与已有任务重名，再点「＋ 新建任务」；详情看「设置 → 运行日志」。",
                    "新建任务", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            Desk.RefreshIndex(w.Path);
            ws = w;
            bool listFailed;
            tasks = Desk.Tasks(w.Path, w, out listFailed);
            Task t = null;
            foreach (Task x in tasks) if (Fs.Same(x.Path, path)) t = x;
            if (listFailed)
            {
                SetStatus("建好了，但这轮没读到盘，列表里先看不到；详情看运行日志", true);
                return;
            }
            if (t == null)
            {
                SetStatus("任务建好了，但看板没认出它；先点「重新检测」", true);
                return;
            }
            OpenTask(t);
            SetStatus("建好了：「" + name + "」", false);
        }

        // 临时右键菜单用完就 Dispose，别让长期运行的进程攒句柄（外部复评 127 的 P3）
        // static：探针可以直接调用它，验“菜单真的弹出来”，不再只查方法在不在（Qoder 130 的 P0）
        static void ShowMenu(ContextMenuStrip m)
        {
            m.Closed += delegate
            {
                // 点菜单项时 Closed 先到；立即 Dispose 会让 ToolStrip 在点击回调里
                // 再碰已释放对象（真机报 ContextMenuStrip 已释放）。排到下一拍再释放。
                try { m.BeginInvoke(new MethodInvoker(delegate { m.Dispose(); })); }
                catch { }
            };
            m.Show(Cursor.Position);
        }

        void TaskMenu(Task t)
        {
            if (t == null) return;
            ContextMenuStrip m = new ContextMenuStrip();
            m.ShowImageMargin = false;
            m.Items.Add("打开产出文件夹", null, delegate { OpenPath(Desk.OutputDir(t.Path, "")); });
            m.Items.Add("归档这个任务（收起来，东西都留着）", null, delegate { ArchiveThisTask(t); });
            m.Items.Add("重命名…", null, delegate { RenameTask(t); });
            m.Items.Add("打开任务文件夹", null, delegate { OpenPath(t.Path); });
            string ignored = Path.Combine(t.Path, "忽略");
            if (Fs.DirExists(ignored))
                m.Items.Add("打开忽略文件夹（可恢复）", null, delegate { OpenPath(ignored); });
            m.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem del = new ToolStripMenuItem("删除任务…");
            del.ForeColor = Theme.Danger;
            del.Click += delegate { DeleteTask(t); };
            m.Items.Add(del);
            ShowMenu(m);
        }

        void ArchiveThisTask(Task t)
        {
            if (t == null) return;
            // 旧结构的“根目录任务”就是工作区本身，归档等于把整个工作区搬走
            if ((t.Owner != null && Fs.Same(t.Path, t.Owner.Path)) || Fs.IsWorkspaceRootPath(t.Path))
            {
                SetStatus("这是工作区根目录，不能当任务归档", true);
                return;
            }
            if (!Desk.ArchiveTask(t))
            {
                SetStatus("归档不了，可能文件夹被占用", true);
                return;
            }
            if (t.Owner != null) Desk.RefreshIndex(t.Owner.Path);
            SetStatus("已归档：「" + t.Name + "」· 在侧栏「已归档任务」里能找回来", false);
            LoadWorkspace(ws != null ? ws.Path : "");
        }

        void ShowArchivedTasks()
        {
            List<KeyValuePair<string, string>> got = Desk.ArchivedTasks(workspaces);
            ContextMenuStrip m = new ContextMenuStrip();
            m.ShowImageMargin = false;
            if (got.Count == 0)
            {
                m.Items.Add("（没有归档的任务）").Enabled = false;
            }
            else
            {
                foreach (KeyValuePair<string, string> kv in got)
                {
                    Workspace owner = Cfg.FindWs(workspaces, kv.Key);
                    string ownerName = owner != null ? owner.Name : Fs.Name(kv.Key);
                    string archived = kv.Value;
                    m.Items.Add("↩  " + ownerName + " › " + Fs.Name(archived), null,
                        delegate
                        {
                            if (!Desk.UnarchiveTask(kv.Key, archived)) { SetStatus("恢复不了", true); return; }
                            if (owner != null) Desk.RefreshIndex(owner.Path);
                            SetStatus("已恢复：" + Fs.Name(archived), false);
                            LoadWorkspace(ws != null ? ws.Path : "");
                        });
                }
            }
            ShowMenu(m);
        }

        void RenameTask(Task t)
        {
            if (t == null) return;
            if ((t.Owner != null && Fs.Same(t.Path, t.Owner.Path)) || Fs.IsWorkspaceRootPath(t.Path))
            {
                SetStatus("这是工作区根目录，不能当任务改名", true);
                return;
            }
            using (InputForm f = new InputForm("重命名任务", "新名字（同时改文件夹名）", t.Name))
            {
                if (f.ShowDialog(this) != DialogResult.OK) return;
                string name = (f.Value ?? "").Trim();
                string nameErr = TaskNameError(name);
                if (nameErr != null) { SetStatus(nameErr, true); return; }
                string parent = Path.GetDirectoryName(t.Path.TrimEnd('\\'));
                if (string.IsNullOrEmpty(parent)) { SetStatus("找不到任务所在的父文件夹", true); return; }
                string target = Path.Combine(parent, name);
                if (Fs.Same(target, t.Path)) { SetStatus("名字没变", false); return; }
                if (Fs.DirExists(target) || Fs.FileExists(target))
                {
                    SetStatus("已经有叫这个名字的文件/文件夹了", true);
                    return;
                }
                if (!Fs.MoveDir(t.Path, target))
                {
                    MessageBox.Show(this,
                        "现在：任务没有改名。\n原因：文件夹被占用，或这是工作区根目录（已拒绝）。" +
                        "\n下一步：关掉占用这个文件夹的资源管理器窗口再试；仍不行就看「设置 → 运行日志」。",
                        "重命名", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (t.Owner != null) Desk.RefreshIndex(t.Owner.Path);
                LoadWorkspace(ws != null ? ws.Path : "");
                SetStatus("改好了：" + name, false);
            }
        }

        // 网络盘没有回收站：文案不能承诺“还能捞回来”
        static string TrashHint(string path)
        {
            return Fs.IsNetworkPath(path)
                ? "网络盘没有回收站：这一步会永久删除，删了就找不回来。"
                : "文件夹会进回收站，还能捞回来。";
        }

        static string TrashFailHint(string path)
        {
            return Fs.IsNetworkPath(path)
                ? "网络盘没有回收站，已取消删除（文件一个没动）"
                : "删除没完成：可能有文件被占用，只删掉了一部分，请到目录里确认";
        }

        void DeleteTask(Task t)
        {
            if (t == null) return;
            if ((t.Owner != null && Fs.Same(t.Path, t.Owner.Path)) || Fs.IsWorkspaceRootPath(t.Path))
            {
                SetStatus("这是工作区根目录，不能当任务删除", true);
                return;
            }
            if (MessageBox.Show(this,
                "要把任务「" + t.Name + "」连同文件夹一起删掉吗？\n\n" + t.Path +
                "\n\n" + TrashHint(t.Path),
                "删除任务", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) != DialogResult.OK) return;

            if (MessageBox.Show(this, "确定删掉「" + t.Name + "」吗？\n\n" + TrashHint(t.Path),
                "删除任务", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;

            if (!Fs.ToRecycleBin(t.Path)) { SetStatus(TrashFailHint(t.Path), true); return; }
            if (t.Owner != null) Desk.RefreshIndex(t.Owner.Path);
            SetStatus("已删除送进回收站：「" + t.Name + "」", true);
            LoadWorkspace(ws != null ? ws.Path : "");
        }

        void WorkspaceMenu(Workspace w)
        {
            if (w == null) return;
            ContextMenuStrip m = new ContextMenuStrip();
            m.ShowImageMargin = false;
            m.Items.Add("更改工作区文件夹…", null, delegate { ChangeWorkspaceFolder(w); });
            m.Items.Add("重命名（同时改文件夹名）…", null, delegate { RenameWorkspace(w); });
            m.Items.Add("打开文件夹", null, delegate { OpenPath(w.Path); });
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("归档（收起，东西都留着）", null, delegate { HideWorkspace(w); });
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("从列表移除（不动文件）", null, delegate { RemoveWorkspace(w); });
            ToolStripMenuItem del = new ToolStripMenuItem("删除工作区并把文件夹送回收站…");
            del.ForeColor = Theme.Danger;
            del.Click += delegate { DeleteWorkspace(w); };
            m.Items.Add(del);
            ShowMenu(m);
        }

        // 只改工作区指向，不搬、不删文件；旧文件夹原样留在盘上
        void ChangeWorkspaceFolder(Workspace w)
        {
            if (w == null) return;
            while (true)
            {
                using (FolderBrowserDialog f = new FolderBrowserDialog())
                {
                    f.Description = "选这个工作区的新文件夹。只改配置，不搬文件、不删文件。";
                    if (f.ShowDialog(this) != DialogResult.OK) return;

                    string path = f.SelectedPath;
                    if (Fs.Same(path, w.Path)) { SetStatus("还是原来那个文件夹", false); return; }

                    Workspace other = Cfg.FindWs(workspaces, path);
                    if (other != null && other != w)
                    {
                        MessageBox.Show(this,
                            "这个文件夹已经是工作区「" + other.Name + "」了。\n" +
                            "一个文件夹只挂一个工作区，换一个吧。",
                            "更改工作区文件夹", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        continue;
                    }

                    if (!ConfirmSuspiciousWorkspace(path)) continue;

                    bool hadIndex = Fs.FileExists(Path.Combine(path, "index.md"));
                    try { Desk.EnsureWorkspace(path); }
                    catch (Exception ex)
                    {
                        if (!hadIndex) { try { File.Delete(Path.Combine(path, "index.md")); } catch { } }
                        SetStatus("工作区没改：新文件夹写不进 index.md（" + ex.Message + "）", true);
                        return;
                    }

                    string old = w.Path;
                    string oldName = w.Name;
                    bool oldHidden = w.Hidden;
                    bool wasCurrent = Fs.Same(old, ws != null ? ws.Path : "");
                    w.Path = path;
                    w.Name = Fs.Name(path);
                    w.Hidden = false;
                    string keepCurrent = wasCurrent ? path : (ws != null ? ws.Path : "");
                    if (!SaveWorkspacesSafe(keepCurrent))
                    {
                        w.Path = old;
                        w.Name = oldName;
                        w.Hidden = oldHidden;
                        if (!hadIndex) { try { File.Delete(Path.Combine(path, "index.md")); } catch { } }
                        SetStatus("工作区没改：配置保存失败，详见运行日志", true);
                        return;
                    }
                    if (wasCurrent) LoadWorkspace(path);
                    else side.Reload(workspaces);
                    Program.Log("工作区改路径：" + old + " → " + path);
                    SetStatus("工作区已改到：「" + w.Name + "」· 旧文件夹没动", false);
                    return;
                }
            }
        }

        // Windows 保留名：CON/PRN/AUX/NUL/COM1-9/LPT1-9/CONIN$/CONOUT$。
        // 这类名字在不同系统版本上时好时坏，统一拦掉，别让用户碰运气。
        static bool IsReservedName(string name)
        {
            string stem = name ?? "";
            int dot = stem.IndexOf('.');
            if (dot >= 0) stem = stem.Substring(0, dot);
            stem = stem.TrimEnd(' ').ToUpperInvariant();
            if (stem == "CON" || stem == "PRN" || stem == "AUX" || stem == "NUL" ||
                stem == "CONIN$" || stem == "CONOUT$")
                return true;
            // 048 S3：上标数字 ¹²³ 也算保留设备名（COM¹ / LPT² 等）
            if (stem.Length == 4 && (stem.StartsWith("COM") || stem.StartsWith("LPT")) &&
                (stem[3] >= '1' && stem[3] <= '9' || stem[3] == '\u00B9' || stem[3] == '\u00B2' || stem[3] == '\u00B3'))
                return true;
            return false;
        }

        // 新建任务 / 重命名任务 / 重命名工作区共用一份文件夹名校验。
        // 合法返回 null；不合法返回给用户看的原因。
        // 不能只靠 Path.GetInvalidFileNameChars()：它放行 '.'、'..' 和结尾的点，
        // 而 "..\x" 这种写法会把文件夹挪到父目录（V48.5.7，Gemini 复测 P2）。
        static string FolderNameError(string name)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0) return "名字不能空";
            if (name.Length > 100) return "名字太长，先控制在 100 字以内";
            if (name == "." || name == ".." ||
                name.IndexOf('\\') >= 0 || name.IndexOf('/') >= 0 ||
                name.IndexOf(':') >= 0 || name.EndsWith("."))
                return "名字里不能带路径分隔符、盘符、结尾的点，也不能是 . 或 ..";
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                return "这个名字不能当文件夹名";
            if (IsReservedName(name))
                return "这是 Windows 保留名（如 CON、NUL、COM1），不能当文件夹名";
            return null;
        }

        // 任务名额外拦严父自己的保留目录名（agents/产出/readme.md 等）：
        // 这些名字建得出来，但扫描会跳过，任务会“建了却看不见”（MiniMax V48.5.8 P2）。
        // 以点开头的名字同样会被 Desk.Tasks 跳过（core 里避开 .git 的那一跳，MiniMax V48.5.9 P2）。
        static string TaskNameError(string name)
        {
            string err = FolderNameError(name);
            if (err != null) return err;
            string trimmed = (name ?? "").Trim();
            if (trimmed.StartsWith("."))
                return "任务名不能以点开头（这类目录会被扫描跳过，建了也看不见）";
            if (Desk.IsReserved(trimmed))
                return "这是严父自己的目录名（如 agents、产出、_归档），不能当任务名";
            return null;
        }

        void RenameWorkspace(Workspace w)
        {
            using (InputForm f = new InputForm("重命名工作区", "新名字（同时改文件夹名）", w.Name))
            {
                if (f.ShowDialog(this) != DialogResult.OK) return;
                string name = (f.Value ?? "").Trim();
                string nameErr = FolderNameError(name);
                if (nameErr != null) { SetStatus(nameErr, true); return; }
                string oldPath = w.Path;
                string oldName = w.Name;
                bool oldHidden = w.Hidden;
                bool wasCurrent = Fs.Same(oldPath, ws != null ? ws.Path : "");
                string oldTrim = oldPath.TrimEnd('\\');
                string parent = Path.GetDirectoryName(oldTrim);
                if (string.IsNullOrEmpty(parent) || parent.TrimEnd('\\') == oldTrim)
                {
                    SetStatus("这是盘符根目录，不能重命名", true);
                    return;
                }
                string target = Path.Combine(parent, name);
                if (Fs.Same(target, oldPath)) { SetStatus("名字没变", false); return; }
                if (Fs.DirExists(target) || Fs.FileExists(target))
                {
                    SetStatus("已经有叫这个名字的文件/文件夹了", true);
                    return;
                }
                try { Directory.Move(oldPath, target); }
                catch (Exception ex)
                {
                    MessageBox.Show(this,
                        "现在：工作区没有改名。\n原因：" + ex.Message +
                        "\n下一步：关掉占用这个文件夹的资源管理器窗口再试；仍不行就看「设置 → 运行日志」。",
                        "重命名", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                w.Name = name;
                w.Path = target;
                string keepCurrent = wasCurrent ? target : (ws != null ? ws.Path : "");
                if (!SaveWorkspacesSafe(keepCurrent))
                {
                    w.Name = oldName;
                    w.Path = oldPath;
                    w.Hidden = oldHidden;
                    try
                    {
                        Directory.Move(target, oldPath);
                        SetStatus("没改名：配置保存失败，文件夹已改回", true);
                    }
                    catch
                    {
                        SetStatus("没改名：配置保存失败，但文件夹已改成 " + target + "，请手动改回或重新添加", true);
                    }
                    return;
                }
                if (wasCurrent) LoadWorkspace(target);
                else side.Reload(workspaces);
                SetStatus("改好了：" + name, false);
            }
        }

        void HideWorkspace(Workspace w)
        {
            if (w == null) return;
            // 和 RemoveWorkspace 同一口径：只拦“总共只剩一个”，
            // 不拦“只剩一个可见、还有已归档的”；后者归档后回欢迎页，已归档仍能放回来。
            if (workspaces.Count <= 1) { SetStatus("只剩这一个工作区，不能归档", true); return; }

            bool hidingCurrent = Fs.Same(w.Path, ws != null ? ws.Path : "");
            w.Hidden = true;
            string next = "";
            foreach (Workspace x in workspaces) if (!x.Hidden) { next = x.Path; break; }
            string keepCurrent = hidingCurrent ? next : (ws != null ? ws.Path : "");
            if (!SaveWorkspacesSafe(keepCurrent))
            {
                w.Hidden = false;
                SetStatus("没归档：配置保存失败，详见运行日志", true);
                return;
            }
            if (hidingCurrent) LoadWorkspace(next);
            else side.Reload(workspaces);
            SetStatus("已归档：「" + w.Name + "」· 在侧栏「已归档」里能找到", false);
        }

        // 只从列表移除，文件夹和里面的东西一个不动
        void RemoveWorkspace(Workspace w)
        {
            if (w == null) return;
            if (workspaces.Count <= 1) { SetStatus("只剩这一个工作区，不能移除", true); return; }
            if (MessageBox.Show(this,
                "把「" + w.Name + "」从工作区列表移除吗？\n\n" + w.Path +
                "\n\n只删配置里的这一条，文件夹和里面的文件都不动。以后还能重新选它。",
                "从列表移除", MessageBoxButtons.OKCancel, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2) != DialogResult.OK) return;

            int at = workspaces.IndexOf(w);
            string currentPath = ws != null ? ws.Path : "";
            bool removingCurrent = Fs.Same(w.Path, currentPath);

            workspaces.Remove(w);

            // 只有移除的是当前工作区才换页；移后台/已归档的不动当前任务和看板。
            // 一个可见的都不剩就回欢迎页，不把已归档的偷偷放出来。
            string next = currentPath;
            if (removingCurrent)
            {
                next = "";
                foreach (Workspace x in workspaces)
                    if (!x.Hidden && Fs.DirExists(x.Path)) { next = x.Path; break; }
            }

            if (!SaveWorkspacesSafe(next))
            {
                workspaces.Insert(Math.Max(0, Math.Min(at, workspaces.Count)), w);
                SetStatus("没移除：配置保存失败，详见运行日志", true);
                return;
            }

            if (removingCurrent) LoadWorkspace(next);
            else side.Reload(workspaces);
            Program.Log("工作区移出列表（不动文件）：" + w.Path);
            SetStatus("已从列表移除：「" + w.Name + "」· 文件夹没动", false);
        }

        void DeleteWorkspace(Workspace w)
        {
            if (workspaces.Count <= 1) { SetStatus("只剩这一个工作区，不能删", true); return; }

            // 工作区比单个任务重：多一道确认，要求打「同意」两个字。
            // 说明放第一行，避免长说明折行后把「同意」提示顶到可视区外。
            using (InputForm f = new InputForm("删除工作区（整个文件夹送回收站）",
                "要删就输入两个字：同意\n\n" +
                "这个工作区（" + w.Name + "）和里面所有任务：" + TrashHint(w.Path) + "\n" +
                "注意：这是把整个文件夹送进回收站，不是只删配置。", "",
                delegate (string v)
                {
                    return v == "同意" ? null : "请在上面输入「同意」两个字，再点确定。";
                }))
            {
                if (f.ShowDialog(this) != DialogResult.OK) return;
                string typed = (f.Value ?? "").Trim();
                if (typed != "同意")
                {
                    SetStatus("没打「同意」，什么都没删", true);
                    return;
                }
            }

            if (!Fs.ToRecycleBinAllowWorkspaceRoot(w.Path)) { SetStatus(TrashFailHint(w.Path), true); return; }

            string currentPath = ws != null ? ws.Path : "";
            bool removingCurrent = Fs.Same(w.Path, currentPath);
            int at = workspaces.IndexOf(w);
            workspaces.Remove(w);

            // 与「从列表移除」同一口径：只有删的是当前工作区才换页；
            // 一个可见的都不剩就回欢迎页，不把已归档的偷偷放出来。
            string next = currentPath;
            if (removingCurrent)
            {
                next = "";
                foreach (Workspace x in workspaces)
                    if (!x.Hidden && Fs.DirExists(x.Path)) { next = x.Path; break; }
            }

            bool saved = SaveWorkspacesSafe(next);
            if (!saved) workspaces.Insert(Math.Max(0, Math.Min(at, workspaces.Count)), w);
            if (removingCurrent) LoadWorkspace(next);
            else side.Reload(workspaces);
            SetStatus(saved
                ? "已删除送进回收站：「" + w.Name + "」"
                : "文件夹已送回收站，但配置没保存成功；重启后这条会变成死条目，点一下即可清理", true);
        }

        void Unshut(string path)
        {
            Workspace w = Cfg.FindWs(workspaces, path);
            if (w == null) return;
            w.Hidden = false;
            if (!SaveWorkspacesSafe(path))
            {
                w.Hidden = true;
                SetStatus("没打开：配置保存失败，详见运行日志", true);
                return;
            }
            LoadWorkspace(path);
            SetStatus("已打开：" + w.Name, false);
        }

        void PickFather()
        {
            if (task == null) return;
            List<AgentView> agents = VisibleAgents(task);

            bool hasCell = false;
            foreach (AgentView a in agents) if (a.HasCell) { hasCell = true; break; }
            if (!hasCell)
            {
                // 一个格子都没有：按现在开着的 AI 先建
                List<string> make = new List<string>();
                foreach (AgentView a in agents) if (a.Running) make.Add(a.Code);
                if (make.Count == 0)
                {
                    MessageBox.Show(this, "这个任务还没有格子，也没认出正在跑的 AI。\n先把 AI 打开，再点「重新检测」。",
                        "选主管", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                foreach (string code in make) Desk.EnsureCell(task.Path, task.Legacy, code);
                agents = VisibleAgents(task);
            }

            if (agents.Count == 0)
            {
                MessageBox.Show(this, "这个任务还没有能用的 AI，先添加一个。",
                    "选主管", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // 用对话框选，比拉一个系统菜单好看，也能看清谁开谁没开
            List<string> codes = new List<string>();
            Dictionary<string, bool> running = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            foreach (AgentView a in agents)
            {
                codes.Add(a.Code);
                running[a.Code] = a.Running;
            }

            using (FatherForm dlg = new FatherForm(codes, Desk.Supervisor(task.Path), running))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                if (dlg.AddNew)
                {
                    AddCell();
                    return;
                }
                if (dlg.Picked.Length > 0) SetFather(dlg.Picked);
            }
        }

        // 卡片右键：设为主管 / 不显示这个
        void AiCardMenu(string code)
        {
            ContextMenuStrip m = new ContextMenuStrip();
            m.ShowImageMargin = false;
            bool isFather = task != null && Fs.Same(Scanner.Canonical(code), Scanner.Canonical(Desk.Supervisor(task.Path)));

            if (task != null && !isFather)
                m.Items.Add("让它当这个任务的主管", null, delegate { SetFather(code); });
            if (isFather)
                m.Items.Add("它就是这个任务的主管").Enabled = false;

            m.Items.Add(new ToolStripSeparator());

            if (isFather)
            {
                ToolStripMenuItem no = new ToolStripMenuItem("不能忽略（它还是这个任务的主管）");
                no.Enabled = false;
                m.Items.Add(no);
            }
            else
            {
                m.Items.Add("忽略这个（随时能恢复）", null, delegate { IgnoreAi(code); });
            }
            ShowMenu(m);
        }

        void IgnoreAi(string code)
        {
            List<string> list = Cfg.HiddenAi();
            string v = Scanner.Norm(Scanner.Canonical(code));
            if (!list.Contains(v)) list.Add(v);
            if (!Cfg.SetHiddenAi(list))
            {
                SetStatus("配置没保存成功，重启后这次忽略会丢；详见运行日志", true);
                return;
            }
            Program.Log("忽略：" + code);
            SnapshotNoteHidden(v);   // 快照里的忽略表同步，别等下一轮扫描
            FillCards();             // 立刻重画：scanning 时 RefreshNow 会被跳过
            SetStatus("先忽略「" + Scanner.DisplayName(code) + "」；设置里能放回来", false);
            RefreshNow(false, false);
        }

        // 用户动作改的是配置/state，快照要等下一轮扫描；这三个小同步避免“改了但卡片还显示旧值”
        void SnapshotNoteHidden(string code)
        {
            Desk.Snapshot s = snapshot;
            if (s == null || s.HiddenAi == null) return;
            // 忽略 = 加进忽略表（V48.5.22 这里误写成 Remove，等于没同步）
            string k = Scanner.Norm(Scanner.Canonical(code));
            if (!s.HiddenAi.Contains(k)) s.HiddenAi.Add(k);
        }

        void SnapshotNoteVisible(string code)
        {
            Desk.Snapshot s = snapshot;
            if (s == null || s.HiddenAi == null) return;
            s.HiddenAi.Remove(Scanner.Norm(Scanner.Canonical(code)));
            s.HiddenAi.Remove(Scanner.Norm(code));
        }

        void SnapshotNoteCells(string taskPath, string code)
        {
            Desk.Snapshot s = snapshot;
            if (s == null || s.CellsByTask == null || string.IsNullOrEmpty(code)) return;
            List<string> cells;
            if (!s.CellsByTask.TryGetValue(taskPath, out cells))
            {
                cells = new List<string>();
                s.CellsByTask[taskPath] = cells;
            }
            foreach (string c in cells)
                if (string.Equals(c, code, StringComparison.OrdinalIgnoreCase)) return;
            cells.Add(code);
        }

        void SnapshotNoteSupervisor(string taskPath, string code)
        {
            Desk.Snapshot s = snapshot;
            if (s == null || s.Supervisors == null) return;
            s.Supervisors[taskPath] = code ?? "";
            SnapshotNoteCells(taskPath, code);
        }

        void AddCell()
        {
            if (task == null) return;
            using (ControllerForm f = new ControllerForm())
            {
                if (f.ShowDialog(this) != DialogResult.OK || f.Code.Length == 0) return;
                // 试玩只动临时工作区，不能改用户真实 config
                if (!previewMode)
                {
                    string procName = "";
                    try
                    {
                        if (!string.IsNullOrEmpty(f.ExePath))
                            procName = System.IO.Path.GetFileNameWithoutExtension(f.ExePath);
                    }
                    catch { }

                    string saveErr;
                    if (!Cfg.TrySaveCustomAgentAndUnhide(f.Code, f.Display, f.ExePath, procName, out saveErr))
                    {
                        string msg = saveErr.Length > 0 ? saveErr : "配置没保存成功：自定义 AI 未持久化，详见运行日志。";
                        MessageBox.Show(this, msg, "严父", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        SetStatus(msg, true);
                        return;
                    }
                }
                Scanner.Remember(f.Code, f.Display);
                Desk.EnsureCell(task.Path, task.Legacy, f.Code);
                SnapshotNoteVisible(f.Code);
                SnapshotNoteCells(task.Path, f.Code);
                FillCards();
                SetStatus("加好了：" + f.Display, false);
            }
        }

        void SetFather(string code)
        {
            if (task == null) return;
            if (!previewMode && !Cfg.UnhideAi(code))
                SetStatusNotice("配置没保存成功：忽略表没更新，详见运行日志");
            Desk.EnsureCell(task.Path, task.Legacy, code);
            if (!Desk.SetSupervisor(task.Path, Scanner.Canonical(code)))
            {
                SetStatus("主管没写进去（state.ini 写失败），详见运行日志", true);
                return;
            }
            SnapshotNoteSupervisor(task.Path, Scanner.Canonical(code));
            FillCards();   // 立刻用新主管重画，不用等下一轮快照
            RefreshNow(false, false);
            SetStatus("主管：" + Scanner.DisplayName(code), false);
        }

        void CallFather()
        {
            if (task == null) return;
            string father = Desk.Supervisor(task.Path);
            if (father.Length == 0) { PickFather(); return; }

            List<string> cells = Desk.Cells(task.Path, task.Legacy);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("读：" + Path.Combine(task.Path, Desk.ReadmeName) +
                          "，台账是 " + Path.Combine(task.Path, Desk.LedgerName) + "。");
            sb.AppendLine("你是这个任务的主管，活归你安排，结果也归你收。");
            if (cells.Count > 0)
            {
                List<string> named = new List<string>();
                foreach (string c in cells)
                {
                    string dn = Scanner.DisplayName(c);
                    named.Add(dn == c ? c : dn + "（" + c + "）");
                }
                sb.AppendLine("现在的格子：" + string.Join("、", named.ToArray()) + "。");
            }
            else
                sb.AppendLine("现在还没有格子。等第一件活要派出去时，告诉我给谁，我再建。");
            sb.AppendLine("每张单第一行写「派: 」加你自己的名字，我这边才知道是谁派出去的。");
            sb.AppendLine("派单放 agents\\<代号>\\inbox\\，办完的回执放 agents\\<代号>\\outbox\\，编号要一致。");
            sb.AppendLine("一张单只给一个 AI；要两个人干，开两张单，编号不要重复。");
            sb.AppendLine("领了单就把那张单挪进同目录的 在做\\ 里（或者写一个 <编号>.claim），我这边才知道你在做；做完了再从 在做\\ 挪到 outbox\\。");
            sb.AppendLine("每件活的产物放 " + Path.Combine(task.Path, Desk.OutputName) + "\\<编号>\\。");
            sb.AppendLine("然后等我派活。");

            // 剪贴板被占用时在 UI 定时器里重试，不 Sleep 卡界面
            Program.SetClipboardAsync(sb.ToString(), delegate (bool ok)
            {
                if (!ok) { SetStatus("剪贴板被占着，稍后再点一次", true); return; }
                string why;
                bool popped = Scanner.BringToFront(father, out why);
                SetStatus("口令已复制，粘给「" + Scanner.DisplayName(father) + "」就行" +
                          (popped ? "（已经把它叫到前面了）" : "（" + why + "；口令还在剪贴板，手动点开再粘）"), !popped);
            });
        }

        Ticket Selected()
        {
            if (board == null || board.SelectedItems.Count == 0) return null;
            return board.SelectedItems[0].Tag as Ticket;
        }

        void CopyWhere()
        {
            Ticket t = Selected();
            if (t == null) { SetStatus("先点一行再复制", true); return; }
            if (t.Where.Length == 0) { SetStatus("这一件还没写东西在哪", true); return; }
            string where = t.Where;
            Program.SetClipboardAsync(where, delegate (bool ok)
            {
                if (!ok) { SetStatus("剪贴板被占着，稍后再试", true); return; }
                SetStatus("已复制位置：" + where, false);
            });
        }

        void OpenWhere()
        {
            Ticket t = Selected();
            if (t == null) return;
            if (t.Where.Length == 0) { SetStatus("这一件还没写东西在哪", true); return; }
            OpenPath(t.Where);
        }

        void OpenPath(string path)
        {
            try
            {
                if (Fs.DirExists(path)) Process.Start("explorer.exe", "\"" + path + "\"");
                else if (Fs.FileExists(path)) Process.Start("explorer.exe", "/select,\"" + path + "\"");
                else
                {
                    string dir = Path.GetDirectoryName(path);
                    if (Fs.DirExists(dir)) Process.Start("explorer.exe", "\"" + dir + "\"");
                    else SetStatus("这个位置已经不在了", true);
                }
            }
            catch (Exception ex)
            {
                SetStatus("打不开这个位置：" + path, true);
                Program.Log("打开位置失败：" + path + " · " + ex.Message);
            }
        }

        void RowMenu(Ticket t)
        {
            board.SelectedItems.Clear();
            foreach (ListViewItem it in board.Items)
                if (it.Tag == t) { it.Selected = true; break; }

            ContextMenuStrip m = new ContextMenuStrip();
            m.ShowImageMargin = false;
            Ticket sel = Selected();
            if (sel != null && sel.Status == "已完成")
                m.Items.Add("把回执转告主管（复制 + 顶窗口）", null, delegate { PassToFather(sel); });
            else if (sel != null && sel.Status == "已提交")
                m.Items.Add("主管已经处理了", null, delegate { MarkHandled(sel); });
            else if (sel != null && sel.Status == "已处理")
                m.Items.Add("这件事办完了").Enabled = false;
            // 坏文件名不能只亮红灯：给重命名和忽略两个出口（Qoder 130 的第 2 条）
            bool badName = sel != null && (sel.BadName || sel.Status == "文件名异常");
            if (badName)
            {
                m.Items.Add("重命名这个文件…", null, delegate { RenameTicketFile(sel); });
                m.Items.Add("忽略这张单（移到「忽略」，可恢复）", null, delegate { IgnoreTicketFile(sel); });
                m.Items.Add(new ToolStripSeparator());
            }
            bool hasUserStatus = sel != null && task != null &&
                Desk.ReadUserStatus(task.Path, sel.Id, sel.Code).Length > 0;
            if (hasUserStatus)
                m.Items.Add("撤销我的确认（回到已完成）", null, delegate { ClearTicketStatus(sel); });

            m.Items.Add("复制位置", null, delegate { CopyWhere(); });
            m.Items.Add("打开位置", null, delegate { OpenWhere(); });
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("打开这个任务的产出", null, delegate { if (task != null) OpenPath(Desk.OutputDir(task.Path, "")); });
            m.Items.Add("打开这个任务", null, delegate { if (task != null) OpenPath(task.Path); });
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("把 30 天前的旧条收起来", null, delegate { ArchiveOld(); });
            ShowMenu(m);
        }

        // 坏文件名：只改用户点的那一个文件，不替 AI 自动改名
        void RenameTicketFile(Ticket t)
        {
            if (t == null || task == null) return;
            string file = t.ReplyPath.Length > 0 ? t.ReplyPath : t.SendPath;
            if (file.Length == 0 || !Fs.FileExists(file)) { SetStatus("找不到这张单的文件", true); return; }
            string dir = Path.GetDirectoryName(file);
            using (InputForm f = new InputForm("重命名文件",
                "新文件名要带编号，例如 YF-20261124-001.md；改完我会重新认。", Path.GetFileName(file)))
            {
                if (f.ShowDialog(this) != DialogResult.OK) return;
                string name = (f.Value ?? "").Trim();
                if (name.Length == 0) { SetStatus("文件名不能空", true); return; }
                if (name.EndsWith(".")) { SetStatus("文件名不能以点结尾", true); return; }
                if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                {
                    SetStatus("文件名里不能带路径分隔符或 \\ / : * ? \" < > |", true);
                    return;
                }
                if (IsReservedName(name))
                {
                    SetStatus("这是 Windows 保留名（如 CON、NUL、COM1），不能当文件名", true);
                    return;
                }
                if (!name.EndsWith(".md", StringComparison.OrdinalIgnoreCase)) name += ".md";
                // 先补 .md 再量长度，避免 100 字输入实际落盘 103 字（Gemini4 V48.5.8 P4）。
                if (name.Length > 100) { SetStatus("文件名太长，先控制在 100 字以内（含 .md）", true); return; }
                string target = Path.Combine(dir, name);
                string newId = Parser.IdOf(target);
                if (newId.Length == 0)
                {
                    SetStatus("这个文件名还是认不出编号，要像 YF-20261124-001 或 T-20261124-001", true);
                    return;
                }
                // 编号是状态确认（id+code）和领单标记（<编号>.claim）的键，改了就对不上；
                // 只约束“原来就有合法编号”的文件——坏文件名修成合法编号是允许的
                string oldId = Parser.IdOf(file);
                if (oldId.Length > 0 && !string.Equals(newId, oldId, StringComparison.OrdinalIgnoreCase))
                {
                    SetStatus("编号不能改：领单标记和已确认状态都按编号对，改了会丢", true);
                    return;
                }
                if (Fs.FileExists(target)) { SetStatus("同目录已经有这个名字了", true); return; }
                try { File.Move(file, target); }
                catch (Exception ex)
                {
                    SetStatus("改不了这个文件名：" + ex.Message, true);
                    Program.Log("重命名工单文件失败：" + file + " → " + target + " · " + ex.Message);
                    return;
                }
                Program.Log("重命名工单文件：" + file + " → " + target);
                SetStatus("改好了：" + name, false);
                RefreshNow(false, false);
            }
        }

        // 忽略坏名单：移到任务下的「忽略」文件夹，文件一份不删
        void IgnoreTicketFile(Ticket t)
        {
            if (t == null || task == null) return;
            List<string> files = new List<string>();
            if (t.SendPath.Length > 0 && Fs.FileExists(t.SendPath)) files.Add(t.SendPath);
            if (t.ReplyPath.Length > 0 && Fs.FileExists(t.ReplyPath) &&
                !files.Contains(t.ReplyPath)) files.Add(t.ReplyPath);
            if (files.Count == 0) { SetStatus("这张单的文件已经不在了", true); return; }
            if (MessageBox.Show(this,
                "把这张单的文件移到任务下的「忽略」文件夹？\n\n" + string.Join("\n", files.ToArray()) +
                "\n\n文件一份不删，随时能从「任务 ⋯ → 打开忽略文件夹」挪回来。",
                "忽略这张单", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;

            string dir = Path.Combine(task.Path, "忽略");
            try { Directory.CreateDirectory(dir); }
            catch (Exception ex) { SetStatus("建不了「忽略」文件夹：" + ex.Message, true); return; }

            int moved = 0;
            foreach (string file in files)
            {
                string target = Path.Combine(dir, Path.GetFileName(file));
                if (Fs.FileExists(target))
                    target = Path.Combine(dir, Path.GetFileNameWithoutExtension(file) + "_" +
                        DateTime.Now.ToString("HHmmss") + Path.GetExtension(file));
                try { File.Move(file, target); moved++; }
                catch (Exception ex) { Program.Log("忽略工单文件失败：" + file + " · " + ex.Message); }
            }
            if (moved == 0) { SetStatus("一个都没移走，稍后再试", true); return; }
            Program.Log("忽略工单文件：" + moved + " 个 · " + task.Path);
            SetStatus("先忽略了 " + moved + " 个文件；「任务 ⋯ → 打开忽略文件夹」能挪回来", false);
            RefreshNow(false, false);
        }

        // 处理回执 = 传个话：把回执摘要复制好，把主管窗口顶到前面，记成已处理
        // 回执来源写接单人（t.Who / t.Code），不能写成主管自己。
        string PassText(Ticket t)
        {
            string what = string.IsNullOrEmpty(t.What) ? "（回执里没写干了什么）" : t.What;
            string where = string.IsNullOrEmpty(t.Where) ? "（没写东西在哪）" : t.Where;
            string who = string.IsNullOrEmpty(t.Who) ? Scanner.DisplayName(t.Code) : Scanner.DisplayName(t.Who);

            StringBuilder sb = new StringBuilder();
            sb.AppendLine(t.Id + " 好了：" + what);
            sb.AppendLine("东西在：" + where);
            sb.AppendLine("（来自 " + who + " 的回执，已转告）");
            return sb.ToString();
        }

        void PassToFather(Ticket t)
        {
            if (t == null) return;
            if (task == null) return;
            Task owner = task;   // 抓住发起时的归属任务：回调里只用它，不读会变的字段

            string father = Desk.Supervisor(owner.Path);
            if (father.Length == 0) { SetStatus("这个任务还没选主管", true); return; }

            Program.SetClipboardAsync(PassText(t), delegate (bool ok, string reason)
            {
                if (!ok)
                {
                    // 被后一次复制顶掉不算失败，别弹假的“剪贴板被占”
                    if (reason != "已被新的复制请求取代") SetStatus("剪贴板被占着，稍后再点", true);
                    return;
                }
                if (task == null || !Fs.Same(owner.Path, task.Path))
                {
                    SetStatus("任务已经切走了，这条没记状态；回执已经复制，可以粘给主管", true);
                    return;
                }
                string why;
                bool popped = Scanner.BringToFront(father, out why);
                SetTicketStatus(t, owner, "已提交");
                SetStatus("回执已复制，粘给「" + Scanner.DisplayName(father) + "」" +
                          (popped ? "（已经把它叫到前面了）" : "（" + why + "；口令还在剪贴板，手动点开再粘）"), !popped);
            });
        }

        void MarkHandled(Ticket t)
        {
            if (task == null) return;
            SetTicketStatus(t, task, "已处理");
        }

        // 用户确认状态：只写边车。回执里的「状态:」是 AI 自己写的，不动它
        void SetTicketStatus(Ticket t, Task owner, string status)
        {
            if (t == null || t.ReplyPath.Length == 0) { SetStatus("这张单还没有回执文件", true); return; }
            if (owner == null) return;
            if (Desk.WriteUserStatus(owner.Path, t.Id, t.Code, status, t.ReplyPath))
            {
                t.Status = status;
                Desk.RefreshLedgerSoon(owner.Path, tickets);   // 用户动作立刻写台账
                SetStatus(t.Id + " → " + status, false);
                RefreshNow(false, false);
            }
            else SetStatus("这条状态没记下来，稍后再试", true);
        }

        void ClearTicketStatus(Ticket t)
        {
            if (t == null) return;
            Task owner = task;
            if (owner == null) return;
            if (Desk.ClearUserStatus(owner.Path, t.Id, t.Code))
            {
                t.Status = "已完成";
                Desk.RefreshLedgerSoon(owner.Path, tickets);   // 用户动作立刻写台账
                SetStatus(t.Id + " 退回「已完成」", false);
                RefreshNow(false, false);
            }
            else SetStatus("撤不掉这条确认，稍后再试", true);
        }

        void OpenFolder()
        {
            if (task != null) { OpenPath(task.Path); return; }
            if (ws != null) OpenPath(ws.Path);
        }

        void ArchiveOld()
        {
            if (task == null) return;
            DateTime limit = DateTime.Now.AddDays(-30);
            int movedGroups = 0, movedFiles = 0, skippedGroups = 0, failedGroups = 0;
            string oldDir = Path.Combine(task.Path, "旧条");
            foreach (string code in Desk.Cells(task.Path, task.Legacy))
            {
                string dir = Desk.CellDir(task.Path, task.Legacy, code);
                string inbox = Path.Combine(dir, Desk.InboxName);
                string doing = Path.Combine(inbox, "在做");
                string outbox = Path.Combine(dir, Desk.OutboxName);

                // 先把这个格子的文件全收齐，再按编号整组处理：逐文件按时间搬会把一张单拆成两半
                List<string> files = new List<string>();
                bool enumFailed = false;
                foreach (string side in new string[] { inbox, doing, outbox })
                {
                    if (!Fs.DirExists(side)) continue;
                    try
                    {
                        foreach (string f in Directory.GetFiles(side))
                        {
                            string ext = Path.GetExtension(f);
                            if (string.Equals(ext, ".md", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(ext, ".claim", StringComparison.OrdinalIgnoreCase))
                                files.Add(f);
                        }
                    }
                    catch (Exception ex)
                    {
                        Program.Log("收旧条跳过：" + side + " · " + ex.Message);
                        enumFailed = true;
                    }
                }
                if (enumFailed) { skippedGroups++; continue; }   // 枚举不全：整格不动

                Dictionary<string, List<string>> groups =
                    new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                foreach (string f in files)
                {
                    string id = Parser.IdOf(f);
                    if (id.Length == 0) continue;
                    List<string> g;
                    if (!groups.TryGetValue(id, out g)) { g = new List<string>(); groups[id] = g; }
                    g.Add(f);
                }

                foreach (KeyValuePair<string, List<string>> kv in groups)
                {
                    List<string> g = kv.Value;
                    bool keep = false;
                    // 组里只要有一个“新”文件（含今天刚领的单），整组保留
                    foreach (string f in g)
                    {
                        try { if (File.GetLastWriteTime(f) >= limit) { keep = true; break; } }
                        catch { keep = true; break; }
                    }
                    // 有非空回执才算做完；没有/空回执/读不到都保留
                    if (!keep && !HasUsableReply(dir, kv.Key)) keep = true;
                    // 同一位置同号两张（撞号）：整组保留，别替用户挑一张收走
                    if (!keep && HasConflict(g)) keep = true;
                    if (keep) { skippedGroups++; continue; }

                    Directory.CreateDirectory(oldDir);
                    List<string[]> movedPairs = new List<string[]>();
                    bool failed = false;
                    foreach (string f in g)
                    {
                        try
                        {
                            string target = Path.Combine(oldDir, Path.GetFileName(f));
                            if (File.Exists(target))
                            {
                                string stem = Path.GetFileNameWithoutExtension(f);
                                string ext = Path.GetExtension(f);
                                string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                                for (int n = 1; n < 1000; n++)
                                {
                                    target = Path.Combine(oldDir, stem + "_" + stamp + "_" + n + ext);
                                    if (!File.Exists(target)) break;
                                }
                            }
                            File.Move(f, target);
                            movedPairs.Add(new string[] { f, target });
                            Program.Log("收旧条：" + kv.Key + " · " + f + " → " + target);
                        }
                        catch (Exception ex)
                        {
                            failed = true;
                            Program.Log("收旧条失败：" + f + " · " + ex.Message);
                            break;
                        }
                    }
                    if (failed)
                    {
                        failedGroups++;
                        // 整组回滚：已经搬走的搬回来，别让一张单一半在 旧条、一半在原处
                        for (int i = movedPairs.Count - 1; i >= 0; i--)
                        {
                            try { if (!File.Exists(movedPairs[i][0])) File.Move(movedPairs[i][1], movedPairs[i][0]); }
                            catch (Exception ex) { Program.Log("收旧条回滚失败：" + movedPairs[i][0] + " · " + ex.Message); }
                        }
                    }
                    else
                    {
                        movedGroups++;
                        movedFiles += movedPairs.Count;
                    }
                }
            }
            RefreshNow(false, false);
            string extra = skippedGroups > 0 ? "；" + skippedGroups + " 张还在执行/有冲突/有新文件，先留着" : "";
            if (failedGroups > 0)
                SetStatus("收起了 " + movedGroups + " 张（" + movedFiles + " 个文件），另有 " + failedGroups +
                    " 张没收走（占用/权限），详情看运行日志", true);
            else if (movedGroups == 0)
                SetStatus(skippedGroups > 0 ? "没有可收的旧条" + extra : "没有满 30 天的旧条，什么都没动", false);
            else
                SetStatus("收起了 " + movedGroups + " 张旧条（" + movedFiles + " 个文件，移到 旧条\\）" + extra, false);
        }

        // 同格 outbox 里有没有这个编号的“非空”回执；空回执不算做完，枚举失败也按没回执保守处理
        static bool HasUsableReply(string cellDir, string id)
        {
            try
            {
                foreach (string f in Directory.GetFiles(Path.Combine(cellDir, Desk.OutboxName), "*.md"))
                {
                    if (!string.Equals(Parser.IdOf(f), id, StringComparison.OrdinalIgnoreCase)) continue;
                    try { if (new FileInfo(f).Length > 0) return true; } catch { return false; }
                }
            }
            catch { return false; }
            return false;
        }

        // 同一目录里同号出现两张 .md（或两条 .claim）才算撞号；同目录 .md + .claim 是正常的一单
        static bool HasConflict(List<string> group)
        {
            Dictionary<string, int> md = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, int> claim = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (string f in group)
            {
                string side = Path.GetDirectoryName(f) ?? "";
                bool isClaim = string.Equals(Path.GetExtension(f), ".claim", StringComparison.OrdinalIgnoreCase);
                Dictionary<string, int> d = isClaim ? claim : md;
                int n;
                d.TryGetValue(side, out n);
                if (n + 1 > 1) return true;
                d[side] = n + 1;
            }
            return false;
        }
    }
}
