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
    public partial class MainForm : Form
    {
        List<Workspace> workspaces = new List<Workspace>();
        List<Task> tasks = new List<Task>();
        List<Ticket> tickets = new List<Ticket>();
        int lastDone = -1;   // 上一次看到的「已交」条数，用来算浮窗角标
        int lastBad = -1;    // 上一次看到的地址异常条数，用来弹一次提醒
        int taskMissRounds, wsMissRounds;   // 连续几轮没扫到任务/工作区，防读盘抖动误退
        bool readFailNotice;                // 「任务读不到」是否已经提示过，别跟着轮询闪
        string pendingWs;                   // 盘掉线的那个工作区，盘恢复后自动接回来
        BoardTipForm boardTip;              // 看板行提示：owner-draw 的 ListView 自带 tooltip 不弹，自己画
        string boardTipKey = "";
        DateTime tipSuppressUntil;          // 收起后短时间内不许重弹，挡住滚动触发的 MouseMove
        Desk.Snapshot snapshot;   // 最近一次后台快照
        volatile bool scanning;   // 后台扫描进行中，上一轮没完就跳下一轮
        int scanEpoch;            // 用户动作版本号：旧快照回来直接丢
        string sideRowsSig = "";  // 上一轮侧栏渲染的任务/主管签名：变了才重建，防止外部改动不刷新
        volatile int scanRunId;   // 每轮扫描的代号：超时后旧 worker 的结果直接丢
        DateTime scanCooldownUntil;   // 超时后冷却，避免不可达网络盘反复堆线程
        bool scanTimedOut;        // 诊断摘要如实报“上次扫描超时”
        Workspace ws;
        Task task;

        TableLayoutPanel grid;
        SideBar side;
        Panel sideSplit;               // 自绘分隔条：一条 1px 线，不用原生 Splitter
        bool splitHot, splitDrag;
        int splitStartX, splitStartW;
        Panel pageTask, pageWs, pageWelcome;
        Label welcomeTitle, welcomeSub, welcomeSteps, welcomeGoHint;   // 欢迎页两种口径：首次引导 / 工作区暂时打不开
        SoftButton welcomeGo;
        Panel cardHost, aiHost, footerHost;
        int lastCardsW;
        bool aiOpen = true;   // 默认展开：第一次进来得看得见 AI 同事这块
        Panel cardsHost;
        BoardList board;
        BoardHeader header;
        LogoMark brandMark;
        SoftButton btnCall, btnSwap, btnRescan;
        Label lblBrand, lblTagline, lblFather, lblProgress, lblTaskBig;
        Label boardTitle;
        Label boardHint;                       // 顶部操作提示；窗口窄时让位给搜索框
        TextBox boardSearch;                   // 看板搜索：编号/标题/派单人/接单人/地址
        Timer boardSearchTimer;                // 输入防抖，别每敲一个字重建整个表
        string boardFilter = "全部";            // 全部 / 进行中 / 要看一下 / 待转告
        List<SoftButton> boardTabs = new List<SoftButton>();
        Label lblWsName, lblWsPath, lblAiCount, lblStatus, lblCount, lblCredit;
        NotifyIcon tray;
        FloatingBall ball;
        Bubble bubble;
        Timer watch;
        Timer heal, healTray;   // 启动自愈定时器，关窗要一起释放
        List<FileSystemWatcher> fsWatches = new List<FileSystemWatcher>();   // 工作区可多个，本地盘各挂一个
        List<string> fsWatchPaths = new List<string>();   // 与 fsWatches 一一对应，出错时知道是哪个工作区
        List<string> fsRetryPaths = new List<string>();   // 等重挂的工作区（只重挂失败的，不拖累别人）
        SoftButton boardClear;          // 显式「清空筛选」
        Timer fsDebounce;
        Timer fsRetry;               // 监听中断后 10 秒重挂一次
        volatile bool fsDegraded;    // 监听降级：诊断摘要要如实报
        int fsQueued;                // 事件合并标志，避免一次拷贝几千个文件投递几千次
        bool scanStarted;            // 有没有发起过扫描：Shown 只在从未发起时补首轮，避免双扫
        int scanLive;                // 在跑的扫描线程数（看门狗只作废结果、杀不掉线程）
        int scanWorkers;             // 未返回的 worker 数（只由 worker 自己递减，切工作区也绕不过）
        int[] scanTicket;            // 当前轮的名额令牌：切工作区时由 ResetScanGate 兜底释放
        string statusSticky = "";    // 常规状态：临时提示结束后恢复这一句
        bool statusStickyWarn;
        List<string> statusNotices = new List<string>();   // 排队中的临时提示，最多 3 条
        Timer statusNoticeTimer;     // 临时提示 8 秒后自动回到常规状态
        Timer resizePaint;   // 拖窗口期间的兜底刷新，见 StartResizePaint

        public MainForm()
        {
            Text = Brand.Name + "  " + Brand.Slogan + "  ·  v" + Brand.DisplayVersion;
            ClientSize = Dpi.Sz(1200, 720);
            MinimumSize = Dpi.Sz(1100, 640);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Bg;
            Font = Theme.FBody;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            workspaces = Cfg.LoadWorkspaces();
            string cur = Cfg.Get("current", "");
            if (cur.Length > 0)
            {
                Workspace curWs = Cfg.FindWs(workspaces, cur);
                if (curWs != null && curWs.Hidden) cur = "";
            }
            if (cur.Length == 0)
                foreach (Workspace w in workspaces)
                    if (!w.Hidden && Fs.DirExists(w.Path)) { cur = w.Path; break; }

            BuildUi();
            SystemEvents.SessionSwitch += OnSessionSwitch;   // 锁屏/断开会话时收提示（DeepSeek 123 的 P3-4）
            LoadWorkspace(cur);
            BuildTray();
            BuildFloat();
            Buff.On(this);   // 全窗双缓冲，拖窗口不留残影
            Resize += delegate { Invalidate(true); };   // 尺寸一变，整棵树一起重画
            Shown += delegate
            {
                LayoutCard();
                if (Cfg.StartupNotice.Length > 0) { SetStatusNotice(Cfg.StartupNotice); Cfg.StartupNotice = ""; }
                // 构造期句柄未建，首轮扫描放到 Shown。
                // 但如果构造期那一轮扫得太快、回来时句柄还没建，结果会被丢（scanning 已复位、scanStarted 已置位），
                // 这里用 snapshot==null 兜住：补一次，别空等到第一次轮询（V48.5.19）
                if (!scanStarted || snapshot == null) StartBackgroundScan(false);
            };
            // 拖窗口改尺寸时，系统跑在 resize 模态循环里：WM_PAINT 排在输入消息后面、还会被合并，
            // 侧栏就停在上一帧 —— 看上去正是「设置跟不上」。斜着拖要连主卡区一起重排，更明显。
            // 拖的这段时间开一个 15ms 定时器强制刷（只刷侧栏），松手即停；和 OnResize 那条路
            // 互不依赖，谁先到谁管用。
            ResizeBegin += delegate { StartResizePaint(); };
            ResizeEnd += delegate { StopResizePaint(); };
        }

        void StartResizePaint()
        {
            if (side == null) return;
            if (resizePaint == null)
            {
                resizePaint = new Timer();
                resizePaint.Interval = 15;
                resizePaint.Tick += delegate
                {
                    if (side == null) return;
                    side.SyncFoot();          // 兜底：万一 OnResize 这一下没跑到
                    if (!side.FootDirty) return;   // 已经画过了（消息泵抢在前面）就别多刷
                    side.FootDirty = false;
                    side.Refresh();           // 在 WM_TIMER 里刷，不在 WM_SIZE 里刷
                };
            }
            resizePaint.Start();
        }

        void StopResizePaint()
        {
            if (resizePaint != null) resizePaint.Stop();
            if (side == null) return;
            side.SyncFoot();
            side.FootDirty = false;
            side.Refresh();   // 松手补一帧，保证最终位置是干净的
        }

        // ---------- 骨架 ----------

        // 主卡右侧：文字给按钮让位，按钮显隐后必须重排
        void LayoutCard()
        {
            if (btnSwap == null || btnCall == null || lblFather == null) return;
            Panel card = btnSwap.Parent as Panel;
            if (card == null) return;

            btnSwap.Location = new Point(card.Width - Dpi.Px(18) - btnSwap.Width, Dpi.Px(22));
            btnCall.Location = new Point(btnSwap.Left - Dpi.Px(8) - btnCall.Width, Dpi.Px(22));

            int right = (btnCall.Visible ? btnCall.Left : btnSwap.Left) - Dpi.Px(16);

            // 品牌块（meme + 你的严父 + 口号）贴着按钮左边
            int brandW = Dpi.Px(300);
            int brandX = right - brandW;
            if (brandMark != null) brandMark.Location = new Point(brandX, Dpi.Px(28));
            if (lblBrand != null) lblBrand.Location = new Point(brandX + Dpi.Px(48), Dpi.Px(24));
            if (lblTagline != null)
            {
                lblTagline.AutoSize = false;
                lblTagline.AutoEllipsis = true;
                lblTagline.Location = new Point(brandX + Dpi.Px(48), Dpi.Px(46));
                lblTagline.Size = new Size(brandW - Dpi.Px(56), Dpi.Px(18));
            }

            // 主管名字：放在品牌块左边一点点，右对齐
            int fatherRight = brandX - Dpi.Px(20);
            int fw = Math.Max(Dpi.Px(120), fatherRight - Dpi.Px(24));
            if (lblFather != null)
            {
                lblFather.Location = new Point(Dpi.Px(24), Dpi.Px(58));
                lblFather.Size = new Size(fw, Dpi.Px(20));
                lblFather.TextAlign = ContentAlignment.MiddleLeft;
            }

            // 任务名：占满左边，最大到主管那行之前
            if (lblTaskBig != null)
            {
                lblTaskBig.Location = new Point(Dpi.Px(24), Dpi.Px(14));
                lblTaskBig.Size = new Size(Math.Max(Dpi.Px(200), fatherRight - Dpi.Px(24)), Dpi.Px(40));
            }
            if (lblProgress != null) lblProgress.Visible = false;   // 进度只在气泡里说，卡片不叠第二行
        }

        // 侧栏当前宽度的逻辑值（180~320），落盘和复位都用它
        int LogicalSideWidth()
        {
            int logical = (int)Math.Round(side.Width / Dpi.Scale);
            if (logical < 180) logical = 180;
            if (logical > 320) logical = 320;
            return logical;
        }

        // 设定侧栏宽度（逻辑像素），带落盘和一次重排；双击复位走这里
        void SetSideWidth(int logical)
        {
            if (logical < 180) logical = 180;
            if (logical > 320) logical = 320;
            side.Width = Dpi.Px(logical);
            if (!previewMode) Cfg.Set("side_width", logical.ToString());
            side.Reload(workspaces, snapshot);
            grid.PerformLayout();
            LayoutCard();
            FitColumns();
            if (sideSplit != null) sideSplit.Invalidate();
            Invalidate(true);
        }

        // 拖动中：按屏幕 X 算新宽度，夹在 180~320
        // 只改宽度、按新宽度挪行矩形和卡片/列宽，不碰 side.Reload：
        // 枚举目录、读 state 留到松手做一次
        void DragSideTo(int screenX)
        {
            int w = splitStartW + (screenX - splitStartX);
            if (w < Dpi.Px(180)) w = Dpi.Px(180);
            if (w > Dpi.Px(320)) w = Dpi.Px(320);
            if (w == side.Width) return;
            side.Width = w;
            side.ResizeRows();
            grid.PerformLayout();
            LayoutCard();
            FitColumns();
        }

        // 拖动收尾：按最终宽度整刷一次并落盘（拖动期间只挪了行矩形）
        void EndSideDrag()
        {
            splitDrag = false;
            // 只是按了一下分隔条、没真拖动：宽度没变就别整刷、别写盘。
            // 以前双击复位的第一下会白跑一次 Reload 和一次 Cfg.Set。
            if (side.Width == splitStartW)
            {
                if (sideSplit != null) sideSplit.Invalidate();
                return;
            }
            side.Reload(workspaces, snapshot);
            grid.PerformLayout();
            LayoutCard();
            FitColumns();
            if (!previewMode) Cfg.Set("side_width", LogicalSideWidth().ToString());
            if (sideSplit != null) sideSplit.Invalidate();
        }

        void BuildUi()
        {
            side = new SideBar();
            side.Dock = DockStyle.Left;
            int sideW = 232;
            int.TryParse(Cfg.Get("side_width", "232"), out sideW);
            if (sideW < 180) sideW = 180;
            if (sideW > 320) sideW = 320;
            side.Width = Dpi.Px(sideW);
            side.NewTask = delegate (Workspace w) { NewTask(w ?? ws); };
            side.NewWorkspace = delegate { NewWorkspace(); };
            side.SwitchWs = delegate (Workspace w) { LoadWorkspace(w.Path); };
            side.SwitchTask = delegate (Task t) { OpenTask(t); };
            side.WsMenu = delegate (Workspace w) { WorkspaceMenu(w); };
            side.TaskMenu = delegate (Task t) { TaskMenu(t); };
            side.Unshut = delegate (string p) { Unshut(p); };
            side.Settings = delegate { ShowSettings(); };
            side.ShowArchivedTasks = delegate { ShowArchivedTasks(); };
            side.ToggleGroup = delegate { side.Reload(workspaces, snapshot); };

            Panel content = new Panel();
            content.Dock = DockStyle.Fill;
            content.BackColor = Theme.Bg;

            grid = new TableLayoutPanel();
            grid.Dock = DockStyle.Fill;
            grid.ColumnCount = 1;
            grid.RowCount = 6;
            grid.Padding = Dpi.Pad(20, 6, 20, 4);
            grid.BackColor = Theme.Bg;
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));   // 顶栏取消，内容上移
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, Dpi.Px(96)));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, Dpi.Px(96)));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));   // 底部整行取消
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, Dpi.Px(42)));   // 状态/权责两行
            content.Controls.Add(grid);

            // 侧栏可拖：默认 232，最小 180，最大 320；拖完记住逻辑宽度
            // 不用原生 Splitter：它自带的拖动框又粗又有两道虚线，命中区还窄。
            // 这里用普通 Panel 自绘一条 1px 线，靠鼠标捕获实时改侧栏宽度。
            sideSplit = new Panel();
            sideSplit.Dock = DockStyle.Left;
            sideSplit.Width = Dpi.Px(10);
            sideSplit.BackColor = Theme.Bg;
            sideSplit.Cursor = Cursors.SizeWE;
            sideSplit.Visible = true;   // 默认可见，否则 Fill 面板会整块盖住，拖不到
            // 侧栏显示状态变化时，分隔条跟着走；否则 Fill 面板会把分隔条盖掉
            side.VisibleChanged += delegate
            {
                if (sideSplit != null) sideSplit.Visible = side.Visible;
            };
            sideSplit.MouseEnter += delegate { splitHot = true; sideSplit.Invalidate(); };
            sideSplit.MouseLeave += delegate
            {
                splitHot = false;
                if (!splitDrag) sideSplit.Invalidate();
            };
            sideSplit.Paint += delegate (object s, PaintEventArgs e)
            {
                // 只画中间一条线：平时浅灰，悬停变深，拖动时用主色；不整块填色
                Color c = splitDrag ? Theme.Accent : (splitHot ? Theme.Muted : Theme.Line);
                int x = sideSplit.Width / 2;
                using (Pen p = new Pen(c)) e.Graphics.DrawLine(p, x, 0, x, sideSplit.Height);
            };
            sideSplit.MouseDown += delegate (object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                if (e.Clicks == 2)   // 双击分隔条：复位到 232
                {
                    splitDrag = false;
                    sideSplit.Capture = false;
                    SetSideWidth(232);
                    return;
                }
                splitDrag = true;
                splitStartX = Cursor.Position.X;
                splitStartW = side.Width;
                sideSplit.Capture = true;
                sideSplit.Invalidate();
            };
            sideSplit.MouseMove += delegate (object s, MouseEventArgs e)
            {
                if (!splitDrag) return;
                DragSideTo(Cursor.Position.X);
            };
            sideSplit.MouseUp += delegate (object s, MouseEventArgs e)
            {
                if (!splitDrag) return;
                splitDrag = false;          // 先清标志：Capture=false 触发的回调会直接 return
                sideSplit.Capture = false;
                EndSideDrag();
            };
            // 拖动中丢捕获（Alt+Tab 等）也要收尾，避免线一直亮着
            sideSplit.MouseCaptureChanged += delegate
            {
                if (!splitDrag || sideSplit.Capture) return;
                EndSideDrag();
            };


            // 主卡（品牌 + 主管）
            cardHost = new Panel();
            cardHost.Dock = DockStyle.Fill;
            cardHost.BackColor = Theme.Bg;

            Panel card = new Panel();
            card.Dock = DockStyle.Fill;
            card.BackColor = Theme.White;
            card.Paint += delegate (object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
                Theme.Fill(e.Graphics, r, Dpi.Px(12), Theme.White);
                Theme.Stroke(e.Graphics, r, Dpi.Px(12), Theme.Line, 1f);
            };
            cardHost.Controls.Add(card);

            // 任务名放大：它才是这张卡的主角
            lblTaskBig = new Label();
            lblTaskBig.Text = "";
            lblTaskBig.Font = Dpi.F(21f, FontStyle.Bold);
            lblTaskBig.ForeColor = Theme.Ink;
            lblTaskBig.AutoSize = false;
            lblTaskBig.AutoEllipsis = true;
            lblTaskBig.BackColor = Theme.White;
            lblTaskBig.Location = Dpi.Pt(24, 22);
            lblTaskBig.Size = Dpi.Sz(420, 42);
            card.Controls.Add(lblTaskBig);

            brandMark = new LogoMark();
            brandMark.Meme = true;
            brandMark.Size = Dpi.Sz(40, 40);
            brandMark.Location = Dpi.Pt(18, 24);
            brandMark.BackColor = Theme.White;
            card.Controls.Add(brandMark);

            lblBrand = new Label();
            lblBrand.Text = Brand.MyFather;
            lblBrand.Font = Dpi.F(11f, FontStyle.Bold);
            lblBrand.ForeColor = Theme.Ink;
            lblBrand.AutoSize = true;
            lblBrand.BackColor = Theme.White;
            lblBrand.Location = Dpi.Pt(64, 20);
            card.Controls.Add(lblBrand);

            lblTagline = new Label();
            lblTagline.Text = Brand.Tagline;
            lblTagline.Font = Theme.FSmall;
            lblTagline.ForeColor = Theme.Muted;
            lblTagline.AutoSize = true;
            lblTagline.BackColor = Theme.White;
            lblTagline.Location = Dpi.Pt(64, 44);
            card.Controls.Add(lblTagline);

            lblFather = new Label();
            lblFather.Text = "还没选主管";
            lblFather.Font = Theme.FName;
            lblFather.ForeColor = Theme.Sub;
            lblFather.AutoSize = false;
            lblFather.TextAlign = ContentAlignment.MiddleRight;
            lblFather.BackColor = Theme.White;
            lblFather.Size = Dpi.Sz(260, 24);
            lblFather.Location = Dpi.Pt(360, 22);
            card.Controls.Add(lblFather);

            lblProgress = new Label();
            lblProgress.Text = "";
            lblProgress.Font = Theme.FSmall;
            lblProgress.ForeColor = Theme.Muted;
            lblProgress.AutoSize = false;
            lblProgress.TextAlign = ContentAlignment.MiddleRight;
            lblProgress.BackColor = Theme.White;
            lblProgress.Size = Dpi.Sz(260, 22);
            lblProgress.Location = Dpi.Pt(360, 50);
            card.Controls.Add(lblProgress);

            btnSwap = new SoftButton();
            btnSwap.Kind = SoftKind.Primary;
            btnSwap.Text = "选一个 AI 当主管";
            btnSwap.Size = Dpi.Sz(150, 36);
            btnSwap.Location = Dpi.Pt(700, 22);
            btnSwap.Click += delegate { PickFather(); };
            card.Controls.Add(btnSwap);

            btnCall = new SoftButton();
            btnCall.Text = "叫主管";
            btnCall.Size = Dpi.Sz(96, 36);
            btnCall.Location = Dpi.Pt(600, 22);
            btnCall.Visible = false;
            LayoutCard();
            btnCall.Click += delegate { CallFather(); };
            card.Controls.Add(btnCall);

            card.Resize += delegate { LayoutCard(); };
            LayoutCard();
            grid.Controls.Add(cardHost, 0, 1);
            // AI 行
            aiHost = new Panel();
            aiHost.Dock = DockStyle.Fill;
            aiHost.BackColor = Theme.Bg;

            Label aiTitle = new Label();
            aiTitle.Text = "AI Agents";
            aiTitle.Font = Dpi.F(10f, FontStyle.Bold);
            aiTitle.ForeColor = Theme.Ink;
            aiTitle.AutoSize = true;
            aiTitle.BackColor = Theme.Bg;
            aiTitle.Location = Dpi.Pt(2, 9);
            aiHost.Controls.Add(aiTitle);

            btnRescan = new SoftButton();
            btnRescan.Text = "↻ 重新检测";
            btnRescan.Size = Dpi.Sz(104, 30);
            btnRescan.Location = Dpi.Pt(152, 2);
            btnRescan.Click += delegate { RefreshNow(true, true); };
            aiHost.Controls.Add(btnRescan);

            lblAiCount = new Label();
            lblAiCount.ForeColor = Theme.Muted;
            lblAiCount.Font = Theme.FSmall;
            lblAiCount.AutoSize = false;
            lblAiCount.AutoEllipsis = true;
            lblAiCount.Size = Dpi.Sz(560, 20);
            lblAiCount.BackColor = Theme.Bg;
            lblAiCount.Location = Dpi.Pt(268, 9);
            aiHost.Controls.Add(lblAiCount);

            // 标题行固定 34 高，卡片在它下面绝对定位（Dock+Padding 会互相打架）
            SoftButton btnFold = new SoftButton();
            btnFold.Kind = SoftKind.Ghost;
            btnFold.Text = "▾ 收起";          // 三角 + 文字
            btnFold.Size = Dpi.Sz(58, 24);
            btnFold.Location = Dpi.Pt(82, 4);
            btnFold.Click += delegate
            {
                aiOpen = !aiOpen;
                btnFold.Text = aiOpen ? "▾ 收起" : "▸ 展开";

                FillCards();
            };
            aiHost.Controls.Add(btnFold);
            btnFold.BringToFront();

            // 有被忽略的，就在这一行给个入口，别让人去设置里找
            btnHidden = new SoftButton();
            btnHidden.Kind = SoftKind.Ghost;
            btnHidden.Text = "";
            btnHidden.Size = Dpi.Sz(110, 24);
            btnHidden.Visible = false;
            btnHidden.Click += delegate
            {
                using (RestoreAiForm f = new RestoreAiForm()) f.ShowDialog(this);
                RefreshNow(false, false);
            };
            aiHost.Controls.Add(btnHidden);

            cardsHost = new Panel();
            cardsHost.Dock = DockStyle.None;
            cardsHost.Height = Dpi.Px(88);
            cardsHost.BackColor = Theme.Bg;
            aiHost.Controls.Add(cardsHost);
            aiHost.Resize += delegate
            {
                cardsHost.Location = new Point(0, Dpi.Px(38));
                cardsHost.Width = aiHost.Width;
                // 「展开/收起」固定在标题旁边，不跟窗口跑
                if (lblAiCount != null) lblAiCount.Width = Math.Max(Dpi.Px(120), aiHost.Width - Dpi.Px(286));
                if (btnHidden != null) btnHidden.Location = new Point(aiHost.Width - btnHidden.Width - Dpi.Px(2), Dpi.Px(3));
                // 窗口窄了卡片要重排，否则最后一张会被裁掉
                if (Math.Abs(aiHost.Width - lastCardsW) > Dpi.Px(24))
                {
                    lastCardsW = aiHost.Width;
                    FillCards();
                }
            };
            grid.Controls.Add(aiHost, 0, 2);

            // 欢迎页（第一次打开 / 一个工作区都没有）
            pageWelcome = new Panel();
            pageWelcome.Dock = DockStyle.Fill;
            pageWelcome.BackColor = Theme.White;
            pageWelcome.Visible = false;
            pageWelcome.Paint += delegate (object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, pageWelcome.Width - 1, pageWelcome.Height - 1);
                Theme.Fill(e.Graphics, r, Dpi.Px(12), Theme.White);
                Theme.Stroke(e.Graphics, r, Dpi.Px(12), Theme.Line, 1f);
            };

            LogoMark wl = new LogoMark();
            wl.Meme = true;
            wl.Size = Dpi.Sz(72, 72);
            wl.Location = Dpi.Pt(40, 36);
            wl.BackColor = Theme.White;
            pageWelcome.Controls.Add(wl);

            welcomeTitle = new Label();
            welcomeTitle.Text = "第一次用，三步就够";
            welcomeTitle.Font = Dpi.F(17f, FontStyle.Bold);
            welcomeTitle.ForeColor = Theme.Ink;
            welcomeTitle.AutoSize = true;
            welcomeTitle.BackColor = Theme.White;
            welcomeTitle.Location = Dpi.Pt(130, 40);
            pageWelcome.Controls.Add(welcomeTitle);

            welcomeSub = new Label();
            welcomeSub.Text = Brand.Tagline;
            welcomeSub.Font = Theme.FSmall;
            welcomeSub.ForeColor = Theme.Muted;
            welcomeSub.AutoSize = true;
            welcomeSub.BackColor = Theme.White;
            welcomeSub.Location = Dpi.Pt(132, 78);
            pageWelcome.Controls.Add(welcomeSub);

            welcomeSteps = new Label();
            welcomeSteps.Font = Dpi.F(10.5f, FontStyle.Regular);
            welcomeSteps.ForeColor = Theme.Sub;
            welcomeSteps.AutoSize = false;
            welcomeSteps.BackColor = Theme.White;
            welcomeSteps.Location = Dpi.Pt(44, 132);
            welcomeSteps.Size = Dpi.Sz(760, 190);
            welcomeSteps.Text = "1　选一个空文件夹当工作区 —— 这就是你这摊活的窝。\r\n\r\n" +
                                "2　在里面建一个任务：一件事一个。\r\n\r\n" +
                                "3　点「选一个 AI 当主管」，再点「叫主管」，把复制到的那段话粘给它。\r\n" +
                                "　　然后它会一张一张往下派活，落在右边看板上：干到哪一步、东西在哪，都写着。";
            pageWelcome.Controls.Add(welcomeSteps);

            welcomeGo = new SoftButton();
            welcomeGo.Kind = SoftKind.Primary;
            welcomeGo.Text = "建第一个工作区";
            welcomeGo.Size = Dpi.Sz(180, 42);
            welcomeGo.Location = Dpi.Pt(44, 340);
            welcomeGo.Click += delegate { WelcomeAction(); };
            pageWelcome.Controls.Add(welcomeGo);

            welcomeGoHint = new Label();
            welcomeGoHint.Text = "也可以点左下角这个按钮开始；建好后左边会出现工作区。";
            welcomeGoHint.Font = Theme.FSmall;
            welcomeGoHint.ForeColor = Theme.Muted;
            welcomeGoHint.AutoSize = false;
            welcomeGoHint.Size = Dpi.Sz(600, 20);
            welcomeGoHint.Location = Dpi.Pt(240, 352);
            welcomeGoHint.BackColor = Theme.White;
            pageWelcome.Controls.Add(welcomeGoHint);

            // 看板（任务页）
            pageTask = new Panel();
            pageTask.Dock = DockStyle.Fill;
            pageTask.BackColor = Theme.White;
            pageTask.Padding = Dpi.Pad(14, 74, 14, 10);   // 标题一行 + 筛选/搜索一行
            pageTask.Paint += delegate (object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, pageTask.Width - 1, pageTask.Height - 1);
                Theme.Fill(e.Graphics, r, Dpi.Px(12), Theme.White);
                Theme.Stroke(e.Graphics, r, Dpi.Px(12), Theme.Line, 1f);
            };

            boardTitle = new Label();
            boardTitle.Text = "工单";
            boardTitle.Font = Dpi.F(10.5f, FontStyle.Bold);
            boardTitle.ForeColor = Theme.Ink;
            boardTitle.AutoSize = true;
            boardTitle.BackColor = Theme.White;
            boardTitle.Location = Dpi.Pt(18, 14);
            boardTitle.Click += delegate { ShowBoardIssues(); };
            pageTask.Controls.Add(boardTitle);

            boardHint = new Label();
            boardHint.Text = "ⓘ 点地址即复制 · 双击打开位置 · 右键更多";
            boardHint.Font = Theme.FSmall;
            boardHint.ForeColor = Theme.Muted;
            boardHint.AutoSize = false;
            boardHint.TextAlign = ContentAlignment.MiddleRight;
            boardHint.BackColor = Theme.White;
            boardHint.Size = Dpi.Sz(340, 20);
            boardHint.Location = Dpi.Pt(300, 16);
            pageTask.Controls.Add(boardHint);

            BuildBoardTools();
            pageTask.Resize += delegate { LayoutBoardTop(); };

            string[] colTitles = new string[] { "编号", "派单人", "接单人", "工单标题", "产物位置", "创建时间", "修改时间", "状态" };
            int[] colWidths = new int[]
            {
                Dpi.Px(160), Dpi.Px(76), Dpi.Px(76), Dpi.Px(180),
                Dpi.Px(180), Dpi.Px(88), Dpi.Px(88), Dpi.Px(76)
            };
            header = new BoardHeader();
            header.Titles = colTitles;
            header.Widths = colWidths;
            header.Dock = DockStyle.Top;
            header.Height = Dpi.Px(28);
            pageTask.Controls.Add(header);

            board = new BoardList();
            board.Dock = DockStyle.Fill;
            for (int ci = 0; ci < colTitles.Length; ci++)
                board.Columns.Add(colTitles[ci], colWidths[ci]);
            board.DoubleClick += delegate { OpenWhere(); };
            board.MouseClick += delegate (object s, MouseEventArgs e)
            {
                ListViewHitTestInfo hit = board.HitTest(e.Location);
                if (hit.Item == null || hit.SubItem == null) return;
                Ticket tk = hit.Item.Tag as Ticket;
                if (tk == null) return;
                if (e.Button == MouseButtons.Left && hit.SubItem == hit.Item.SubItems[4]) CopyWhere();
                else if (e.Button == MouseButtons.Right) RowMenu(tk);
            };
            board.Resize += delegate { FitColumns(); };
            boardTip = new BoardTipForm();
            board.MouseMove += delegate (object s, MouseEventArgs e) { ShowBoardTip(e.Location); };
            board.MouseLeave += delegate { HideBoardTip(); };
            // 提示窗是 TopMost：最小化、失焦、滚轮、点击、键盘、主窗移动都要收，
            // 否则会盖在别的窗口上（DeepSeek 122 的 P3-1）
            board.Scrolled += delegate { SuppressBoardTip(); };
            board.MouseDown += delegate { SuppressBoardTip(); };
            board.KeyDown += delegate { SuppressBoardTip(); };
            board.Leave += delegate { HideBoardTip(); };
            Deactivate += delegate { SuppressBoardTip(); };
            Resize += delegate { SuppressBoardTip(); };
            Move += delegate { SuppressBoardTip(); };
            // Esc 收提示：看板没焦点时也要管用（DeepSeek 123 的 P3-2）
            KeyPreview = true;
            KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Escape) return;
                HideBoardTip();
                if (boardFilter != "全部" || (boardSearch != null && boardSearch.Text.Length > 0))
                {
                    ResetBoardFilters();
                    FillBoard();
                }
            };
            pageTask.Controls.Add(board);
            board.BringToFront();

            Panel boardPad = new Panel();
            boardPad.Dock = DockStyle.Fill;
            boardPad.BackColor = Theme.White;
            boardPad.Padding = Dpi.Pad(14, 44, 14, 10);
            grid.Controls.Add(pageTask, 0, 3);

            // 工作区页
            pageWs = new Panel();
            pageWs.Dock = DockStyle.Fill;
            pageWs.BackColor = Theme.White;
            pageWs.Visible = false;
            pageWs.Paint += delegate (object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, pageWs.Width - 1, pageWs.Height - 1);
                Theme.Fill(e.Graphics, r, Dpi.Px(12), Theme.White);
                Theme.Stroke(e.Graphics, r, Dpi.Px(12), Theme.Line, 1f);
            };

            lblWsName = new Label();
            lblWsName.Font = Theme.FTitle;
            lblWsName.ForeColor = Theme.Ink;
            lblWsName.AutoSize = true;
            lblWsName.BackColor = Theme.White;
            lblWsName.Location = Dpi.Pt(20, 20);
            pageWs.Controls.Add(lblWsName);

            lblWsPath = new Label();
            lblWsPath.Font = Theme.FSmall;
            lblWsPath.ForeColor = Theme.Sub;
            lblWsPath.AutoSize = false;
            lblWsPath.BackColor = Theme.White;
            lblWsPath.Size = Dpi.Sz(900, 22);
            lblWsPath.Location = Dpi.Pt(22, 58);
            pageWs.Controls.Add(lblWsPath);

            Label wsHint = new Label();
            wsHint.Name = "wsHint";
            wsHint.Font = Theme.FBody;
            wsHint.ForeColor = Theme.Muted;
            wsHint.AutoSize = false;
            wsHint.BackColor = Theme.White;
            wsHint.Size = Dpi.Sz(900, 24);
            wsHint.Location = Dpi.Pt(22, 96);
            wsHint.Text = "这个工作区还是空的。";
            pageWs.Controls.Add(wsHint);

            // 没有任务时，给一个唯一的、显眼的动作
            SoftButton newTaskBig = new SoftButton();
            newTaskBig.Kind = SoftKind.Primary;
            newTaskBig.Text = "建第一个任务";
            newTaskBig.Size = Dpi.Sz(168, 40);
            newTaskBig.Location = Dpi.Pt(24, 150);
            newTaskBig.Click += delegate { NewTask(null); };
            pageWs.Controls.Add(newTaskBig);
            btnNewTaskBig = newTaskBig;

            Label emptyHint = new Label();
            emptyHint.Name = "emptyHint";
            emptyHint.Font = Dpi.F(10f, FontStyle.Regular);
            emptyHint.ForeColor = Theme.Muted;
            emptyHint.TextAlign = ContentAlignment.MiddleCenter;
            emptyHint.AutoSize = false;
            emptyHint.BackColor = Theme.White;
            emptyHint.Dock = DockStyle.Fill;
            emptyHint.Text = "这个任务还没有工单。\r\n工单＝一件活，写在 .md 里；点「叫主管」，把口令粘给选定的 AI，再告诉它要做什么。";
            pageTask.Controls.Add(emptyHint);
            emptyHint.BringToFront();

            grid.Controls.Add(pageWs, 0, 3);

            // 底部
            footerHost = new Panel();
            footerHost.Dock = DockStyle.Fill;
            footerHost.BackColor = Theme.Bg;

            // 「打开文件夹」右键和侧栏都有，这里不再放第二个按钮

            // 底部整行让给任务区：「收旧条」低频，挪进任务右键菜单



            grid.Controls.Add(footerHost, 0, 4);

            // 状态 + 署名
            statusPanel = new Panel();
            Panel status = statusPanel;
            status.Dock = DockStyle.Fill;
            status.BackColor = Theme.Bg;

            lblStatus = new Label();
            lblStatus.Font = Theme.FSmall;
            lblStatus.ForeColor = Theme.Sub;
            lblStatus.AutoSize = false;
            lblStatus.BackColor = Theme.Bg;
            lblStatus.Size = Dpi.Sz(300, 20);
            lblStatus.Location = Dpi.Pt(2, 2);
            status.Controls.Add(lblStatus);

            lblCount = new Label();
            lblCount.Font = Theme.FSmall;
            lblCount.ForeColor = Theme.Muted;
            lblCount.AutoSize = false;
            lblCount.TextAlign = ContentAlignment.MiddleRight;
            lblCount.BackColor = Theme.Bg;
            lblCount.Size = Dpi.Sz(500, 20);
            lblCount.Location = Dpi.Pt(600, 2);
            status.Controls.Add(lblCount);

            lblCredit = new Label();
            lblCredit.Text = Brand.Copyright + "　·　" + Brand.Credit + "　·　" +
                             Brand.Disclaimer + "　·　点此看完整免责";
            lblCredit.Font = Theme.FTiny;
            lblCredit.ForeColor = Theme.Muted;
            lblCredit.AutoSize = false;
            lblCredit.BackColor = Theme.Bg;
            lblCredit.Size = Dpi.Sz(1100, 18);
            lblCredit.Location = Dpi.Pt(2, 22);
            lblCredit.TextAlign = ContentAlignment.MiddleLeft;
            lblCredit.Cursor = Cursors.Hand;
            lblCredit.Click += delegate { ShowLegal(); };
            status.Controls.Add(lblCredit);

            // 状态栏宽度跟着窗口走：左侧提示占剩余宽度，右侧计数贴右；权责行也在这里排版。
            // 只注册这一段，避免旧的 Resize 回调在极窄窗口把 lblCount 写成负坐标（Gemini 复核 P4）。
            EventHandler fitStatus = delegate
            {
                if (lblStatus == null || lblCount == null) return;
                int cw = Math.Min(Dpi.Px(500), Math.Max(Dpi.Px(160), status.Width / 2));
                lblCount.Width = cw;
                lblCount.Left = Math.Max(0, status.Width - cw - Dpi.Px(2));
                lblCount.Top = Dpi.Px(2);
                lblStatus.Width = Math.Max(Dpi.Px(80), lblCount.Left - lblStatus.Left - Dpi.Px(6));
                if (lblCredit != null)
                {
                    lblCredit.Location = new Point(Dpi.Px(2), Dpi.Px(22));
                    lblCredit.Size = new Size(Math.Max(Dpi.Px(200), status.Width - Dpi.Px(4)), Dpi.Px(18));
                }
            };
            status.Resize += fitStatus;
            fitStatus(status, EventArgs.Empty);

            // 权责只占窗口最底下这一条，不跟内容抢高度
            status.Dock = DockStyle.Fill;
            grid.Controls.Add(status, 0, 5);

            // 底栏只放一行缩写；点一下看完整六行

            // 预览模式下的返回出口
            SoftButton exitPrev = new SoftButton();
            exitPrev.Kind = SoftKind.Ghost;
            exitPrev.Text = "退出试玩";
            exitPrev.Size = Dpi.Sz(96, 30);
            exitPrev.Location = Dpi.Pt(20, 12);
            exitPrev.Visible = false;
            exitPrev.Click += delegate { ExitPreview(); };
            pageWelcome.Controls.Add(exitPrev);
            btnExitPreview = exitPrev;

            pageWelcome.Dock = DockStyle.Fill;
            content.Controls.Add(pageWelcome);
            pageWelcome.BringToFront();

            Controls.Add(content);
            Controls.Add(sideSplit);
            Controls.Add(side);
        }

        // 看板顶部：筛选页签 + 搜索框。跟标题同一行，窄窗时先收起右侧提示。
        void BuildBoardTools()
        {
            string[] names = new string[] { "全部", "进行中", "要看一下", "待转告" };
            int[] widths = new int[] { 46, 62, 76, 62 };
            int x = 18;    // 第二行，从标题左边对齐
            for (int i = 0; i < names.Length; i++)
            {
                SoftButton b = new SoftButton();
                b.Text = names[i];
                b.Font = Theme.FSmall;
                b.Kind = SoftKind.Ghost;
                b.Size = Dpi.Sz(widths[i], 22);
                b.Location = Dpi.Pt(x, 46);
                string name = names[i];
                b.Click += delegate { SetBoardFilter(name); };
                pageTask.Controls.Add(b);
                boardTabs.Add(b);
                x += widths[i] + 4;
            }
            SetBoardFilter("全部");

            boardSearch = new TextBox();
            boardSearch.BorderStyle = BorderStyle.FixedSingle;
            boardSearch.Font = Theme.FSmall;
            boardSearch.ForeColor = Theme.Ink;
            boardSearch.BackColor = Theme.White;
            boardSearch.Size = Dpi.Sz(150, 24);
            boardSearch.Location = Dpi.Pt(600, 45);
            boardSearch.HandleCreated += delegate
            {
                try { SendMessage(boardSearch.Handle, 0x1501, (IntPtr)1, "搜编号 / 标题 / 派单人"); }
                catch { }
            };
            boardSearch.TextChanged += delegate
            {
                if (boardSearchTimer == null)
                {
                    boardSearchTimer = new Timer();
                    boardSearchTimer.Interval = 250;
                    boardSearchTimer.Tick += delegate
                    {
                        boardSearchTimer.Stop();
                        FillBoard();
                    };
                }
                boardSearchTimer.Stop();
                boardSearchTimer.Start();
            };
            boardSearch.KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Escape) return;
                boardSearch.Text = "";
                e.SuppressKeyPress = true;
            };
            pageTask.Controls.Add(boardSearch);

            boardClear = new SoftButton();
            boardClear.Kind = SoftKind.Ghost;
            boardClear.Text = "清空";
            boardClear.Font = Theme.FSmall;
            boardClear.Size = Dpi.Sz(46, 22);
            boardClear.Enabled = false;
            boardClear.Click += delegate
            {
                ResetBoardFilters();
                FillBoard();
            };
            pageTask.Controls.Add(boardClear);
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageW")]
        static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr wParam, string text);

        void LayoutBoardTop()
        {
            if (boardHint == null || boardSearch == null) return;
            int w = pageTask.ClientSize.Width;
            boardHint.Visible = true;
            int right = w - Dpi.Px(18);
            boardHint.Location = new Point(right - boardHint.Width, Dpi.Px(16));
            if (boardClear != null)
            {
                boardClear.Location = new Point(right - boardClear.Width, Dpi.Px(45));
                right = boardClear.Left - Dpi.Px(6);
            }
            boardSearch.Location = new Point(right - boardSearch.Width, Dpi.Px(45));
        }

        void SetBoardFilter(string name)
        {
            boardFilter = name;
            foreach (SoftButton b in boardTabs)
            {
                b.Kind = b.Text == name ? SoftKind.Primary : SoftKind.Ghost;
                b.Invalidate();
            }
            if (board != null) FillBoard();
        }

        // 切任务/工作区、或按 Esc：回到「全部」并清空搜索
        void ResetBoardFilters()
        {
            boardFilter = "全部";
            if (boardSearchTimer != null) boardSearchTimer.Stop();
            if (boardSearch != null && boardSearch.Text.Length > 0) boardSearch.Text = "";
            if (boardSearchTimer != null) boardSearchTimer.Stop();
            foreach (SoftButton b in boardTabs)
            {
                b.Kind = b.Text == "全部" ? SoftKind.Primary : SoftKind.Ghost;
                b.Invalidate();
            }
        }

        void ShowLegal()
        {
            MessageBox.Show(this, Brand.Legal, "版权与免责",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
