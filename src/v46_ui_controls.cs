// 严父 DRAF · 自绘基础控件与列表（SoftButton / AiCard / SideBar / BoardList）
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
    enum SoftKind { Primary, Secondary, Ghost }

    class SoftButton : Control
    {
        public SoftKind Kind = SoftKind.Secondary;
        bool hover, down;

        public SoftButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            BackColor = Theme.Bg;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);

            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fill, border, fore;
            if (!Enabled) { fill = Theme.Hover; border = Theme.Line; fore = Theme.Muted; }
            else if (Kind == SoftKind.Primary)
            {
                fill = down ? Color.FromArgb(38, 96, 214) : (hover ? Color.FromArgb(62, 126, 245) : Theme.Accent);
                border = fill; fore = Color.White;
            }
            else if (Kind == SoftKind.Ghost)
            {
                fill = hover ? Theme.Hover : Theme.Bg; border = Theme.Bg; fore = Theme.Sub;
            }
            else
            {
                fill = hover ? Theme.Hover : Theme.White;
                border = hover ? Color.FromArgb(200, 208, 224) : Theme.Line;
                fore = Theme.Ink;
            }

            Theme.Fill(g, r, Dpi.Px(8), fill);
            if (Kind != SoftKind.Ghost) Theme.Stroke(g, r, Dpi.Px(8), border, 1f);
            TextRenderer.DrawText(g, Text, Font, r, fore,
                TextFormatFlags.HorizontalCenter
                | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }

    // ---------------- 头像 ----------------

    class LogoMark : Control
    {
        public bool Meme;
        public LogoMark()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.White;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.White);

            Rectangle r = new Rectangle(0, 0, Width, Height);
            Image img = Meme ? Brand.Meme : Brand.Avatar;
            if (img != null)
            {
                using (GraphicsPath p = Theme.Round(r, Math.Max(Dpi.Px(6), Width / 4)))
                {
                    // g.Clip 的 getter 会新分配一个原生 Region，赋回旧值不会释放它（GDI 句柄泄漏）
                    GraphicsState st = g.Save();
                    try
                    {
                        g.SetClip(p);
                        g.DrawImage(img, r);
                    }
                    finally { g.Restore(st); }
                }
                return;
            }
            Theme.Fill(g, r, Math.Max(Dpi.Px(6), Width / 4), Theme.AccentSoft);
            TextRenderer.DrawText(g, "严", Theme.FName, r, Theme.Accent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    // ---------------- AI 卡片 ----------------

    class AiCard : Control
    {
        public string Code = "";
        public string Display = "";
        public bool Running;
        public bool Installed;
        public bool IsFather;
        public Action<string> RightClick;   // 右键：参数是代号
        bool hover;

        public AiCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Right && RightClick != null) RightClick(Code);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);

            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color border = IsFather ? Theme.GoldLine : (hover ? Color.FromArgb(168, 195, 255) : Theme.Line);
            Theme.Fill(g, r, Dpi.Px(10), hover ? Color.FromArgb(249, 251, 255) : Theme.White);
            Theme.Stroke(g, r, Dpi.Px(10), border, IsFather ? 1.4f : 1f);

            Color dot = Running ? Theme.Success : (Installed ? Color.FromArgb(160, 165, 175) : Color.FromArgb(205, 208, 214));
            int dy = Height / 2 - Dpi.Px(3);
            using (SolidBrush b = new SolidBrush(dot)) g.FillEllipse(b, Dpi.Px(14), dy, Dpi.Px(6), Dpi.Px(6));

            string state = Running ? "运行中" : (Installed ? "已关闭" : "未安装");
            int tw = Theme.TextWidth(g, state, Theme.FSmall) + Dpi.Px(4);
            int tx = Width - Dpi.Px(14) - tw - (IsFather ? Dpi.Px(46) : 0);

            // 名字必须让出「开着 / 装了」那一段，否则会叠在一起
            int nameW = tx - Dpi.Px(30) - Dpi.Px(10);
            TextRenderer.DrawText(g, Display, Theme.FName,
                new Rectangle(Dpi.Px(30), 0, Math.Max(Dpi.Px(16), nameW), Height), Theme.Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, state, Theme.FSmall,
                new Rectangle(tx, 0, tw, Height),
                Running ? Theme.Success : Theme.Muted,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            if (IsFather)
            {
                int bw = Dpi.Px(40);
                Theme.Pill(g, new Rectangle(Width - Dpi.Px(14) - bw, Height / 2 - Dpi.Px(9), bw, Dpi.Px(18)),
                    "主管", Theme.GoldSoft, Theme.Gold, Theme.FTiny);
            }
        }
    }

    // ---------------- 侧栏 ----------------

    enum SideKind { NewTask, NewWorkspace, Group, Task, ArchiveHead, Archived, ArchiveTaskHead, Foot }

    class SideRow
    {
        public SideKind Kind;
        public Rectangle Rect;
        public Workspace Ws;
        public Task Task;
        public string Text = "";
        public string Sub = "";
        public string Path = "";
        public bool PathExists;    // 归档行：存在性在建行时算好，别在 OnPaint 里碰盘
        public int Count;          // 下面有几个任务
    }

    class SideBar : Control
    {
        public List<SideRow> Rows = new List<SideRow>();
        public HashSet<string> Collapsed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public string CurrentTask = "";
        public string CurrentWs = "";
        public bool ArchiveOpen;

        // 归档工作区行在不在：用后台快照的结论，UI 线程不碰盘
        public Dictionary<string, bool> PathExistsMap =
            new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        // 上次 Reload 画出去的归档任务数；快照只在这个数变了时才重建侧栏
        public int ArchivedCountShown = -1;

        public Action<Workspace> NewTask;
        public Action NewWorkspace;
        public Action<Workspace> SwitchWs;
        public Action<Task> SwitchTask;
        public Action<Workspace> WsMenu;
        public Action<Task> TaskMenu;
        public Action<string> Unshut;
        public Action Settings;
        public Action ShowArchivedTasks;
        public Action ToggleGroup;

        int hover = -1;
        int width;
        int scroll;          // 内容上移多少（滚轮）
        int contentH;        // 内容总高，算滚动范围用
        // 「设置」挪过、但还没画出去。拖窗口期间的定时器靠它决定要不要刷 ——
        // 不能只看「这一下有没有挪」，因为 OnResize 往往先把矩形挪好了，定时器再问就晚了。
        public bool FootDirty;

        // 「设置」那条带子：40 = 32 的行高 + 8 的下边距；滚轮一格 64。
        // 这三个数以前散在五处写死（Height - Px(40) 出现 5 次），改一处忘一处，收成常量。
        const int FootH = 40;
        const int FootRowH = 32;
        const int WheelStep = 64;

        // 「设置」顶边的 Y；可滚区的下界也用它，两处永远一致
        int FootY() { return Height - Dpi.Px(FootH); }

        public SideBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Side;
            width = Dpi.Px(232);
        }

        // 重建行；排版也在这一步算
        // 打开某个任务时，把它所在的工作区展开
        public void ExpandFor(string taskPath)
        {
            if (string.IsNullOrEmpty(taskPath)) return;
            foreach (SideRow r in Rows)
            {
                if (r.Kind != SideKind.Group || r.Ws == null) continue;
                if (taskPath.StartsWith(r.Ws.Path, StringComparison.OrdinalIgnoreCase))
                {
                    if (Collapsed.Contains(r.Ws.Path))
                    {
                        Collapsed.Remove(r.Ws.Path);
                        Invalidate();
                    }
                    return;
                }
            }
        }
        // snap != null：走后台快照（ApplySnapshot 路径），UI 线程不枚举盘、不读 state.md；
        // snap == null：用户动作后的即时重建，允许同步读盘（要立刻看到刚建/刚改的任务）
        public void Reload(List<Workspace> list, Desk.Snapshot snap = null)
        {
            Rows = new List<SideRow>();
            int pad = Dpi.Px(10);
            int w = Width > 0 ? Width : width;
            int y = Dpi.Px(12);
            int rowH = Dpi.Px(32);

            SideRow nt = new SideRow();
            nt.Kind = SideKind.NewTask;
            nt.Rect = new Rectangle(pad, y, w - pad * 2, Dpi.Px(34));
            nt.Text = "＋ 新建任务";
            Rows.Add(nt);
            y += Dpi.Px(34) + Dpi.Px(12);

            int visible = 0;
            foreach (Workspace ws in list) if (!ws.Hidden) visible++;

            if (visible == 0)
            {
                SideRow empty = new SideRow();
                empty.Kind = SideKind.Group;
                empty.Rect = new Rectangle(pad, y, w - pad * 2, rowH);
                empty.Text = "（还没有工作区）";
                Rows.Add(empty);
                y += rowH;
            }

            foreach (Workspace ws in list)
            {
                if (ws.Hidden) continue;
                List<Task> tasks;
                if (snap != null)
                {
                    // 快照里已经按工作区分好任务，UI 线程不再 Desk.Tasks/Cells/Supervisor
                    tasks = new List<Task>();
                    foreach (Desk.SnapshotTask st in snap.Tasks)
                    {
                        if (!string.Equals(st.WorkspacePath, ws.Path, StringComparison.OrdinalIgnoreCase)) continue;
                        Task t = new Task();
                        t.Path = st.TaskPath;
                        t.Name = st.TaskName;
                        t.Owner = ws;
                        t.Legacy = st.Legacy;
                        tasks.Add(t);
                    }
                }
                else
                {
                    // 快照说这个目录已经不在了（盘掉线/被删）：别再枚举，死盘上这一下能卡十几秒
                    bool there;
                    bool known = PathExistsMap.TryGetValue(ws.Path, out there);
                    tasks = known && !there ? new List<Task>() : Desk.Tasks(ws.Path, ws);
                }

                SideRow g = new SideRow();
                g.Kind = SideKind.Group;
                g.Rect = new Rectangle(pad, y, w - pad * 2, rowH);
                g.Ws = ws;
                g.Text = ws.Name;
                g.Count = tasks.Count;
                g.Sub = tasks.Count + " 个任务";
                Rows.Add(g);
                y += rowH + Dpi.Px(2);

                if (!Collapsed.Contains(ws.Path))
                {
                    foreach (Task t in tasks)
                    {
                        SideRow r = new SideRow();
                        r.Kind = SideKind.Task;
                        r.Rect = new Rectangle(pad + Dpi.Px(12), y, w - pad * 2 - Dpi.Px(12), rowH);
                        r.Task = t;
                        r.Ws = ws;
                        r.Text = t.Name;
                        string sup = null;
                        if (snap != null) snap.Supervisors.TryGetValue(t.Path, out sup);
                        else sup = Desk.Supervisor(t.Path);
                        r.Sub = Scanner.DisplayName(sup ?? "");
                        Rows.Add(r);
                        y += rowH + Dpi.Px(1);
                    }
                }
            }

            y += Dpi.Px(8);
            SideRow nw = new SideRow();
            nw.Kind = SideKind.NewWorkspace;
            nw.Rect = new Rectangle(pad, y, w - pad * 2, rowH);
            nw.Text = "＋ 新建工作区";
            Rows.Add(nw);
            y += rowH + Dpi.Px(10);

            List<Workspace> hidden = new List<Workspace>();
            foreach (Workspace ws in list) if (ws.Hidden) hidden.Add(ws);
            if (hidden.Count > 0)
            {
                SideRow h = new SideRow();
                h.Kind = SideKind.ArchiveHead;
                h.Rect = new Rectangle(pad, y, w - pad * 2, Dpi.Px(28));
                h.Text = (ArchiveOpen ? "▾  " : "▸  ") + "已归档 " + hidden.Count;
                h.Count = hidden.Count;
                Rows.Add(h);
                y += Dpi.Px(28);

                if (ArchiveOpen)
                {
                    foreach (Workspace ws in hidden)
                    {
                        SideRow r = new SideRow();
                        r.Kind = SideKind.Archived;
                        r.Rect = new Rectangle(pad + Dpi.Px(10), y, w - pad * 2 - Dpi.Px(10), Dpi.Px(28));
                        r.Ws = ws;
                        r.Text = "↩  " + ws.Name;
                        r.Path = ws.Path;
                        // 存在性看快照；还没收到快照就先当在（点进去失败会提示，不在建行时卡盘）
                        bool known;
                        r.PathExists = !PathExistsMap.TryGetValue(ws.Path, out known) || known;
                        Rows.Add(r);
                        y += Dpi.Px(28);
                    }
                }
            }

            // 归档任务数走内存缓存（后台快照校正、用户动作 ±1），这里不枚举归档目录
            int archivedTasks = Desk.ArchivedTaskCountSum(list);
            ArchivedCountShown = archivedTasks;
            if (archivedTasks > 0)
            {
                SideRow t = new SideRow();
                t.Kind = SideKind.ArchiveTaskHead;
                t.Rect = new Rectangle(pad, y, w - pad * 2, Dpi.Px(28));
                t.Text = "已归档任务 " + archivedTasks;
                t.Count = archivedTasks;
                Rows.Add(t);
            }

            int footY = FootY();
            // 设置固定在整窗左下角，不跟着滚
            SideRow foot = new SideRow();
            foot.Kind = SideKind.Foot;
            foot.Rect = new Rectangle(pad, footY, w - pad * 2, Dpi.Px(FootRowH));
            foot.Text = "设置";
            Rows.Add(foot);

            UpdateContentH(footY);
            ClampScroll();
            Invalidate();
        }

        // 只按当前宽度重算行的横向尺寸，不枚举目录、不读 state
        // 拖动分隔条时每像素调这个，行和右侧「N 个任务 / ⋯」跟着走；松手再 Reload 整刷
        public void ResizeRows()
        {
            int pad = Dpi.Px(10);
            int w = Width;
            foreach (SideRow r in Rows)
            {
                int left = pad;
                if (r.Kind == SideKind.Task) left = pad + Dpi.Px(12);
                else if (r.Kind == SideKind.Archived) left = pad + Dpi.Px(10);
                int width = Math.Max(Dpi.Px(20), w - pad - left);
                r.Rect = new Rectangle(left, r.Rect.Top, width, r.Rect.Height);
            }
            Invalidate();
        }

        // 窗口高度变了：只挪「设置」行、重算滚动范围；不枚举目录、不重建 Rows
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            RelayoutFoot();
        }

        // 给外面（拖窗口期间的兜底定时器）一个统一入口：返回「这一下有没有真挪」
        public bool SyncFoot()
        {
            return RelayoutFoot();
        }

        // 「设置」钉在左下角；能滚的只有它上面那块
        bool RelayoutFoot()
        {
            if (Rows == null || Rows.Count == 0) return false;
            SideRow foot = null;
            for (int i = Rows.Count - 1; i >= 0; i--)
                if (Rows[i].Kind == SideKind.Foot) { foot = Rows[i]; break; }
            if (foot == null) return false;

            int footY = FootY();
            if (foot.Rect.Y == footY) return false;   // 高度没真变就不干活，别刷屏
            foot.Rect = new Rectangle(foot.Rect.X, footY, foot.Rect.Width, Dpi.Px(FootRowH));
            UpdateContentH(footY);
            ClampScroll();
            // 只标脏，不当场画：这里还跑在 WM_SIZE 里面，画完系统会接着把旧窗口内容 blit 回来，
            // 把刚画的那块盖掉一半 —— 留下来的就是「设置」在旧位置的那条残影。
            // 真正的绘制交给拖窗口期间那个 15ms 定时器（WM_TIMER，在 SetWindowPos 之外跑），
            // 以及平时正常排队的 WM_PAINT。
            Invalidate();
            FootDirty = true;
            return true;
        }
        // 内容真高（不含「设置」那一行）
        int ContentBottom()
        {
            int bottom = Dpi.Px(12);
            foreach (SideRow r in Rows)
                if (r.Kind != SideKind.Foot && r.Rect.Bottom > bottom) bottom = r.Rect.Bottom;
            return bottom;
        }

        // 内容短就按可滚区算，别凭空多出一条滚动条
        void UpdateContentH(int footY)
        {
            int view = footY - Dpi.Px(8);
            int real = ContentBottom() + Dpi.Px(8);
            contentH = real > view ? real : view;
        }

        void ClampScroll()
        {
            int viewH = FootY();                       // 可滚区到「设置」上边为止
            int max = Math.Max(0, contentH - viewH);
            if (scroll > max) scroll = max;
            if (scroll < 0) scroll = 0;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            scroll -= Math.Sign(e.Delta) * Dpi.Px(WheelStep);
            ClampScroll();
            Invalidate();
        }

        SideRow Hit(Point p)
        {
            int footY = FootY();
            bool inFootStrip = p.Y >= footY;      // 「设置」那条带子只归它自己
            foreach (SideRow r in Rows)
            {
                Rectangle box = r.Rect;
                if (r.Kind != SideKind.Foot) box.Offset(0, -scroll);   // 「设置」不跟着滚
                if (box.Top < 0 || box.Bottom > Height) continue;   // 看不见的不能点
                if (inFootStrip && r.Kind != SideKind.Foot) continue;
                if (box.Contains(p)) return r;
            }
            return null;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            // 内容只画在「设置」上方；「设置」不跟着滚，钉在左下角
            int footY = FootY();
            g.SetClip(new Rectangle(0, 0, Width, Math.Max(0, footY)));
            foreach (SideRow r in Rows)
            {
                Rectangle box = r.Rect;
                if (r.Kind != SideKind.Foot) box.Offset(0, -scroll);
                if (box.Bottom < 0 || box.Top > Height) continue;   // 滚出视野的不画
                bool hot = Rows.IndexOf(r) == hover;

                if (r.Kind == SideKind.NewTask)
                {
                    Theme.Fill(g, box, Dpi.Px(8), hot ? Theme.AccentSoftHover : Theme.AccentSoft);
                    TextRenderer.DrawText(g, r.Text, Theme.FButton, box, Theme.Accent,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    continue;
                }

                if (r.Kind == SideKind.Group)
                {
                    bool collapsed = r.Ws != null && Collapsed.Contains(r.Ws.Path);
                    if (hot) Theme.Fill(g, box, Dpi.Px(8), Theme.Hover);
                    string arrow = r.Ws == null ? "" : (collapsed ? "▸" : "▾");
                    TextRenderer.DrawText(g, arrow, Theme.FTiny,
                        new Rectangle(box.Left + Dpi.Px(4), box.Top, Dpi.Px(14), box.Height),
                        Theme.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    // 工作区：文件夹图标 + 名字
                    Theme.FolderGlyph(g, new Rectangle(box.Left + Dpi.Px(20), box.Top + (box.Height - Dpi.Px(13)) / 2, Dpi.Px(14), Dpi.Px(13)), Theme.Accent);
                    bool showSub = r.Sub.Length > 0 && box.Width >= Dpi.Px(190);
                    int nameW = Math.Max(Dpi.Px(20), box.Width - (showSub ? Dpi.Px(142) : Dpi.Px(66)));
                    if (showSub && TextRenderer.MeasureText(r.Text, Theme.FButton).Width > nameW)
                    {
                        showSub = false;
                        nameW = Math.Max(Dpi.Px(20), box.Width - Dpi.Px(66));
                    }
                    TextRenderer.DrawText(g, r.Text, Theme.FButton,
                        new Rectangle(box.Left + Dpi.Px(40), box.Top, nameW, box.Height),
                        Theme.Ink, TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                        TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                    if (showSub)
                        TextRenderer.DrawText(g, r.Sub, Theme.FTiny,
                            new Rectangle(box.Right - Dpi.Px(96), box.Top, Dpi.Px(66), box.Height),
                            Theme.Muted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter |
                            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                    if (r.Ws != null)
                        TextRenderer.DrawText(g, "⋯", Theme.FSmall,
                            new Rectangle(box.Right - Dpi.Px(26), box.Top, Dpi.Px(20), box.Height),
                            Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    continue;
                }

                if (r.Kind == SideKind.Task)
                {
                    bool here = Fs.Same(r.Task.Path, CurrentTask);
                    if (here)
                    {
                        Theme.Fill(g, box, Dpi.Px(8), Theme.White);
                        Theme.Stroke(g, box, Dpi.Px(8), Theme.Line, 1f);
                    }
                    else if (hot) Theme.Fill(g, box, Dpi.Px(8), Theme.Hover);

                    bool showTaskSub = r.Sub.Length > 0 && box.Width >= Dpi.Px(180);
                    int taskNameW = Math.Max(Dpi.Px(20), box.Width - (showTaskSub ? Dpi.Px(154) : Dpi.Px(78)));
                    if (showTaskSub && TextRenderer.MeasureText(r.Text, Theme.FSmall).Width > taskNameW)
                    {
                        showTaskSub = false;
                        taskNameW = Math.Max(Dpi.Px(20), box.Width - Dpi.Px(78));
                    }
                    TextRenderer.DrawText(g, r.Text, Theme.FSmall,
                        new Rectangle(box.Left + Dpi.Px(40), box.Top, taskNameW, box.Height),
                        here ? Theme.Ink : Theme.Muted,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                        TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                    if (showTaskSub)
                        TextRenderer.DrawText(g, r.Sub, Theme.FTiny,
                            new Rectangle(box.Right - Dpi.Px(108), box.Top, Dpi.Px(80), box.Height),
                            Theme.Muted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter |
                            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                    TextRenderer.DrawText(g, "⋯", Theme.FSmall,
                        new Rectangle(box.Right - Dpi.Px(26), box.Top, Dpi.Px(20), Height > 0 ? box.Height : box.Height),
                        Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    continue;
                }

                if (r.Kind == SideKind.NewWorkspace)
                {
                    if (hot) Theme.Fill(g, box, Dpi.Px(8), Theme.Hover);
                    TextRenderer.DrawText(g, r.Text, Theme.FSmall,
                        new Rectangle(box.Left + Dpi.Px(6), box.Top, box.Width, box.Height),
                        Theme.Sub, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    continue;
                }

                if (r.Kind == SideKind.ArchiveHead)
                {
                    if (hot) Theme.Fill(g, box, Dpi.Px(8), Theme.Hover);
                    TextRenderer.DrawText(g, r.Text, Theme.FSmall,
                        new Rectangle(box.Left + Dpi.Px(6), box.Top, box.Width, box.Height),
                        Theme.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    continue;
                }

                if (r.Kind == SideKind.Archived)
                {
                    if (hot) Theme.Fill(g, box, Dpi.Px(8), Theme.Hover);
                    TextRenderer.DrawText(g, r.Text, Theme.FSmall,
                        new Rectangle(box.Left + Dpi.Px(6), box.Top, box.Width - Dpi.Px(6), box.Height),
                        r.PathExists ? Theme.Sub : Theme.Muted,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                        TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                    continue;
                }

                if (r.Kind == SideKind.ArchiveTaskHead)
                {
                    if (hot) Theme.Fill(g, box, Dpi.Px(8), Theme.Hover);
                    TextRenderer.DrawText(g, r.Text, Theme.FSmall,
                        new Rectangle(box.Left + Dpi.Px(6), box.Top, box.Width, box.Height),
                        Theme.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    continue;
                }

                if (r.Kind == SideKind.Foot)
                {
                    g.ResetClip();   // 「设置」在可滚区之外，别被内容区的裁剪切掉
                    // 先把这条带子刷回底色：TextRenderer 画字不吃 Graphics 裁剪，
                    // 光靠 SetClip 挡不住，任务文字会漏到「设置」下面
                    using (SolidBrush sb = new SolidBrush(BackColor))
                        g.FillRectangle(sb, 0, footY, Width, Height - footY);
                    // 设置：做醒目一点——白底、描边、深色粗字，别像一行脚注
                    Rectangle fb = new Rectangle(box.Left, box.Top + Dpi.Px(2), Dpi.Px(96), box.Height - Dpi.Px(4));
                    Theme.Fill(g, fb, Dpi.Px(8), hot ? Theme.Hover : Theme.White);
                    Theme.Stroke(g, fb, Dpi.Px(8), Theme.Line, 1f);

                    // 小齿轮
                    int cx = fb.Left + Dpi.Px(14), cy = fb.Top + fb.Height / 2;
                    using (Pen pen = new Pen(Theme.Sub, 1.3f))
                    {
                        g.DrawEllipse(pen, cx - Dpi.Px(4), cy - Dpi.Px(4), Dpi.Px(8), Dpi.Px(8));
                        for (int k = 0; k < 6; k++)
                        {
                            double ang = Math.PI * k / 3.0;
                            int x1 = cx + (int)(Math.Cos(ang) * Dpi.Px(5));
                            int y1 = cy + (int)(Math.Sin(ang) * Dpi.Px(5));
                            int x2 = cx + (int)(Math.Cos(ang) * Dpi.Px(7));
                            int y2 = cy + (int)(Math.Sin(ang) * Dpi.Px(7));
                            g.DrawLine(pen, x1, y1, x2, y2);
                        }
                    }

                    TextRenderer.DrawText(g, r.Text, Theme.FButton,
                        new Rectangle(fb.Left + Dpi.Px(26), fb.Top, fb.Width - Dpi.Px(30), fb.Height),
                        Theme.Ink, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
            }
            g.ResetClip();
            PaintScrollbar(g);

        }

        // 内容超出时，右侧画一条细滚动条，告诉你「下面还有」
        void PaintScrollbar(Graphics g)
        {
            int viewH = FootY();                      // 可滚区只到「设置」上边
            if (viewH <= 0 || contentH <= viewH) return;
            int barW = Dpi.Px(4);
            int x = Width - barW - Dpi.Px(2);
            int trackTop = Dpi.Px(8);
            int trackH = viewH - Dpi.Px(16);
            if (trackH <= 0) return;

            Theme.Fill(g, new Rectangle(x, trackTop, barW, trackH), barW / 2, Color.FromArgb(238, 240, 244));

            float ratio = (float)viewH / contentH;
            int thumbH = Math.Max(Dpi.Px(28), (int)(trackH * ratio));
            int maxScroll = Math.Max(1, contentH - viewH);
            int thumbY = trackTop + (int)((trackH - thumbH) * ((float)scroll / maxScroll));
            Theme.Fill(g, new Rectangle(x, thumbY, barW, thumbH), barW / 2, Color.FromArgb(200, 205, 214));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            SideRow r = Hit(e.Location);
            int idx = r == null ? -1 : Rows.IndexOf(r);
            if (idx != hover) { hover = idx; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hover != -1) { hover = -1; Invalidate(); }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            SideRow r = Hit(e.Location);
            if (r == null) return;

            // 行末尾的「⋯」：菜单，不是切换
            bool dots = false;
            if (r.Kind == SideKind.Task) dots = e.X >= r.Rect.Right - Dpi.Px(24);
            if (r.Kind == SideKind.Group && r.Ws != null) dots = e.X >= r.Rect.Right - Dpi.Px(26);

            switch (r.Kind)
            {
                case SideKind.NewTask:
                    if (NewTask != null) NewTask(null);
                    return;
                case SideKind.NewWorkspace:
                    if (NewWorkspace != null) NewWorkspace();
                    return;
                case SideKind.Group:
                    if (r.Ws == null) return;
                    if (dots) { if (WsMenu != null) WsMenu(r.Ws); return; }
                    if (Collapsed.Contains(r.Ws.Path)) Collapsed.Remove(r.Ws.Path);
                    else Collapsed.Add(r.Ws.Path);
                    if (ToggleGroup != null) ToggleGroup();
                    return;
                case SideKind.Task:
                    if (dots) { if (TaskMenu != null) TaskMenu(r.Task); return; }
                    if (SwitchTask != null) SwitchTask(r.Task);
                    return;
                case SideKind.ArchiveHead:
                    ArchiveOpen = !ArchiveOpen;
                    if (ToggleGroup != null) ToggleGroup();
                    return;
                case SideKind.Archived:
                    if (Unshut != null) Unshut(r.Path);
                    return;
                case SideKind.ArchiveTaskHead:
                    if (ShowArchivedTasks != null) ShowArchivedTasks();
                    return;
                case SideKind.Foot:
                    if (Settings != null) Settings();
                    return;
            }
        }
    }

    // ---------------- 看板 ----------------

    class BoardHeader : Control
    {
        public string[] Titles = new string[0];
        public int[] Widths = new int[0];

        public BoardHeader()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.White;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            int x = 0;
            for (int i = 0; i < Titles.Length && i < Widths.Length; i++)
            {
                TextRenderer.DrawText(g, Titles[i], Theme.FSmall,
                    new Rectangle(x, 0, Widths[i], Height), Theme.Muted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                x += Widths[i];
            }
            using (Pen p = new Pen(Theme.Line)) g.DrawLine(p, 0, Height - 1, Width, Height - 1);
        }
    }

    class BoardList : ListView
    {
        public BoardList()
        {
            View = View.Details;
            FullRowSelect = true;
            HideSelection = false;
            OwnerDraw = true;
            HeaderStyle = ColumnHeaderStyle.None;
            BorderStyle = BorderStyle.None;
            BackColor = Theme.White;
            Font = Theme.FBody;
            MultiSelect = false;
            ShowItemToolTips = false;   // 原生 tooltip 在 owner-draw 下不弹，行提示由 BoardTipForm 负责

            ImageList spacer = new ImageList();
            spacer.ImageSize = new Size(1, Dpi.Px(30));
            SmallImageList = spacer;
        }

        public event EventHandler Scrolled;

        // 滚轮/滚动条直接走消息，不依赖 MouseWheel 事件
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x020A || m.Msg == 0x0114 || m.Msg == 0x0115)
                if (Scrolled != null) Scrolled(this, EventArgs.Empty);
        }

        protected override void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e) { e.DrawDefault = false; }

        protected override void OnDrawItem(DrawListViewItemEventArgs e)
        {
            using (SolidBrush b = new SolidBrush(e.Item.Selected ? Theme.AccentSoft : Theme.White))
                e.Graphics.FillRectangle(b, e.Bounds);
        }

        protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e)
        {
            Rectangle r = e.Bounds;
            r.Inflate(-Dpi.Px(8), 0);

            if (e.ColumnIndex == 0)
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, Theme.FBody, r, Theme.Ink,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            else if (e.ColumnIndex == 1)
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, Theme.FSmall, r, Theme.Sub,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            else if (e.ColumnIndex == 2)
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, Theme.FSmall, r, Theme.Sub,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            else if (e.ColumnIndex == 3)
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, Theme.FBody, r, Theme.Ink,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            else if (e.ColumnIndex == 4)
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, Theme.FSmall, r, Theme.Sub,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            else if (e.ColumnIndex == 5 || e.ColumnIndex == 6)
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, Theme.FSmall, r, Theme.Muted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            else if (e.ColumnIndex == 7)
                DrawStatus(e.Graphics, e.SubItem.Text, e.Bounds);
        }

        void DrawStatus(Graphics g, string text, Rectangle r)
        {
            if (string.IsNullOrEmpty(text)) return;
            Color fill, fore;
            if (text == "已处理") { fill = Theme.SuccessSoft; fore = Theme.Success; }
            else if (text == "已提交") { fill = Theme.AccentSoft; fore = Theme.Accent; }
            else if (text == "已完成") { fill = Theme.GoldSoft; fore = Theme.Gold; }
            else if (text == "执行中") { fill = Color.FromArgb(226, 240, 255); fore = Theme.Accent; }

            else if (text == "待执行") { fill = Color.FromArgb(242, 243, 245); fore = Theme.Sub; }
            else { fill = Theme.WarningSoft; fore = Theme.Warning; }

            int w = Theme.TextWidth(g, text, Theme.FSmall) + Dpi.Px(18);
            int h = Dpi.Px(22);
            Rectangle pill = new Rectangle(r.Left + Dpi.Px(2), r.Top + (r.Height - h) / 2, Math.Min(w, r.Width - Dpi.Px(4)), h);
            Theme.Pill(g, pill, text, fill, fore, Theme.FSmall);
        }
    }

    // ---------------- 输入框 ----------------

}
