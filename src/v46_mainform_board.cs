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
        // ---------- 数据 ----------

        // 快照说盘根不通（含半死盘）时，UI 线程不要再碰盘
        bool SnapshotSaysDriveDown(string path)
        {
            Desk.Snapshot s = snapshot;
            if (s == null) return false;
            Desk.SnapshotWorkspace w;
            if (!s.Workspaces.TryGetValue(path, out w)) return false;
            return !w.DriveOk;
        }

        void LoadWorkspace(string path)
        {
            DisarmFsWatcher();
            ResetScanGate();       // 切工作区作废旧扫描轮次，清掉超时冷却
            ResetBoardFilters();   // 换工作区不把上个工作区的搜索/页签带过来
            ws = Cfg.FindWs(workspaces, path);
            if (ws == null)
                foreach (Workspace w in workspaces)
                    if (!w.Hidden) { ws = w; break; }
            task = null;
            lastDone = -1;   // 切工作区不把上个任务的已交数带过来
            lastBad = -1;    // 地址异常提醒也重新起算
            taskMissRounds = 0;
            wsMissRounds = 0;
            readFailNotice = false;
            SetReadFailBanner(false);   // 切工作区立刻清掉旧横幅，不等下一次发布（DeepSeek 126 的 P3-2）
            pendingWs = "";
            scanEpoch++;
            if (ws == null)
            {
                side.Reload(workspaces);
                ShowPage();
                return;
            }
            if (ws.Hidden)
            {
                // 归档的只能从「已归档」里点开；这里不偷偷解归档（复核 P2-2）
                ws = null;
                side.Reload(workspaces);
                ShowPage();
                return;
            }
            // 盘暂时摸不到：别在这里建目录、别写 current，配置保留（DeepSeek 119 的 P2）
            if (SnapshotSaysDriveDown(ws.Path) || (!Fs.DirExists(ws.Path) && !Fs.DriveAvailable(ws.Path)))
            {
                Program.Log("工作区所在盘不可用，先不打开：" + ws.Path);
                pendingWs = ws.Path;   // 盘恢复后自动接回来
                ws = null;
                side.Reload(workspaces);
                ShowPage();
                SetStatus("工作区所在盘暂时不可用，配置已保留", true);
                return;
            }
            // 盘在、目录没了：别静默 EnsureWorkspace 建一个空工作区（DeepSeek 120 的 P3）
            if (!Fs.DirExists(ws.Path))
            {
                Workspace gone = ws;
                Program.Log("工作区目录已不在，从列表移除：" + gone.Path);
                for (int i = workspaces.Count - 1; i >= 0; i--)
                    if (Fs.Same(workspaces[i].Path, gone.Path)) workspaces.RemoveAt(i);

                string next = "";
                foreach (Workspace w in workspaces)
                    if (!w.Hidden && !SnapshotSaysDriveDown(w.Path) && Fs.DirExists(w.Path)) { next = w.Path; break; }

                if (workspaces.Count == 0) SetCfgSafe("desk", "");
                bool saved = SaveWorkspacesSafe(next);

                ws = null;
                task = null;
                tasks = new List<Task>();
                tickets = new List<Ticket>();
                lastDone = -1;
                lastBad = -1;
                SetCfgSafe("lasttask", "");
                if (side != null) { side.CurrentWs = ""; side.CurrentTask = ""; side.Reload(workspaces); }
                if (next.Length > 0) LoadWorkspace(next);
                else { tasks = new List<Task>(); ShowPage(); FillCards(); }
                SetStatus(saved
                    ? "工作区目录已不在，已从列表移除：" + gone.Name
                    : "工作区目录已不在，但配置没保存成功；下次启动可能还出现：" + gone.Name, true);
                return;
            }
            // 已有工作区的 index.md 若不是严父写的，只读打开，不接管也不崩
            string ensureErr;
            if (!Desk.TryEnsureWorkspace(ws.Path, out ensureErr))
            {
                Program.Log("工作区索引不接管：" + ensureErr);
                SetStatusNotice("这个工作区的 index.md 不是严父的：按只读打开，不会改动它");
            }
            SaveWorkspacesSafe(ws.Path);
            ArmFsWatcher();
            ApplyPollInterval();
            tasks = Desk.Tasks(ws.Path, ws);
            side.CurrentWs = ws.Path;
            side.CurrentTask = "";
            side.Reload(workspaces);

            // 回到上次那个任务
            string last = Cfg.Get("lasttask", "");
            Task pick = null;
            foreach (Task t in tasks) if (Fs.Same(t.Path, last)) { pick = t; break; }
            if (pick == null && tasks.Count > 0) pick = tasks[0];
            if (pick != null) OpenTask(pick);
            else { ShowPage(); RefreshNow(false, false); }   // 启动就扫一遍，别等用户点重新检测
        }

        void OpenTask(Task t)
        {
            ResetBoardFilters();   // 换任务不把上个任务的搜索/页签带过来
            lastDone = -1;   // 换任务重新起算角标
            lastBad = -1;    // 地址异常提醒也重新起算
            taskMissRounds = 0;
            readFailNotice = false;
            SetReadFailBanner(false);   // 切任务立刻清掉旧横幅（DeepSeek 126 的 P3-2）
            if (t != null && side != null) side.ExpandFor(t.Path);
            task = t;
            if (t != null)
            {
                Desk.EnsureTaskFolder(t.Path);
                SetCfgSafe("lasttask", t.Path);
                side.CurrentTask = t.Path;
            }
            // 切任务时快照签名通常没变，后台扫描会因“没变化”跳过发布；
            // 必须立刻用现有快照把 tickets/看板/主管卡/卡片切过来，否则会停在上一单
            Desk.Snapshot snapNow = snapshot;
            if (snapNow != null) side.Reload(workspaces, snapNow); else side.Reload(workspaces);
            if (t != null)
            {
                List<Ticket> tkNow;
                tickets = (snapNow != null && snapNow.Tickets.TryGetValue(t.Path, out tkNow))
                    ? new List<Ticket>(tkNow) : new List<Ticket>();
                FillBoard();
                RefreshFatherCard();
                FillCards();
            }
            else
            {
                tickets = new List<Ticket>();
            }
            ShowPage();
            RefreshNow(false, false);
        }

        void ShowPage()
        {
            HideBoardTip();
            bool onTask = task != null;
            bool welcome = ws == null;
            if (pageWelcome != null)
            {
                pageWelcome.Visible = welcome;
                if (welcome) { FillWelcome(); pageWelcome.BringToFront(); }
            }
            if (pageTask != null) pageTask.Visible = !welcome && onTask;
            if (pageWs != null) pageWs.Visible = !welcome && !onTask;
            if (btnNewTaskBig != null) btnNewTaskBig.Visible = tasks.Count == 0;

            // 没有任务时，主管按钮和「收旧条」都是死动作，藏起来
            if (!onTask && lblFather != null) { lblFather.Text = ""; lblProgress.Text = ""; }
            if (btnCall != null) { btnCall.Visible = onTask; LayoutCard(); }
            if (btnSwap != null) btnSwap.Visible = onTask;

            // 第一次打开：主卡、AI 行、底部按钮都不该占地方，整块让给引导
            // 真的第一次：侧栏也收起来，整个窗口只剩引导
            // 该不该显示，先算成一个值再用。不要在下一行读 side.Visible —— 它是 getter，
            // 父级不可见时返 false，跟着设就会把分隔条留在错的可见状态（以前靠 VisibleChanged 自愈）。
            bool showSide = !(welcome && workspaces.Count == 0);
            if (side != null) side.Visible = showSide;
            if (sideSplit != null) sideSplit.Visible = showSide;
            if (cardHost != null) cardHost.Visible = !welcome;
            if (aiHost != null) aiHost.Visible = !welcome;
            if (footerHost != null) footerHost.Visible = !welcome;


            if (ws == null)
            {
                return;
            }
            // 顶栏删了：当前位置写进看板标题，一眼知道在哪
            SetReadFailBanner(readFailNotice);
            if (lblTaskBig != null) lblTaskBig.Text = onTask ? task.Name : (ws != null ? ws.Name : "");

            if (lblWsName != null)
            {
                lblWsName.Text = ws.Name;
                lblWsPath.Text = ws.Path;
                Control hint = pageWs.Controls["wsHint"];
                if (hint != null) hint.Visible = tasks.Count == 0;
            }
        }

        // 读不到任务时标题常驻提醒：状态栏会被下一个动作覆盖（DeepSeek 120 的 P3-1）
        void SetReadFailBanner(bool on)
        {
            readFailNotice = on;
            RefreshBoardTitle();
        }

        // 标题同时承担两件事：读不到任务、以及“有 N 张单要看一下”。
        // 后者点开能看回执原文，静默失败不再静默（外部复评 127 的 P1）。
        void RefreshBoardTitle()
        {
            if (boardTitle == null) return;
            if (readFailNotice)
            {
                boardTitle.Text = "工单 · 读不到（占用或无权限）";
                boardTitle.ForeColor = Theme.Warning;
                boardTitle.Cursor = Cursors.Default;
                return;
            }
            int bad = 0;
            foreach (Ticket t in tickets) if (IsUnreadable(t)) bad++;
            // 新冒出来的地址异常弹一次气泡：别让「要看一下」为空时以为单丢了
            if (lastBad >= 0 && bad > lastBad && bad > 0 && task != null && ball != null)
                FlashBubble(task.Name, bad + " 张单地址异常，点「要看一下」");
            lastBad = bad;
            if (bad > 0)
            {
                boardTitle.Text = "工单 · " + bad + " 张单要看一下";
                boardTitle.ForeColor = Theme.Warning;
                boardTitle.Cursor = Cursors.Hand;
            }
            else
            {
                boardTitle.Text = "工单";
                boardTitle.ForeColor = Theme.Ink;
                boardTitle.Cursor = Cursors.Default;
            }
        }

        static bool IsUnreadable(Ticket t)
        {
            return t.BadName || t.Status == "文件名异常" ||
                   t.Status == "地址没写" || t.Status == "地址不全" ||
                   t.Status == "地址失效" || t.Status == "地址读不到" ||
                   t.Status == "产物为空" || t.Status == "撞号";
        }

        void ShowBoardIssues()
        {
            if (readFailNotice || boardTitle == null) return;
            StringBuilder sb = new StringBuilder();
            int n = 0;
            foreach (Ticket t in tickets)
            {
                if (!IsUnreadable(t)) continue;
                n++;
                sb.AppendLine(t.Id + " · " + t.Status + (t.Duplicate ? " · 撞号" : ""));
                if (!string.IsNullOrEmpty(t.What)) sb.AppendLine("标题：" + t.What);
                if (t.ReplyPath.Length > 0) sb.AppendLine("回执：" + t.ReplyPath);
                else if (t.SendPath.Length > 0) sb.AppendLine("派单：" + t.SendPath);
                sb.AppendLine("原文：");
                sb.AppendLine(string.IsNullOrEmpty(t.ReplyText) ? t.SendText : t.ReplyText);
                sb.AppendLine(new string('-', 60));
            }
            if (n == 0) return;

            using (Form f = new Form())
            {
                f.Text = "要看一下的工单（" + n + " 张）";
                f.StartPosition = FormStartPosition.CenterParent;
                f.Size = Dpi.Sz(760, 560);
                f.MinimizeBox = false;
                f.ShowInTaskbar = false;
                f.Font = Theme.FBody;
                f.BackColor = Theme.White;
                TextBox box = new TextBox();
                box.Multiline = true;
                box.ReadOnly = true;
                box.ScrollBars = ScrollBars.Both;
                box.WordWrap = false;
                box.Dock = DockStyle.Fill;
                box.Font = Theme.FBody;
                box.BackColor = Theme.White;
                box.Text = sb.ToString();
                f.Controls.Add(box);
                f.KeyPreview = true;
                f.KeyDown += delegate (object s, KeyEventArgs e)
                {
                    if (e.KeyCode == Keys.Escape) f.Close();
                };
                f.ShowDialog(this);
            }
        }

        // owner-draw 的 ListView 自带 ShowItemToolTips 在真机不弹，这里用无焦点小窗自己弹
        void ShowBoardTip(Point p)
        {
            if (board == null || boardTip == null) return;
            if (DateTime.Now < tipSuppressUntil) return;
            ListViewHitTestInfo hit = board.HitTest(p);
            if (hit.Item == null) { HideBoardTip(); return; }
            string text = hit.Item.ToolTipText;
            if (string.IsNullOrEmpty(text)) return;
            string key = hit.Item.Index + "|" + text;
            // 同一条且还显示着才不重弹；被外部收掉后允许再弹（DeepSeek 123 的防御性建议）
            if (key == boardTipKey && boardTip.Visible) return;
            boardTipKey = key;
            boardTip.ShowTip(text, Cursor.Position);
        }

        void HideBoardTip()
        {
            if (boardTip != null && boardTip.Visible) boardTip.Hide();
            boardTipKey = "";
        }

        // 滚动/点击/移窗/失焦收提示后，700ms 内不许重弹：
        // 否则滚动会让同一行再发 MouseMove，提示马上又冒出来
        void SuppressBoardTip()
        {
            HideBoardTip();
            tipSuppressUntil = DateTime.Now.AddMilliseconds(700);
        }

        // 欢迎页三种口径：真没有工作区 → 首次引导；都归档了 → 去侧栏找回；有但打不开 → 说明 + 重试
        void FillWelcome()
        {
            if (welcomeTitle == null) return;
            int visible = 0;
            foreach (Workspace w in workspaces) if (!w.Hidden) visible++;
            if (workspaces.Count == 0)
            {
                welcomeTitle.Text = "第一次用，三步就够";
                welcomeSub.Text = Brand.Tagline;
                welcomeSteps.Text = "1　选一个空文件夹当工作区 —— 这就是你这摊活的窝。\r\n\r\n" +
                                    "2　在里面建一个任务：一件事一个。\r\n\r\n" +
                                    "3　点「选一个 AI 当主管」，再点「叫主管」，把复制到的那段话粘给它。\r\n" +
                                    "　　然后它会一张一张往下派活，落在右边看板上：干到哪一步、东西在哪，都写着。";
                welcomeGo.Text = "建第一个工作区";
                welcomeGoHint.Text = "也可以点左下角这个按钮开始；建好后左边会出现工作区。";
                return;
            }

            if (visible == 0)
            {
                // 防御分支：正常 UI 不允许归档最后一个可见工作区，只有手改配置才会到这儿
                welcomeTitle.Text = "工作区都归档了";
                welcomeSub.Text = workspaces.Count + " 个已归档 · 配置没动";
                welcomeSteps.Text = "归档只是收起，东西都还在。\r\n\r\n" +
                                    "在左侧展开「已归档」，点一个就能重新打开；\r\n" +
                                    "也可以点下面的按钮新建一个工作区。";
                welcomeGo.Text = "新建工作区";
                welcomeGoHint.Text = "归档的工作区不会丢，随时能从左侧找回来。";
                return;
            }

            welcomeTitle.Text = "工作区暂时打不开";
            welcomeSub.Text = "已保留 " + visible + " 个工作区 · 配置没动";
            welcomeSteps.Text = "左侧的工作区还在，只是这一会儿读不到。常见原因：\r\n\r\n" +
                                "1　工作区所在的盘没连上：共享盘掉线、U 盘休眠、移动硬盘没插。\r\n\r\n" +
                                "2　文件夹被占用，或权限被改过。\r\n\r\n" +
                                "盘或权限恢复后，点下面的「重试打开」；也可以点左下角新建工作区。";
            welcomeGo.Text = "重试打开";
            welcomeGoHint.Text = "配置都保留着；恢复后点侧栏里的工作区也能打开。";
        }

        // force=true：连 Scanner 缓存一起作废（「重新检测」）
        void RefreshNow(bool force, bool notice)
        {
            scanEpoch++;   // 丢弃正在跑的后台快照
            if (force) Scanner.InvalidateScanCache();
            // 工作区/任务/AI 状态扫描全部在后台快照里做，UI 线程不碰盘
            StartBackgroundScan(force);
            if (notice) SetStatusNotice("正在刷新…");
        }

        // 路径只留最后两段，全文放悬浮提示
        static string ShortPath(string p)
        {
            if (string.IsNullOrEmpty(p)) return "";
            if (p.Length <= 26) return p;
            try
            {
                string last = Path.GetFileName(p.TrimEnd(Path.DirectorySeparatorChar));
                string parent = Path.GetFileName(Path.GetDirectoryName(p.TrimEnd(Path.DirectorySeparatorChar)));
                if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(last))
                    return "…\\" + parent + "\\" + last;
            }
            catch { }
            return "…" + p.Substring(p.Length - 22);
        }

        // 时间显示成 11-11 22:30，别把年份塞进表格
        static string ShortTime(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Trim();
            int sp = s.IndexOf(' ');
            if (sp > 0 && sp + 1 < s.Length && s.Length >= sp + 6)
            {
                string date = s.Substring(0, sp);
                string time = s.Substring(sp + 1);
                if (date.Length >= 5) date = date.Substring(date.Length - 5);
                if (time.Length > 5) time = time.Substring(0, 5);
                return date + " " + time;
            }
            return s;
        }

        void FillBoard()
        {
            if (board == null) return;
            HideBoardTip();
            // 重建全部行时保住滚动位置和选中行，避免每 5 秒跳回顶部（外部复评 127 的 P3）
            int topIndex = -1;
            string selKey = "";
            try { if (board.TopItem != null) topIndex = board.TopItem.Index; } catch { }
            if (board.SelectedItems.Count > 0)
            {
                Ticket st = board.SelectedItems[0].Tag as Ticket;
                if (st != null) selKey = st.Id + "|" + st.Code;
            }
            board.BeginUpdate();
            board.Items.Clear();
            List<Ticket> shown = new List<Ticket>();
            foreach (Ticket t in tickets) if (BoardMatch(t)) shown.Add(t);
            foreach (Ticket t in shown)
            {
                ListViewItem it = new ListViewItem(
                    t.BadName ? t.Id + " ⚠名" : (t.Duplicate ? t.Id + " ⚠" : t.Id));
                it.SubItems.Add(Desk.CellOr(t.Sender));
                it.SubItems.Add(Desk.WhoCell(t));
                it.SubItems.Add(t.What);
                it.SubItems.Add(ShortPath(t.Where));
                it.SubItems.Add(ShortTime(t.Created));
                it.SubItems.Add(t.Modified);
                it.SubItems.Add(t.Status + (t.Stuck ? " · 疑卡" : ""));
                it.Tag = t;
                it.ToolTipText = (string.IsNullOrEmpty(t.What) ? "（没写要什么）" : t.What) +
                                 (t.Where.Length > 0 ? "\n" + t.Where : "") +
                                 "\n派单人：" + Desk.CellOr(t.Sender) + "　接单人：" + Desk.WhoCell(t) +
                                 "\n状态：" + t.Status +
                                 (t.SaidStatus.Length > 0 && !t.SaidStatus.Equals(t.Status, StringComparison.OrdinalIgnoreCase)
                                     ? "（AI 自称：" + t.SaidStatus + "）" : "") +
                                 (t.Status == "执行中" && t.Stuck ? "（领单超过 24 小时没回）" : "") +
                                 (t.BadName ? "（文件名不合规：编号认不出，已按异常显示）" : "") +
                                 (t.Duplicate ? "（撞号：同一编号在两个格子，或同一侧有两张同号的单）" : "");
                board.Items.Add(it);
            }
            board.EndUpdate();
            if (topIndex >= 0 && topIndex < board.Items.Count)
            {
                try { board.TopItem = board.Items[topIndex]; } catch { }
            }
            if (selKey.Length > 0)
            {
                foreach (ListViewItem it in board.Items)
                {
                    Ticket tk = it.Tag as Ticket;
                    if (tk != null && (tk.Id + "|" + tk.Code) == selKey)
                    {
                        it.Selected = true;
                        it.Focused = true;
                        break;
                    }
                }
            }
            FitColumns();
            Control eh = pageTask.Controls["emptyHint"];
            bool hasRows = shown.Count > 0;
            bool filtered = boardFilter != "全部" || (boardSearch != null && boardSearch.Text.Trim().Length > 0);
            if (boardClear != null) boardClear.Enabled = filtered;
            board.Visible = hasRows;
            if (eh != null)
            {
                Label hint = eh as Label;
                if (hint != null)
                {
                    if (!filtered)
                    {
                        hint.Text = "这个任务还没有工单。\r\n工单＝一件活，写在 .md 里；点「叫主管」，把口令粘给选定的 AI，再告诉它要做什么。";
                    }
                    else
                    {
                        string empty;
                        if (boardFilter == "待转告") empty = "没有待转告的工单。";
                        else if (boardFilter == "进行中") empty = "没有进行中的工单。";
                        else if (boardFilter == "要看一下") empty = "没有要看一下的工单。";
                        else empty = "没有符合搜索的工单。";
                        hint.Text = empty + "\r\n点「全部」或按 Esc 清除筛选。";
                    }
                }
                eh.Visible = !hasRows;
                if (!hasRows) eh.BringToFront();
            }
            int todo = 0, running = 0, finished = 0, submitted = 0, handled = 0, addrBad = 0, dupBad = 0, nameBad = 0, emptyBad = 0;
            foreach (Ticket t in (filtered ? shown : tickets))
            {
                if (t.Status == "待执行") todo++;
                else if (t.Status == "执行中") running++;
                else if (t.Status == "已完成") finished++;
                else if (t.Status == "已提交") submitted++;
                else if (t.Status == "已处理") handled++;
                else if (t.Status == "撞号") dupBad++;
                else if (t.Status == "文件名异常") nameBad++;
                else if (t.Status == "产物为空") emptyBad++;
                else addrBad++;
            }
            string sum = filtered
                ? "筛出 " + shown.Count + " 个 / 共 " + tickets.Count + " 个工单"
                : "共 " + tickets.Count + " 个工单";
            if (todo > 0) sum += " · " + todo + " 个待执行";
            if (running > 0) sum += " · " + running + " 个执行中";
            if (finished > 0) sum += " · " + finished + " 个已完成";
            if (submitted > 0) sum += " · " + submitted + " 个已提交";
            if (handled > 0) sum += " · " + handled + " 个已处理";

            if (addrBad > 0) sum += " · " + addrBad + " 个地址有问题";
            if (emptyBad > 0) sum += " · " + emptyBad + " 个产物为空";
            if (nameBad > 0) sum += " · " + nameBad + " 个文件名异常";
            if (dupBad > 0) sum += " · " + dupBad + " 个撞号";
            if (lblCount != null) lblCount.Text = sum;
            // 角标按全量算，不跟着筛选缩水
            int done = 0;
            foreach (Ticket t in tickets)
                if (t.Status == "已完成" || t.Status == "已提交" || t.Status == "已处理") done++;

            // 新交了活：角标 +1，窗口没开着就弹气泡、响一声
            if (lastDone >= 0 && done > lastDone && ball != null)
            {
                int delta = done - lastDone;
                ball.Unread += delta;
                ball.Invalidate();
                Program.Log("交了 " + delta + " 件 → 角标变成 " + ball.Unread);

                string who = "";
                if (task != null)
                {
                    Desk.Snapshot sn = snapshot;
                    if (sn != null && sn.Supervisors != null) sn.Supervisors.TryGetValue(task.Path, out who);
                    else who = Desk.Supervisor(task.Path);
                    if (who == null) who = "";
                }
                string whoName = who.Length > 0 ? Scanner.DisplayName(who) : "主管";
                FlashBubble((task != null ? task.Name : Brand.Name),
                    whoName + " 刚刚处理完 " + delta + " 个工单");
            }
            lastDone = done;
            RefreshBoardTitle();

            // 刷新完把常驻进度续上
            RefreshBubble();
        }

        // 看板筛选：页签管状态，搜索框管内容；两者同时生效
        bool BoardMatch(Ticket t)
        {
            if (boardFilter == "进行中" && t.Status != "待执行" && t.Status != "执行中") return false;
            if (boardFilter == "要看一下" && !IsUnreadable(t)) return false;
            if (boardFilter == "待转告" && t.Status != "已完成") return false;

            string q = boardSearch == null ? "" : boardSearch.Text.Trim();
            if (q.Length == 0) return true;
            return Has(t.Id, q) || Has(t.Sender, q) || Has(Desk.WhoCell(t), q) || Has(t.What, q) ||
                   Has(t.Where, q) || Has(t.Status, q) || Has(t.Created, q) || Has(t.Modified, q);
        }

        static bool Has(string s, string q)
        {
            return !string.IsNullOrEmpty(s) && s.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        void FitColumns()
        {
            if (board == null || board.Columns.Count < 8) return;
            int boardW = board.ClientSize.Width;
            // 窄窗时 ListView 可能比可见内容宽，按窗口实际可用宽度压缩列，避免最后几列被裁掉
            // 左边被占掉的是两块：侧栏 + 分隔条。以前只减了侧栏，那 10px 一直没算，
            // 窗口窄的时候「状态」这一列会被切掉一截。
            int chromeW = (side != null ? side.Width : 0) + (sideSplit != null ? sideSplit.Width : 0);
            int formAvail = ClientSize.Width - chromeW - Dpi.Px(68);
            if (formAvail > 0 && formAvail < boardW) boardW = formAvail;
            int total = boardW - Dpi.Px(36) - SystemInformation.VerticalScrollBarWidth;
            if (total < Dpi.Px(360)) return;

            // 八列：编号 / 派单人 / 接单人 / 工单标题 / 产物位置 / 创建 / 修改 / 状态
            int[] ideal = new int[]
            {
                Dpi.Px(160), Dpi.Px(76), Dpi.Px(76), Dpi.Px(180),
                Dpi.Px(180), Dpi.Px(88), Dpi.Px(88), Dpi.Px(76)
            };
            int[] arr = new int[8];
            int sum = 0;
            foreach (int v in ideal) sum += v;

            if (sum <= total)
            {
                Array.Copy(ideal, arr, 8);
                arr[4] += total - sum;               // 多的宽度给「产物位置」
            }
            else
            {
                // 装不下：只压标题和产物位置，其余保底
                int fixedW = 0;
                for (int i = 0; i < 8; i++) if (i != 3 && i != 4) fixedW += ideal[i];
                int flexTotal = Math.Max(1, ideal[3] + ideal[4]);
                int avail = Math.Max(Dpi.Px(120), total - fixedW);
                for (int i = 0; i < 8; i++)
                {
                    if (i != 3 && i != 4) { arr[i] = ideal[i]; continue; }
                    arr[i] = Math.Max(Dpi.Px(60), (int)((long)ideal[i] * avail / flexTotal));
                }
                int over = 0;
                foreach (int v in arr) over += v;
                while (over > total)
                {
                    int big = arr[4] >= arr[3] ? 4 : 3;
                    if (arr[big] <= Dpi.Px(60)) big = 3;
                    if (arr[big] <= Dpi.Px(60)) break;
                    arr[big] -= Dpi.Px(8);
                    over -= Dpi.Px(8);
                }
            }

            for (int i = 0; i < arr.Length; i++) board.Columns[i].Width = arr[i];
            if (header != null) { header.Widths = arr; header.Invalidate(); }
        }

        // AI 行唯一数据源：扫盘结果 + 磁盘格子，合并、去重、忽略、排序都在这里做一次
        List<AgentView> VisibleAgents(Task task)
        {
            Dictionary<string, AgentView> map = new Dictionary<string, AgentView>(StringComparer.OrdinalIgnoreCase);
            Desk.Snapshot snap = snapshot;
            List<Scanner.Found> found = (snap != null && snap.Agents != null) ? snap.Agents : Scanner.ScanCached();
            foreach (Scanner.Found f in found)
            {
                string cc = Scanner.Canonical(f.Code);
                bool inst = f.Installed || f.InstallPath.Length > 0;
                AgentView v;
                if (map.TryGetValue(cc, out v))
                {
                    v.Running = v.Running || f.Running;
                    v.Installed = v.Installed || inst;
                    if (Scanner.Adapted(f.Code) || string.IsNullOrEmpty(v.Name))
                        v.Name = Scanner.DisplayName(cc);
                }
                else
                {
                    v = new AgentView();
                    v.Code = cc;
                    v.Name = Scanner.DisplayName(f.Code);
                    v.Running = f.Running;
                    v.Installed = inst;
                    map[cc] = v;
                }
            }

            if (task != null)
            {
                List<string> cells = null;
                if (snap != null && snap.CellsByTask != null) snap.CellsByTask.TryGetValue(task.Path, out cells);
                if (cells == null) cells = Desk.Cells(task.Path, task.Legacy);   // 交互路径兜底
                foreach (string code in cells)
                {
                    string cc = Scanner.Canonical(code);
                    AgentView v;
                    if (!map.TryGetValue(cc, out v))
                    {
                        v = new AgentView();
                        v.Code = cc;
                        v.Name = Scanner.DisplayName(code);
                        map[cc] = v;
                    }
                    v.HasCell = true;
                    v.Installed = true;
                }
            }

            string father = "";
            if (task != null)
            {
                if (snap != null && snap.Supervisors != null) snap.Supervisors.TryGetValue(task.Path, out father);
                else father = Desk.Supervisor(task.Path);
                father = Scanner.Canonical(father ?? "");
            }
            List<string> hidden = (snap != null && snap.HiddenAi != null) ? snap.HiddenAi : Cfg.HiddenAi();
            List<AgentView> list = new List<AgentView>();
            foreach (AgentView v in map.Values)
            {
                if (hidden.Contains(Scanner.Norm(v.Code)) &&
                    Scanner.Norm(v.Code) != Scanner.Norm(father)) continue;
                v.IsFather = Scanner.Norm(v.Code) == Scanner.Norm(father);
                list.Add(v);
            }
            list.Sort(delegate (AgentView a, AgentView b)
            {
                if (a.IsFather != b.IsFather) return a.IsFather ? -1 : 1;
                if (a.Running != b.Running) return a.Running ? -1 : 1;
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }

        void FillCards()
        {
            if (cardsHost == null) return;
            // 旧卡片连同子控件一起 Dispose，避免每轮刷新攒句柄（外部复评 127 的 P3）
            while (cardsHost.Controls.Count > 0)
            {
                Control old = cardsHost.Controls[0];
                cardsHost.Controls.RemoveAt(0);
                old.Dispose();
            }

            List<AgentView> agents = VisibleAgents(task);
            int running = 0;
            int perRow = 4;
            int gap = Dpi.Px(10);
            lastCardsW = aiHost != null ? aiHost.Width : cardsHost.Width;
            int hiddenCount = (snapshot != null && snapshot.HiddenAi != null ? snapshot.HiddenAi : Cfg.HiddenAi()).Count;
            if (btnHidden != null)
            {
                btnHidden.Text = hiddenCount > 0 ? "已忽略 " + hiddenCount + " 个" : "";
                btnHidden.Visible = hiddenCount > 0;
                int hostW = aiHost != null ? aiHost.Width : cardsHost.Width;
                btnHidden.Location = new Point(Math.Max(Dpi.Px(2), hostW - btnHidden.Width - Dpi.Px(2)), Dpi.Px(3));
                btnHidden.BringToFront();
            }
            foreach (AgentView a in agents) if (a.Running) running++;

            if (!aiOpen)
            {
                cardsHost.Height = 0;
                if (grid != null && grid.RowStyles.Count > 2)
                {
                    int closed = Dpi.Px(38);   // 按钮高 30 + 上留白，矮了会切底边
                    if ((int)grid.RowStyles[2].Height != closed)
                    {
                        grid.RowStyles[2] = new RowStyle(SizeType.Absolute, closed);
                        grid.PerformLayout();
                    }
                }
                if (lblAiCount != null)
                    lblAiCount.Text = agents.Count == 0 ? "还没有检测到 AI Agent" : Summarize(agents, running);
                return;
            }

            int avail = cardsHost.Width > 0 ? cardsHost.Width : Dpi.Px(800);
            // 窄了就少放几列，别硬塞
            perRow = avail >= Dpi.Px(860) ? 4 : (avail >= Dpi.Px(640) ? 3 : 2);
            int w = Math.Max(Dpi.Px(150), (avail - gap * (perRow - 1)) / perRow);
            int x = 0, y = 0, i = 0;

            foreach (AgentView a in agents)
            {
                AiCard c = new AiCard();
                c.RightClick = delegate (string picked) { AiCardMenu(picked); };
                c.Code = a.Code;
                c.Display = a.Name;
                c.Running = a.Running;
                c.Installed = !a.Running && a.Installed;
                c.IsFather = a.IsFather;
                c.Size = new Size(w, Dpi.Px(40));
                c.Location = new Point(x, y);
                cardsHost.Controls.Add(c);
                x += w + gap;
                i++;
                if (i % perRow == 0) { x = 0; y += Dpi.Px(46); }
            }

            int rows = Math.Max(1, (agents.Count + perRow - 1) / perRow);
            // 卡片区和行高用同一个上限，别一个封顶一个不封顶（多出来的行会被裁掉）
            int rowsH = rows * Dpi.Px(46);
            int cap = Math.Min(Dpi.Px(240), rowsH);
            cardsHost.Height = cap;
            if (grid != null && grid.RowStyles.Count > 2)
            {
                int want = Dpi.Px(38) + cap + Dpi.Px(6);
                if ((int)grid.RowStyles[2].Height != want) { grid.RowStyles[2] = new RowStyle(SizeType.Absolute, want); grid.PerformLayout(); }
            }
            if (lblAiCount != null)
                lblAiCount.Text = agents.Count == 0
                    ? "还没有检测到 AI Agent —— 先把常用的打开，再点「重新检测」"
                    : "检测到 " + agents.Count + " 个 AI Agent，" + running + " 个正在运行";
        }

        // 收起时那一行：谁在跑，一眼看完
        static string Summarize(List<AgentView> agents, int running)
        {
            List<string> names = new List<string>();
            foreach (AgentView a in agents)
            {
                if (!a.Running) continue;
                names.Add(a.Name);
            }
            if (names.Count == 0) return "检测到 " + agents.Count + " 个 AI Agent，现在都没有运行（点展开能看全）";
            return "正在运行：" + string.Join(" · ", names.ToArray()) + "　（" + running + "/" + agents.Count + "）";
        }

        void RefreshFatherCard()
        {
            bool onTask = task != null;
            if (!onTask && lblFather != null) { lblFather.Text = ""; lblProgress.Text = ""; }
            if (btnCall != null) { btnCall.Visible = onTask; LayoutCard(); }
            if (btnSwap != null) btnSwap.Visible = onTask;
            if (!onTask)
            {
                if (lblFather != null) lblFather.Text = "";
                if (lblProgress != null) lblProgress.Text = Brand.Slogan;
                return;
            }

            string father = "";
            Desk.Snapshot snCard = snapshot;
            if (snCard != null && snCard.Supervisors != null) snCard.Supervisors.TryGetValue(task.Path, out father);
            else father = Desk.Supervisor(task.Path);
            if (father == null) father = "";
            if (father.Length == 0)
            {
                // 没主管就别摆字，只留一个按钮，省得文字和按钮打架
                lblFather.Text = "";
                lblProgress.Text = "";
                btnCall.Visible = false;
                LayoutCard();
                btnSwap.Text = "选一个 AI 当主管";
                btnSwap.Width = Dpi.Px(150);
                LayoutCard();
                return;
            }

            lblFather.Text = "主管：" + Scanner.DisplayName(father);
            btnCall.Visible = true;
            btnSwap.Text = "换主管";
            btnSwap.Width = Dpi.Px(96);
            LayoutCard();

            int pending = 0, done = 0, abnormal = 0;
            foreach (Ticket t in tickets)
            {
                if (t.Status == "待执行" || t.Status == "执行中") pending++;
                else if (t.Status == "已完成" || t.Status == "已提交" || t.Status == "已处理") done++;
                else abnormal++;
            }
            if (tickets.Count == 0) lblProgress.Text = "还没有工单";
            else if (pending > 0)
                lblProgress.Text = pending + " 个在跑" +
                    (done > 0 ? " · " + done + " 个已回" : "") +
                    (abnormal > 0 ? " · " + abnormal + " 个异常" : "");
            else if (abnormal > 0)
                lblProgress.Text = abnormal + " 个异常单" +
                    (done > 0 ? " · " + done + " 个已回" : "") + "，先看看看板";
            else lblProgress.Text = "都回来了";
        }
    }
}
