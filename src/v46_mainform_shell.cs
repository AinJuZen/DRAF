// 严父 DRAF · 主窗托盘、轮询与生命周期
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
        void ShowSettings()
        {
            using (SettingsForm f = new SettingsForm()) f.ShowDialog(this);
            ApplySwitches();

        }
        void ShowHelp()
        {
            using (HelpForm f = new HelpForm()) f.ShowDialog(this);
        }

        // ---------- 托盘 / 浮窗 ----------

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool DestroyIcon(IntPtr hIcon);

        // 自己画个托盘图标：16×16，暗底 + 一个「严」字块
        static Icon MakeTrayIcon()
        {
            using (Bitmap bmp = new Bitmap(16, 16))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    using (SolidBrush bg = new SolidBrush(Color.FromArgb(196, 60, 48)))
                        g.FillRectangle(bg, 0, 0, 16, 16);
                    using (SolidBrush fg = new SolidBrush(Color.White))
                    using (Font f = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (StringFormat sf = new StringFormat())
                    {
                        sf.Alignment = StringAlignment.Center;
                        sf.LineAlignment = StringAlignment.Center;
                        g.DrawString("严", f, fg, new RectangleF(0, 0, 16, 16), sf);
                    }
                }
                IntPtr h = bmp.GetHicon();
                try
                {
                    using (Icon tmp = Icon.FromHandle(h))
                        return (Icon)tmp.Clone();
                }
                finally
                {
                    DestroyIcon(h);
                }
            }
        }

        void BuildTray()
        {
            tray = new NotifyIcon();
            tray.Text = Brand.Name + " v" + Brand.DisplayVersion;
            // 图标必须非空，否则托盘一个都不显示，而且不报错
            // 记录托盘图标归属：MakeTrayIcon() 克隆出的副本归本窗体释放，窗体共享 Icon 不可释放
            trayIconOwned = false;
            try { if (Icon != null) tray.Icon = Icon; else { tray.Icon = MakeTrayIcon(); trayIconOwned = true; } }
            catch { try { tray.Icon = MakeTrayIcon(); trayIconOwned = true; } catch { tray.Icon = SystemIcons.Application; } }
            tray.Visible = true;
            // 托盘和球用同一份菜单内容，不许两边不一样。
            // 托盘这份常驻，Opening 时清空重填：不在右键事件里换菜单，更不同步 Dispose。
            // （同步 Dispose 会销毁正在弹出的菜单导致右键失效，因此延迟释放）
            ContextMenuStrip trayMenu = new ContextMenuStrip();
            trayMenu.ShowImageMargin = false;
            // 先填一份：空菜单第一次 Show 会被量成 0 尺寸，右键看着像没反应（本机实测）
            FillMainMenu(trayMenu);
            trayMenu.Opening += delegate
            {
                ToolStripItem[] old = new ToolStripItem[trayMenu.Items.Count];
                trayMenu.Items.CopyTo(old, 0);
                trayMenu.Items.Clear();
                foreach (ToolStripItem it in old) { try { it.Dispose(); } catch { } }
                FillMainMenu(trayMenu);
            };
            tray.ContextMenuStrip = trayMenu;
            tray.DoubleClick += delegate { ShowMain(); };

            // 记一笔：托盘到底注册上没有，出问题好查
            Program.Log("启动 pid=" + Process.GetCurrentProcess().Id +
                "  托盘可见=" + tray.Visible +
                "  图标=" + (tray.Icon == null ? "空" : "有") +
                "  exe=" + Application.ExecutablePath);
        }

        // 拆托盘的统一路径：先摘除并释放菜单（NotifyIcon.Dispose 不会自动释放 ContextMenuStrip）；
        //           自己克隆的 Icon 也要释放；窗体共享的 Icon 不能碰。
        void DisposeTray()
        {
            if (tray == null) return;
            try
            {
                tray.Visible = false;
                ContextMenuStrip cm = tray.ContextMenuStrip;
                tray.ContextMenuStrip = null;
                if (cm != null) { try { cm.Dispose(); } catch { } }
                Icon ti = tray.Icon;
                tray.Icon = null;
                tray.Dispose();
                if (trayIconOwned && ti != null) { try { ti.Dispose(); } catch { } }
            }
            catch { }
            tray = null;
            trayIconOwned = false;
        }

        // 球按需创建：开关一开就得能出来，不能只改 Visible
        void EnsureBall()
        {
            if (ball == null)
            {
                ball = new FloatingBall();
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                int bw = Dpi.Px(FloatingBall.BallSize + 8);
                int bh = Dpi.Px(FloatingBall.BallSize + FloatingBall.BallTop);
                int bx, by;
                string sx = Cfg.Get("ball_x", ""), sy = Cfg.Get("ball_y", "");
                if (sx.Length > 0 && sy.Length > 0)
                {
                    int.TryParse(sx, out bx); int.TryParse(sy, out by);
                    // 保存点在副屏就按副屏夹边，别每次开程序都把球拽回主屏
                    wa = Screen.FromPoint(new Point(bx, by)).WorkingArea;
                }
                else
                {
                    bx = wa.Right - Dpi.Px(24) - bw;
                    by = wa.Bottom - Dpi.Px(24) - bh;
                }
                // 兜底夹紧四边坐标，防止悬浮球停留在屏幕可视区之外
                if (bx < wa.Left) bx = wa.Left + Dpi.Px(8);
                if (by < wa.Top) by = wa.Top + Dpi.Px(8);
                if (bx + bw > wa.Right) bx = wa.Right - bw;
                if (by + bh > wa.Bottom) by = wa.Bottom - bh;
                ball.Location = new Point(bx, by);
                ball.Clicked = delegate { ShowMain(); };
                ball.Hovered = delegate { BallHover(); };
                ball.MenuFactory = delegate { return BuildMainMenu(); };
                ball.Dragging = delegate
                {
                    if (bubble != null && bubble.Visible) bubble.Follow(ball.BallScreenBounds);
                };
                ball.Moved = delegate
                {
                    ClampBall();
                    if (!previewMode)
                    {
                        Cfg.Set("ball_x", ball.Left.ToString());
                        Cfg.Set("ball_y", ball.Top.ToString());
                    }
                };
            }
            if (bubble == null) bubble = new Bubble();
            if (!ball.Visible) ball.Show();
        }

        void ClampBall()
        {
            if (ball == null) return;
            Rectangle wa = Screen.FromControl(ball).WorkingArea;
            int x = Math.Max(wa.Left, Math.Min(ball.Left, wa.Right - ball.Width));
            int y = Math.Max(wa.Top, Math.Min(ball.Top, wa.Bottom - ball.Height));
            if (x != ball.Left || y != ball.Top) ball.Location = new Point(x, y);
            if (bubble != null && bubble.Visible) bubble.Follow(ball.BallScreenBounds);
        }

        void ResetBallPosition()
        {
            if (!previewMode) Cfg.Set("float", "1");
            EnsureBall();
            if (ball == null) return;
            Rectangle wa = Screen.FromControl(ball).WorkingArea;
            int bw = Dpi.Px(FloatingBall.BallSize + 8);
            int bh = Dpi.Px(FloatingBall.BallSize + FloatingBall.BallTop);
            ball.Location = new Point(wa.Right - Dpi.Px(24) - bw, wa.Bottom - Dpi.Px(24) - bh);
            if (bubble != null && bubble.Visible) bubble.Follow(ball.BallScreenBounds);
            if (!previewMode)
            {
                Cfg.Set("ball_x", ball.Left.ToString());
                Cfg.Set("ball_y", ball.Top.ToString());
            }
            if (!ball.Visible) ball.Show();
        }

        void BuildFloat()
        {
            if (Cfg.Get("float", "1") != "0") EnsureBall();

            // 自愈：托盘图标没注册上就重建一次（托盘空着等于失联）
            healTray = new Timer();
            healTray.Interval = 3000;
            healTray.Tick += delegate
            {
                healTray.Stop();
                if (tray == null || !tray.Visible)
                {
                    DisposeTray();   // 统一释放旧菜单与克隆图标
                    BuildTray();
                }
            };
            healTray.Start();

            // 自愈：三秒后如果开关是开的、球却不在，就补出来（防止被系统吞掉）
            heal = new Timer();
            heal.Interval = 3000;
            heal.Tick += delegate
            {
                heal.Stop();
                if (Cfg.Get("float", "1") == "0") return;
                if (ball == null || !ball.Visible) EnsureBall();
            };
            heal.Start();

            watch = new Timer();
            int pollSec = EffectivePollSeconds();
            watch.Interval = pollSec * 1000;
            Program.Log("轮询间隔 " + pollSec + " 秒" + (IsNetworkWs() ? "（网络盘）" : ""));
            // 注意：窗口收进托盘时也要扫，否则「交了活」永远发现不了，气泡也就永远不弹
            watch.Tick += delegate { CheckPendingWorkspace(); StartBackgroundScan(false); };
            watch.Start();
        }

        bool IsNetworkWs()
        {
            // 任一个工作区在网络盘上，就说明扫描可能被 SMB 拖慢，轮询压到 5 秒
            foreach (Workspace w in workspaces)
                if (w != null && !w.Hidden && !string.IsNullOrEmpty(w.Path) && Fs.IsNetworkPath(w.Path))
                    return true;
            return ws != null && Fs.IsNetworkPath(ws.Path);
        }

        int PollBaseSeconds()
        {
            int pollSec = 15;
            int.TryParse(Cfg.Get("poll", "15"), out pollSec);
            if (pollSec < 5) pollSec = 5;
            if (pollSec > 600) pollSec = 600;
            return pollSec;
        }

        // 网络盘不挂 watcher：基础轮询不低于 15 秒，别把共享盘压满
        int EffectivePollSeconds()
        {
            int s = PollBaseSeconds();
            if (IsNetworkWs() && s < 15) s = 15;
            return s;
        }

        void ApplyPollInterval()
        {
            if (watch == null) return;
            int s = EffectivePollSeconds();
            watch.Interval = s * 1000;
            Program.Log("轮询间隔 " + s + " 秒" + (IsNetworkWs() ? "（网络盘）" : ""));
        }

        // 球右键：v4 那套搬回来
        // 浮窗显示/隐藏：托盘和球都能切，切完记住
        void ToggleFloat()
        {
            bool on = Cfg.Get("float", "1") != "0";
            SetCfgSafe("float", on ? "0" : "1");
            ApplySwitches();
        }

        // 菜单内容单独一段：托盘那份常驻、Opening 时重填；球每次新建一份
        void FillMainMenu(ContextMenuStrip m)
        {
            m.Items.Add("打开严父", null, delegate { ShowMain(); });
            m.Items.Add("叫主管", null, delegate { CallFather(); });
            m.Items.Add("设置", null, delegate { ShowSettings(); });
            m.Items.Add("使用说明", null, delegate { ShowHelp(); });

            ToolStripMenuItem wsMenu = new ToolStripMenuItem("切换工作区");
            foreach (Workspace x in workspaces)
            {
                if (x.Hidden) continue;
                Workspace captured = x;
                wsMenu.DropDownItems.Add(x.Name, null, delegate { LoadWorkspace(captured.Path); ShowMain(); });
            }
            if (wsMenu.DropDownItems.Count == 0) wsMenu.Enabled = false;
            m.Items.Add(wsMenu);

            m.Items.Add(new ToolStripSeparator());
            bool floatOn = Cfg.Get("float", "1") != "0";
            m.Items.Add(floatOn ? "隐藏浮窗" : "打开浮窗", null, delegate { ToggleFloat(); });
            m.Items.Add("把球放回右下角", null, delegate { ResetBallPosition(); });
            m.Items.Add("退出", null, delegate { Quit(); });
        }

        // 浮球/其它地方每次要用一份新菜单时走这里
        ContextMenuStrip BuildMainMenu()
        {
            ContextMenuStrip m = new ContextMenuStrip();
            m.ShowImageMargin = false;
            FillMainMenu(m);
            return m;
        }

        // 悬停/新交活时说话
        // 设置里三个开关立即生效
        public void ApplySwitches()
        {
            // 兼容 v4 的旧键名 float_ball；预览模式只读不写
            if (Cfg.Get("float", "") == "" && Cfg.Get("float_ball", "") != "")
            {
                if (!previewMode) Cfg.Set("float", Cfg.Get("float_ball", "1"));
            }
            bool floatOn = Cfg.Get("float", "1") != "0";
            Program.Log("ApplySwitches: 浮窗=" + floatOn + " 窗口可见=" + Visible +
                        " 球=" + (ball == null ? "无" : ball.Visible.ToString()) +
                        " 气泡=" + (bubble == null ? "无" : "有"));
            if (floatOn) EnsureBall();
            else if (ball != null)
            {
                ball.Visible = false;
                // 球藏了，常驻气泡不能留在桌面（sticky 气泡不会自己消失）
                if (bubble != null) bubble.Hide();
            }

            bool bubbleOn = bubbleTest || Cfg.Get("bubble", "1") != "0";
            if (!bubbleOn)
            {
                if (bubble != null) bubble.Hide();
                return;
            }
            RefreshBubble();
        }

        DateTime eventUntil;   // 事件气泡显示到什么时候；过了这个点才允许常驻刷新

        // 「气泡提示」开着：进度气泡常驻；关着：什么都不显示
        void RefreshBubble()
        {
            if (DateTime.Now < eventUntil) return;   // 事件气泡优先，别抢它的场
            if (bubble == null || ball == null) return;
            if (!ball.Visible) { bubble.Hide(); return; }
            if (Cfg.Get("bubble", "1") == "0") { bubble.Hide(); return; }
            // 勾了就常驻：窗口开没开都挂，不再看 Visible

            string a, b;
            BuildProgress(out a, out b);
            // 常驻只占一行：把「任务名」和「进度」用中点连起来，别占两行桌面
            string one = (b.Length > 0 && b != "这里还是空的") ? a + " · " + b : a;
            bubble.ShowText(one, "", ball.BallScreenBounds, true, null);
        }

        // 有事件：弹 5 秒，然后回到常驻进度（开关开着的话）
        void FlashBubble(string a, string b)
        {
            if (bubble == null || ball == null || !ball.Visible) return;
            bool on = Cfg.Get("bubble", "1") != "0";
            if (!on) return;

            eventUntil = DateTime.Now.AddSeconds(5);
            bubble.ShowText(a, b, ball.BallScreenBounds, false, delegate
            {
                eventUntil = DateTime.MinValue;
                bool still = Cfg.Get("bubble", "1") != "0";
                if (still) RefreshBubble();
                else bubble.Hide();
            });

            if (Cfg.Get("sound", "1") != "0")
            {
                Chime.Play();
            }
        }

        // 气泡文字：七种状态，每种一句话，不许自相矛盾
        //   1 没有工作区
        //   2 有工作区、没任务
        //   3 有工作区、有任务（N 个）
        //   4 在任务里、还没选主管
        //   5 有主管、还没派活
        //   6 有主管、有活在等（可能还有已交）
        //   7 有主管、全交完了
        // 跨工作区汇总：谁在跑、几件在等
        void SurveyAll(out int wsBusy, out int taskBusy, out int pendingAll, out int doneAll)
        {
            wsBusy = 0; taskBusy = 0; pendingAll = 0; doneAll = 0;
            Desk.Snapshot s = snapshot;
            if (s == null) return;
            HashSet<string> busyWs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Desk.SnapshotTask st in s.Tasks)
            {
                if (st.Pending > 0) { taskBusy++; pendingAll += st.Pending; busyWs.Add(st.WorkspacePath); }
                doneAll += st.Done;
            }
            wsBusy = busyWs.Count;
        }

        // 后台扫盘：只碰纯数据；结果回 UI 线程发布
        void StartBackgroundScan(bool force)
        {
            if (scanning)
            {
                // 手动点「重新检测」被拒时要说一声，别让状态栏一直挂着「正在刷新…」
                if (force) SetStatusNotice("上一次扫描还卡着（可能是网络盘或本地目录被占用），这次先跳过；要等它恢复后才继续");
                return;
            }
            if (!force && DateTime.Now < scanCooldownUntil)
            {
                Program.LogEvery("scan-cooldown", "上一轮扫描超时，冷却中，先不重扫", 60);
                return;
            }
            // 硬上限：只由 worker 返回递减，切工作区交回令牌也绕不过去，
            // 防止死盘上反复切工作区无限叠线程
            if (System.Threading.Interlocked.Increment(ref scanWorkers) > 4)
            {
                System.Threading.Interlocked.Decrement(ref scanWorkers);
                Program.LogEvery("scan-workers", "已卡住 4 条扫描线程（要等系统网络超时才恢复），先不新开", 60);
                if (force) SetStatusNotice("已卡住 4 条扫描线程（可能是网络盘或本地目录被占用），要等系统超时后才恢复");
                return;
            }
            // 看门狗只作废结果、杀不掉线程：反复切工作区时给个并发上限，别在死盘上越叠越多
            if (System.Threading.Interlocked.Increment(ref scanLive) > 2)
            {
                System.Threading.Interlocked.Decrement(ref scanLive);
                System.Threading.Interlocked.Decrement(ref scanWorkers);
                Program.LogEvery("scan-live", "已有 2 个扫描线程没返回，先不新开（网络盘或本地目录被占用？）", 60);
                // 手动点「重新检测」被拒时要说一声，别让用户以为按钮坏了
                if (force) SetStatusNotice("上一次扫描还卡着（可能是网络盘或本地目录被占用），这次先跳过；要等它恢复后才继续");
                return;
            }
            scanning = true;
            scanStarted = true;
            scanTimedOut = false;
            int run = ++scanRunId;
            int epoch = scanEpoch;
            int[] ticket = new int[] { 1 };   // 名额只释放一次：看门狗/worker/切工作区谁先到谁释放
            scanTicket = ticket;
            List<string> paths = new List<string>();
            foreach (Workspace w in workspaces) paths.Add(w.Path);
            string[] args = paths.ToArray();
            System.Threading.Timer wd = StartScanWatchdog(run, ticket);
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    Desk.Snapshot s = null;
                    try
                    {
                        if (force) Scanner.InvalidateScanCache();
                        Stopwatch sw = Stopwatch.StartNew();
                        s = Desk.BuildSnapshot(args);
                        sw.Stop();
                        if (Cfg.Get("perf_log", "0") == "1")
                            Program.Log("后台快照 " + sw.ElapsedMilliseconds + " ms（" + args.Length + " 个工作区）");
                    }
                    catch (Exception ex) { Program.Log("后台扫描失败：" + ex.Message); }
                    try
                    {
                        if (run != scanRunId) return;   // 已超时作废：不碰状态、不发布旧结果
                        if (IsDisposed || !IsHandleCreated) { scanning = false; return; }
                        BeginInvoke((MethodInvoker)delegate
                        {
                            if (run != scanRunId) return;
                            scanning = false;
                            if (s == null)
                            {
                                SetStatusNotice("这一轮扫描没跑起来，详情看运行日志");
                                return;
                            }
                            if (epoch != scanEpoch) { StartBackgroundScan(false); return; }
                            // 已经缺了一轮：内容没变也要再发布一次，让防抖计数能走到第二轮
                            bool needSecondLook = taskMissRounds == 1 || wsMissRounds == 1;
                            if (!force && snapshot != null && snapshot.Signature == s.Signature && !needSecondLook) return;
                            ApplySnapshot(s);
                        });
                    }
                    catch { if (run == scanRunId) scanning = false; }
                }
                finally
                {
                    try { if (wd != null) wd.Dispose(); } catch { }   // 扫完了就把看门狗撤掉，别留睡着的定时器
                    ReleaseScanTicket(ticket);
                    System.Threading.Interlocked.Decrement(ref scanWorkers);
                }
            });
        }

        // BuildSnapshot 里可能卡在不可达网络盘的目录枚举上，Sleep 也中断不了它。
        // 超时后把这一轮作废（run++），放行下一轮，并冷却 60 秒防线程堆积。
        // 用一次性 System.Threading.Timer，扫完由 worker 在 finally 里撤掉，不占着池线程睡觉。
        System.Threading.Timer StartScanWatchdog(int run, int[] ticket)
        {
            System.Threading.Timer wd = null;
            wd = new System.Threading.Timer(delegate(object state)
            {
                try { wd.Dispose(); } catch { }
                if (IsDisposed || !IsHandleCreated) return;
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        if (run != scanRunId || !scanning) return;
                        scanRunId++;
                        scanning = false;
                        // 超时作废的轮次不再占并发名额：死盘线程可以继续卡着，但别堵死后续扫描
                        ReleaseScanTicket(ticket);
                        scanTimedOut = true;
                        scanCooldownUntil = DateTime.Now.AddSeconds(60);
                        Program.Log("后台扫描超过 30 秒，已放弃这一轮；60 秒内先不重扫（网络盘或本地目录被占用？）");
                        // 首轮就超时时看板可能是空的，界面上得说一句
                        if (!IsDisposed) SetStatusNotice("扫描超时（可能是网络盘或本地目录被占用），60 秒后自动重试");
                    });
                }
                catch { }
            }, null, 30000, System.Threading.Timeout.Infinite);
            return wd;
        }

        // 切工作区/任务时作废旧轮次，并清掉超时冷却
        void ResetScanGate()
        {
            scanRunId++;
            scanning = false;
            // 切工作区也让旧轮次把名额交出来：死盘线程卡着不等它返回
            ReleaseScanTicket(scanTicket);
            scanTicket = null;
            scanCooldownUntil = DateTime.MinValue;
            scanTimedOut = false;
        }

        // 名额只释放一次：超时、worker 返回、切工作区三条路谁先到谁算
        void ReleaseScanTicket(int[] ticket)
        {
            if (ticket == null) return;
            if (System.Threading.Interlocked.Exchange(ref ticket[0], 0) == 1)
                System.Threading.Interlocked.Decrement(ref scanLive);
        }

        // 本地盘监听：AI 刚把回执写进 outbox 就扫，不用干等轮询。
        // 网络盘/缓冲区溢出/无权限时不硬撑，轮询兜底。
        void ArmFsWatcher()
        {
            DisarmFsWatcher();
            int armed = 0, network = 0;
            bool anyError = false;
            foreach (Workspace w in workspaces)
            {
                if (w == null || w.Hidden || string.IsNullOrEmpty(w.Path)) continue;
                // 不在调用线程 Directory.Exists：死共享上会卡 UI；TryArmFsWatch 自己会兜异常
                if (Fs.IsNetworkPath(w.Path)) { network++; continue; }
                if (TryArmFsWatch(w)) armed++;
                else
                {
                    anyError = true;
                    // 首次挂不上也进重挂队列，别等用户切工作区
                    if (!fsRetryPaths.Contains(w.Path)) fsRetryPaths.Add(w.Path);
                }
            }
            fsDegraded = anyError;
            ScheduleFsRetry();
            if (armed > 0)
                Program.Log("文件监听：" + armed + " 个工作区" + (network > 0 ? "（" + network + " 个网络盘走轮询）" : ""));
            else if (network > 0)
            {
                Program.Log("网络盘不挂实时监听，走轮询");
                ApplyPollInterval();
            }
        }

        // 单个工作区挂监听：一个盘出错只影响它自己，不把正常的盘一起卸掉
        bool TryArmFsWatch(Workspace w)
        {
            string path = w.Path, name = w.Name;
            FileSystemWatcher fw = null;
            try
            {
                fw = new FileSystemWatcher(path);
                fw.IncludeSubdirectories = true;
                fw.NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName |
                                  NotifyFilters.LastWrite | NotifyFilters.Size;
                fw.InternalBufferSize = 64 * 1024;
                FileSystemEventHandler changed = delegate (object s, FileSystemEventArgs e)
                {
                    if (IsSelfWrite(e.FullPath)) return;
                    QueueFsScan();
                };
                fw.Created += changed;
                fw.Changed += changed;
                fw.Deleted += changed;
                fw.Renamed += delegate (object s, RenamedEventArgs e)
                {
                    if (!IsSelfWrite(e.FullPath)) QueueFsScan();
                };
                fw.Error += delegate
                {
                    fsDegraded = true;
                    Program.LogEvery("fs-watch|" + path, "文件监听中断，10 秒后单独重挂「" + name + "」，期间靠轮询兜底", 60);
                    QueueFsRearmOne(fw);
                };
                fw.EnableRaisingEvents = true;
                fsWatches.Add(fw);
                fsWatchPaths.Add(path);
                return true;
            }
            catch (Exception ex)
            {
                try { if (fw != null) fw.Dispose(); } catch { }
                Program.LogEvery("fs-arm|" + path, "文件监听开不了（" + name + "）：" + ex.Message, 60);
                return false;
            }
        }

        // 程序自己写边车（.yf-status.tsv / .yf-claim.tsv）永远过滤；
        // .tmp / .old 只过滤自己刚写过的，AI 真产出的 .tmp 仍触发刷新
        static bool IsSelfWrite(string path)
        {
            try
            {
                string n = Path.GetFileName(path);
                if (string.IsNullOrEmpty(n)) return false;
                if (n.Equals(".yf-status.tsv", StringComparison.OrdinalIgnoreCase)) return true;
                if (n.Equals(".yf-claim.tsv", StringComparison.OrdinalIgnoreCase)) return true;
                if ((n.Equals("ledger.md", StringComparison.OrdinalIgnoreCase) ||
                     n.Equals("index.md", StringComparison.OrdinalIgnoreCase) ||
                     n.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase) ||
                     n.EndsWith(".old", StringComparison.OrdinalIgnoreCase)) &&
                    Fs.IsRecentSelfWrite(path)) return true;
                return false;
            }
            catch { return false; }
        }

        // 只重挂出错的那一个工作区：先摘掉它，10 秒后单独补，别的盘继续实时
        void QueueFsRearmOne(FileSystemWatcher fw)
        {
            try
            {
                if (IsDisposed || !IsHandleCreated) return;
                BeginInvoke((MethodInvoker)delegate
                {
                    string path = "";
                    int at = fsWatches.IndexOf(fw);
                    if (at >= 0)
                    {
                        path = fsWatchPaths[at];
                        fsWatches.RemoveAt(at);
                        fsWatchPaths.RemoveAt(at);
                    }
                    try { fw.EnableRaisingEvents = false; fw.Dispose(); } catch { }
                    if (path.Length > 0 && !fsRetryPaths.Contains(path)) fsRetryPaths.Add(path);
                    ScheduleFsRetry();
                });
            }
            catch { }
        }

        void ScheduleFsRetry()
        {
            if (fsRetryPaths.Count == 0) return;
            try
            {
                if (fsRetry == null)
                {
                    fsRetry = new Timer();
                    fsRetry.Interval = 10000;
                    fsRetry.Tick += delegate { fsRetry.Stop(); RetryFsWatches(); };
                }
                fsRetry.Stop();
                fsRetry.Start();
            }
            catch { }
        }

        // 10 秒后只重挂失败的那几个工作区；还没好就继续等下一轮
        void RetryFsWatches()
        {
            List<string> pending = new List<string>(fsRetryPaths);
            fsRetryPaths.Clear();
            foreach (string p in pending)
            {
                Workspace w = Cfg.FindWs(workspaces, p);
                // 同样不在 UI 线程探盘：路径没好就让 TryArmFsWatch 失败后继续排队
                if (w == null || w.Hidden || Fs.IsNetworkPath(p)) continue;
                if (!TryArmFsWatch(w)) fsRetryPaths.Add(p);
            }
            if (fsRetryPaths.Count == 0) fsDegraded = false;
            ScheduleFsRetry();
        }

        void DisarmFsWatcher()
        {
            try
            {
                if (fsRetry != null) fsRetry.Stop();
                fsRetryPaths.Clear();
                foreach (FileSystemWatcher w in fsWatches)
                {
                    try { w.EnableRaisingEvents = false; w.Dispose(); } catch { }
                }
                fsWatches.Clear();
                fsWatchPaths.Clear();
            }
            catch { }
        }

        void QueueFsScan()
        {
            // 合并标志：一次拷贝几千个文件只投递一次 UI，防抖照旧
            if (System.Threading.Interlocked.Exchange(ref fsQueued, 1) == 1) return;
            try
            {
                if (IsDisposed || !IsHandleCreated) { System.Threading.Interlocked.Exchange(ref fsQueued, 0); return; }
                BeginInvoke((MethodInvoker)delegate
                {
                    System.Threading.Interlocked.Exchange(ref fsQueued, 0);
                    if (fsDebounce == null)
                    {
                        fsDebounce = new Timer();
                        fsDebounce.Interval = 500;
                        fsDebounce.Tick += delegate
                        {
                            fsDebounce.Stop();
                            if (scanning) { fsDebounce.Start(); return; }
                            StartBackgroundScan(false);
                        };
                    }
                    fsDebounce.Stop();
                    fsDebounce.Start();
                });
            }
            catch { System.Threading.Interlocked.Exchange(ref fsQueued, 0); }
        }

        void ApplySnapshot(Desk.Snapshot s)
        {
            Stopwatch sw = Stopwatch.StartNew();
            snapshot = s;

            // 归档任务数 / 归档工作区存在性：后台数好、带版本回来合并，UI 线程不再为了这两行去枚举盘
            // （离线共享盘上直接调用 Directory.Exists 会阻塞 UI 线程）
            foreach (Desk.SnapshotArchived sa in s.Archived)
                Desk.MergeArchivedCount(sa.Path, sa.Count, sa.Epoch);
            if (side != null)
            {
                bool rowsStale = false;
                foreach (Desk.SnapshotWorkspace sws in s.Workspaces.Values)
                {
                    bool there;
                    if (!side.PathExistsMap.TryGetValue(sws.Path, out there) || there != sws.Exists)
                        rowsStale = true;
                    side.PathExistsMap[sws.Path] = sws.Exists;
                }
                if (Desk.ArchivedTaskCountSum(workspaces) != side.ArchivedCountShown) rowsStale = true;
                // 任务增删/改名/换主管不会改变 PathExistsMap 和归档数：
                // 单独记一份签名，变了也必须重建侧栏，否则一直是旧列表
                StringBuilder rowSig = new StringBuilder();
                foreach (Desk.SnapshotTask st in s.Tasks)
                    rowSig.Append(st.WorkspacePath).Append('|').Append(st.TaskName)
                          .Append('|').Append(st.TaskPath).Append(';');
                foreach (KeyValuePair<string, string> kv in s.Supervisors)
                    rowSig.Append(kv.Key).Append('=').Append(kv.Value).Append(';');
                string rowsNow = rowSig.ToString();
                if (rowsNow != sideRowsSig) { sideRowsSig = rowsNow; rowsStale = true; }
                if (rowsStale) side.Reload(workspaces, s);
            }

            // 单格扫描异常时不静默显示为“0 张单”，需在状态栏明确提示。
            int scanFailed = 0;
            foreach (Desk.SnapshotTask stx in s.Tasks) if (stx.ScanFailed) scanFailed++;
            if (scanFailed > 0)
                SetStatusNotice("有 " + scanFailed + " 个任务扫描异常，看板可能少单；详情看运行日志");

            // 工作区被外部删除时自动切到可用工作区，避免停留在失效页面。
            // 连续两轮都读不到才切，防盘抖误判。存在性看后台快照，UI 线程不碰盘。
            if (ws != null && !WsExistsIn(s, ws.Path))
            {
                if (++wsMissRounds < 2)
                    Program.Log("工作区这轮没读到，先不退（第 " + wsMissRounds + " 轮）：" + ws.Path);
                else
                {
                    // 盘根还在 = 目录真被删了，摘配置切走；
                    // 盘根不可达视为共享盘掉线/外设休眠/权限变化：只退回页面，不改写配置
                    if (WsDriveOkIn(s, ws.Path)) LeaveMissingWorkspace();
                    else LeaveUnreachableWorkspace();
                    return;
                }
            }
            else wsMissRounds = 0;

            if (task != null)
            {
                List<Ticket> tk;
                if (s.Tickets.TryGetValue(task.Path, out tk))
                {
                    if (readFailNotice) { readFailNotice = false; SetReadFailBanner(false); SetStatus("任务已重新读到", false); }
                    taskMissRounds = 0;
                    tickets = tk;
                    // 台账写盘挪到后台：死盘上写台账会卡界面（Ledger 内部已串行）
                    string ledgerPath = task.Path;
                    // 拷贝一份：界面线程随后可能 tickets.Clear()（预览模式），别让后台遍历撞上
                    List<Ticket> ledgerTickets = new List<Ticket>(tk);
                    long ledgerEpoch = s.Seq;   // 快照创建时刻的号，发布晚也不代表更新
                    System.Threading.ThreadPool.QueueUserWorkItem(delegate
                    {
                        try { Desk.RefreshLedgerAt(ledgerPath, ledgerTickets, ledgerEpoch); }
                        catch (Exception ex) { Program.Log("台账写盘失败：" + ex.Message); }
                    });
                    FillBoard();
                    RefreshFatherCard();
                }
                else if (s.FailedWorkspaces.Contains(ws != null ? ws.Path : ""))
                {
                    // 这一轮目录枚举就失败了，是“没读到”不是“没了”：不计轮次，先不退
                    Program.Log("当前任务这轮没扫到（目录枚举失败），先不退：" + task.Path);
                    if (!readFailNotice)
                    {
                        readFailNotice = true;
                        SetReadFailBanner(true);
                        SetStatus("当前任务读不到（目录被占用或无权限），先保留原样", true);
                    }
                }
                else if (++taskMissRounds < 2)
                {
                    // 偶发读盘抖动或瞬时权限问题可能导致单轮缺任务，连续两轮缺失才退回
                    Program.Log("当前任务这轮没扫到，先不退（第 " + taskMissRounds + " 轮）：" + task.Path);
                }
                else
                {
                    // 连续两轮都没了：退回工作区视图，看板和气泡一起重置
                    LeaveMissingTask();
                }
            }
            else taskMissRounds = 0;
            long boardMs = sw.ElapsedMilliseconds;
            FillCards();
            // 工作区视图没有任务，FillBoard 不会被调用；这里补一次气泡刷新，
            // 确保“N 个任务在跑”计数同步更新
            if (task == null) RefreshBubble();
            if (Cfg.Get("perf_log", "0") == "1")
                Program.Log("快照发布 " + sw.ElapsedMilliseconds + " ms（看板 " + boardMs +
                            " / 卡片 " + (sw.ElapsedMilliseconds - boardMs) + "）");
        }

        // 快照里查工作区状态：查不到就当作“还在”，不因为快照缺项误切
        bool WsExistsIn(Desk.Snapshot s, string path)
        {
            if (s == null || string.IsNullOrEmpty(path)) return true;
            Desk.SnapshotWorkspace w;
            if (!s.Workspaces.TryGetValue(path, out w)) return true;
            return w.Exists;
        }

        bool WsDriveOkIn(Desk.Snapshot s, string path)
        {
            if (s == null) return false;
            Desk.SnapshotWorkspace w;
            return s.Workspaces.TryGetValue(path, out w) && w.DriveOk;
        }

        // 任务从盘上消失：彻底退回工作区视图。
        // side.CurrentTask 不清的话，左栏会继续高亮一个不存在的任务。
        void LeaveMissingTask()
        {
            Program.Log("当前任务已不在盘上，退回工作区视图：" + (task != null ? task.Path : ""));
            task = null;
            taskMissRounds = 0;
            readFailNotice = false;
            tickets = new List<Ticket>();
            lastDone = -1;
            SetCfgSafe("lasttask", "");
            if (side != null) { side.CurrentTask = ""; side.Reload(workspaces); }
            // 任务列表直接取快照，UI 线程不再枚举工作区
            List<Task> ts = new List<Task>();
            if (ws != null && snapshot != null)
            {
                foreach (Desk.SnapshotTask st in snapshot.Tasks)
                {
                    if (!Fs.Same(st.WorkspacePath, ws.Path)) continue;
                    Task t = new Task();
                    t.Path = st.TaskPath;
                    t.Name = Fs.Name(st.TaskPath);
                    t.Owner = ws;
                    ts.Add(t);
                }
            }
            tasks = ts;
            ShowPage();
            FillBoard();
            SetStatus("当前任务已不在，已退回工作区", false);
        }

        // 工作区被外部删掉：摘掉它，切到还能用的工作区；一个都不剩就回欢迎页。
        // 同步清空 task 与 ws，避免停留在已失效的工作区页面
        void LeaveMissingWorkspace()
        {
            Workspace gone = ws;
            Program.Log("当前工作区已不在盘上，切走：" + (gone != null ? gone.Path : ""));
            if (gone != null)
            {
                for (int i = workspaces.Count - 1; i >= 0; i--)
                    if (Fs.Same(workspaces[i].Path, gone.Path)) workspaces.RemoveAt(i);
            }

            string next = "";
            foreach (Workspace w in workspaces)
                if (!w.Hidden && WsExistsIn(snapshot, w.Path)) { next = w.Path; break; }

            wsMissRounds = 0;
            taskMissRounds = 0;
            readFailNotice = false;
            if (gone != null && Fs.Same(pendingWs, gone.Path)) pendingWs = "";
            if (next.Length > 0)
            {
                bool saved = SaveWorkspacesSafe(next);
                LoadWorkspace(next);
                SetStatus(saved
                    ? "当前工作区已不在，已切到「" + (ws != null ? ws.Name : "") + "」"
                    : "当前工作区已不在，已切到「" + (ws != null ? ws.Name : "") + "」，但配置没保存成功；详见运行日志", !saved);
                return;
            }

            // 没有可用工作区了：清干净回欢迎页
            if (workspaces.Count == 0) SetCfgSafe("desk", "");
            bool savedAll = SaveWorkspacesSafe("");
            ws = null;
            task = null;
            tasks = new List<Task>();
            tickets = new List<Ticket>();
            lastDone = -1;
            SetCfgSafe("lasttask", "");
            if (side != null) { side.CurrentWs = ""; side.CurrentTask = ""; side.Reload(workspaces); }
            ShowPage();
            FillBoard();
            FillCards();
            SetStatus(savedAll
                ? "当前工作区已不在，请新建或打开一个工作区"
                : "当前工作区已不在，但配置没保存成功；下次启动可能还会出现旧条目", !savedAll);
        }

        // 工作区所在盘暂时摸不到（共享盘掉线、U 盘休眠、权限变化）：
        // 只退页面并提示，workspaces / desk / current / lasttask 一个字都不改，盘回来还能点回去
        void LeaveUnreachableWorkspace()
        {
            DisarmFsWatcher();
            Workspace gone = ws;
            Program.Log("当前工作区所在盘不可达，只退页面不改配置：" + (gone != null ? gone.Path : ""));
            wsMissRounds = 0;
            taskMissRounds = 0;
            readFailNotice = false;
            pendingWs = gone != null ? gone.Path : "";
            ws = null;
            ApplyPollInterval();
            task = null;
            tasks = new List<Task>();
            tickets = new List<Ticket>();
            lastDone = -1;
            if (side != null) { side.CurrentWs = ""; side.CurrentTask = ""; side.Reload(workspaces); }
            ShowPage();
            FillBoard();
            FillCards();
            SetStatus("工作区所在盘暂时不可用，配置已保留：" + (gone != null ? gone.Name : ""), true);
        }

        // 盘恢复了：用户没切走的前提下，把刚才掉线的工作区自动接回来
        void CheckPendingWorkspace()
        {
            if (ws != null || pendingWs.Length == 0) return;
            // 用快照判断盘是否恢复，UI 定时器不碰盘（死盘上会卡界面）
            if (!WsExistsIn(snapshot, pendingWs)) return;
            Workspace pw = Cfg.FindWs(workspaces, pendingWs);
            if (pw != null && pw.Hidden)
            {
                Program.Log("盘已恢复，但工作区已归档，不自动打开：" + pendingWs);
                pendingWs = "";
                return;
            }
            string p = pendingWs;
            pendingWs = "";
            Program.Log("盘已恢复，自动打开工作区：" + p);
            OpenWorkspaceFromSnapshot(p);
            SetStatus("盘已恢复，已重新打开：「" + (ws != null ? ws.Name : "") + "」", false);
        }

        // 恢复走快照：不在 UI 线程 EnsureWorkspace / Desk.Tasks 枚举盘
        void OpenWorkspaceFromSnapshot(string path)
        {
            DisarmFsWatcher();
            ResetScanGate();
            ResetBoardFilters();
            ws = Cfg.FindWs(workspaces, path);
            if (ws == null) { LoadWorkspace(path); return; }   // 列表里没有才退回磁盘路径
            if (ws.Hidden)
            {
                ws = null;
                pendingWs = "";
                side.Reload(workspaces);
                ShowPage();
                return;
            }
            task = null;
            lastDone = -1;
            taskMissRounds = 0;
            wsMissRounds = 0;
            // 恢复出来的是工作区首页，没有打开任何任务；lasttask 不清会在下次启动时
            // 避免重复访问已离线磁盘上的失效任务路径
            if (!SetCfgSafe("lasttask", ""))
                SetStatusNotice("盘恢复了，但上次任务记录没清掉；下次启动可能还去旧盘找任务");
            readFailNotice = false;
            SetReadFailBanner(false);
            scanEpoch++;
            tasks = new List<Task>();
            if (snapshot != null)
            {
                foreach (Desk.SnapshotTask st in snapshot.Tasks)
                {
                    if (!Fs.Same(st.WorkspacePath, ws.Path)) continue;
                    Task t = new Task();
                    t.Path = st.TaskPath;
                    t.Name = Fs.Name(st.TaskPath);
                    t.Owner = ws;
                    tasks.Add(t);
                }
            }
            tickets = new List<Ticket>();
            side.CurrentWs = ws.Path;
            side.CurrentTask = "";
            side.Reload(workspaces);
            SaveWorkspacesSafe(ws.Path);
            ArmFsWatcher();
            ApplyPollInterval();
            ShowPage();
            FillCards();
            RefreshNow(true, false);   // 后台重扫，任务/工单随后补齐
        }

        void BuildProgress(out string line1, out string line2)
        {
            // 1
            if (ws == null)
            {
                int visible = 0;
                foreach (Workspace w in workspaces) if (!w.Hidden) visible++;
                if (visible > 0)
                {
                    // 有工作区但当前打不开（盘掉线/权限）：别再说“还没有工作区”
                    line1 = "工作区暂时打不开";
                    line2 = visible + " 个工作区已保留 · 点侧栏或重试";
                }
                else if (workspaces.Count > 0)
                {
                    line1 = "工作区都归档了";
                    line2 = workspaces.Count + " 个已归档 · 在侧栏「已归档」里找回";
                }
                else
                {
                    line1 = Brand.Name;
                    line2 = "还没有工作区 · 点左下角「建第一个工作区」";
                }
                return;
            }

            // 多个工作区同时在跑：先说全局，再说细节
            int wsBusy, taskBusy, pendingAll, doneAll;
            SurveyAll(out wsBusy, out taskBusy, out pendingAll, out doneAll);
            if (taskBusy >= 2)
            {
                line1 = taskBusy + " 个任务在跑";
                line2 = pendingAll + " 个工单在等" +
                        (doneAll > 0 ? " · " + doneAll + " 个已交" : "");
                return;
            }

            // 2 / 3
            if (task == null)
            {
                int taskCount = 0;
                // 首轮快照还没到：先显示「正在读取」，不在 UI 线程枚举任务
                if (snapshot == null) { line1 = ws.Name; line2 = "正在读取任务…"; return; }
                foreach (Desk.SnapshotTask st in snapshot.Tasks)
                    if (Fs.Same(st.WorkspacePath, ws.Path)) taskCount++;
                line1 = ws.Name;
                line2 = taskCount == 0 ? "还没有任务 · 点「＋ 新建任务」" : taskCount + " 个任务";
                return;
            }

            int pending = 0, done = 0, abnormal = 0;
            foreach (Ticket t in tickets)
            {
                if (t.Status == "待执行" || t.Status == "执行中") pending++;
                else if (t.Status == "已完成" || t.Status == "已提交" || t.Status == "已处理") done++;
                else abnormal++;
            }

            string father = "";
            Desk.Snapshot snapNow = snapshot;
            if (snapNow != null && snapNow.Supervisors != null) snapNow.Supervisors.TryGetValue(task.Path, out father);
            else father = Desk.Supervisor(task.Path);
            if (father == null) father = "";
            line1 = task.Name;

            // 4
            if (father.Length == 0)
            {
                line2 = "还没选主管 · 点「选一个 AI 当主管」";
                return;
            }

            string who = Scanner.DisplayName(father) + " 主管中";

            // 5 / 6 / 7
            if (tickets.Count == 0) line2 = who + " · 还没有派活";
            else if (pending > 0)
                line2 = who + " · " + pending + " 个在跑" +
                    (done > 0 ? " · " + done + " 个已回" : "") +
                    (abnormal > 0 ? " · " + abnormal + " 个异常" : "");
            else if (abnormal > 0)
                line2 = who + " · " + abnormal + " 个异常单" + (done > 0 ? " · " + done + " 个已回" : "") + "，先看看看板";
            else line2 = who + " · 全回来了（" + done + " 个）";
        }

        void BallHover()
        {
            if (ball == null || bubble == null) return;
            if (Cfg.Get("hover_bubble", "1") == "0") return;
            string a, b;
            BuildProgress(out a, out b);
            bubble.ShowText(a, b, ball.BallScreenBounds, false, null);
        }

        void ShowMain()
        {
            if (ball != null)
            {
                Program.Log("点球，角标清零（原来是 " + ball.Unread + "）");
                ball.Unread = 0;
                ball.Invalidate();
            }
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
            RefreshNow(false, false);
        }

        // 最小化 = 正常最小化到任务栏，任务栏图标留着
        // 只有点 × 才收进托盘（见下面的 OnFormClosing）
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
        }

        // 点 × 就是收进托盘：程序不退出，浮窗还在
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing && tray != null)
            {
                e.Cancel = true;
                HideBoardTip();
                Hide();
                ApplySwitches();
                return;
            }
            base.OnFormClosing(e);
        }

        // 锁屏、注销或断开会话时同步收起置顶提示窗
        void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock ||
                e.Reason == SessionSwitchReason.SessionLogoff ||
                e.Reason == SessionSwitchReason.ConsoleDisconnect ||
                e.Reason == SessionSwitchReason.RemoteDisconnect)
            {
                try { if (IsHandleCreated) BeginInvoke(new MethodInvoker(SuppressBoardTip)); }
                catch { }
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            DisarmFsWatcher();
            try { if (fsDebounce != null) { fsDebounce.Stop(); fsDebounce.Dispose(); } } catch { }
            try { if (fsRetry != null) { fsRetry.Stop(); fsRetry.Dispose(); } } catch { }
            try { if (boardSearchTimer != null) { boardSearchTimer.Stop(); boardSearchTimer.Dispose(); } } catch { }
            try { if (watch != null) { watch.Stop(); watch.Dispose(); } } catch { }
            try { if (heal != null) { heal.Stop(); heal.Dispose(); } } catch { }
            try { if (healTray != null) { healTray.Stop(); healTray.Dispose(); } } catch { }
            try { if (statusNoticeTimer != null) { statusNoticeTimer.Stop(); statusNoticeTimer.Dispose(); } } catch { }
            try { if (resizePaint != null) { resizePaint.Stop(); resizePaint.Dispose(); } } catch { }
            try { if (ball != null) { ball.Close(); ball.Dispose(); } } catch { }
            try { if (bubble != null) { bubble.Close(); bubble.Dispose(); } } catch { }
            try { if (boardTip != null) { boardTip.Close(); boardTip.Dispose(); } } catch { }
            DisposeTray();   // 统一拆托盘并释放菜单与克隆图标
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            base.OnFormClosed(e);
        }

        // 设置 →「复制诊断摘要」：给维护者看的概况。刻意不带路径、工作区名、工单标题。
        public string DiagText()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("严父 诊断摘要");
            string fileVer = "";
            try { fileVer = Application.ProductVersion; } catch { }
            sb.AppendLine("版本：" + Brand.DisplayVersion + (fileVer.Length > 0 && fileVer != Brand.DisplayVersion ? "（" + fileVer + "）" : ""));
            string arch = "";
            try { arch = Assembly.GetExecutingAssembly().GetName().ProcessorArchitecture.ToString(); } catch { }
            sb.AppendLine("架构：" + arch + " · 进程 " + (Environment.Is64BitProcess ? "64 位" : "32 位"));
            sb.AppendLine("系统：" + Environment.OSVersion.VersionString);
            string cfgKind = "未知";
            try
            {
                string portable = Path.Combine(Cfg.ExeDir(), Cfg.FileName);
                cfgKind = string.Equals(Cfg.PathFile(), portable, StringComparison.OrdinalIgnoreCase)
                    ? "程序目录（便携）" : "用户本地目录（回退）";
            }
            catch { }
            sb.AppendLine("配置：" + cfgKind);
            string logKind = "临时目录";
            try
            {
                string beside = Path.Combine(Cfg.ExeDir(), "严父_运行日志.txt");
                if (string.Equals(Program.LogFile, beside, StringComparison.OrdinalIgnoreCase)) logKind = "程序目录";
            }
            catch { }
            sb.AppendLine("日志：" + logKind);
            sb.AppendLine("开关：浮窗" + OnOff("float") + " · 气泡" + OnOff("bubble") +
                          " · 声音" + OnOff("sound") + " · 开发者" + (Cfg.Dev ? "开" : "关"));
            string fsState;
            if (fsWatches.Count > 0)
                fsState = fsDegraded ? "监听降级，已回退轮询" : ("实时（" + fsWatches.Count + " 个工作区）");
            else if (IsNetworkWs()) fsState = "网络盘，" + EffectivePollSeconds() + " 秒轮询";
            else fsState = EffectivePollSeconds() + " 秒轮询";
            sb.AppendLine("文件监听：" + fsState);
            sb.AppendLine("扫描：" + (scanTimedOut ? "上次超时，已冷却重试" : "正常"));
            int todo = 0, run = 0, done = 0, bad = 0;
            foreach (Ticket t in tickets)
            {
                if (t.Status == "待执行") todo++;
                else if (t.Status == "执行中") run++;
                else if (t.Status == "已完成" || t.Status == "已提交" || t.Status == "已处理") done++;
                if (IsUnreadable(t)) bad++;
            }
            sb.AppendLine("工单：共 " + tickets.Count + " 个 · 待执行 " + todo + " · 执行中 " + run +
                          " · 已交 " + done + " · 要看一下 " + bad);
            sb.AppendLine("工作区：" + (ws == null ? "未打开" : "已打开"));
            sb.AppendLine("最近问题：" + (Program.LastIssue.Length == 0 ? "无" : Program.LastIssue));
            sb.AppendLine("时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            return sb.ToString();
        }

        static string OnOff(string key)
        {
            return Cfg.Get(key, "1") != "0" ? "开" : "关";
        }

        void Quit()
        {
            Program.Log("退出");
            // 图标先立刻消失；菜单/托盘对象统一留给 OnFormClosed 释放。
            // 不在「退出」这一项的 Click 栈里同步 Dispose 菜单（菜单还没收完，会二次释放）
            try { if (tray != null) tray.Visible = false; } catch { }
            try { BeginInvoke((MethodInvoker)delegate { Application.Exit(); }); }
            catch { Application.Exit(); }
        }
    }
}
