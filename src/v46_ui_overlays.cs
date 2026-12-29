// 严父 DRAF · 辅助浮窗与弹窗（InputForm / FloatingBall / BoardTipForm / Bubble）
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
    class InputForm : Form
    {
        public string Value = "";

        public InputForm(string title, string caption, string initial)
            : this(title, caption, initial, null)
        {
        }

        public InputForm(string title, string caption, string initial, Func<string, string> validate)
        {
            Text = title;
            ClientSize = Dpi.Sz(440, 168);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.White;
            Font = Theme.FBody;

            // 按真实换行后的高度撑窗口：长说明会折行，不能只数 \n。
            int capW = Dpi.Px(400);
            int capH = Math.Max(Dpi.Px(22),
                TextRenderer.MeasureText(caption ?? "", Font,
                    new Size(capW, int.MaxValue), TextFormatFlags.WordBreak).Height + Dpi.Px(4));
            int hintH = Dpi.Px(20);
            int extra = capH - Dpi.Px(22);
            ClientSize = new Size(ClientSize.Width, ClientSize.Height + Math.Max(0, extra) + hintH);

            Label cap = new Label();
            cap.Text = caption;
            cap.ForeColor = Theme.Sub;
            cap.AutoSize = false;
            cap.Size = new Size(capW, capH);
            cap.Location = Dpi.Pt(20, 18);
            cap.BackColor = Theme.White;
            Controls.Add(cap);

            TextBox box = new TextBox();
            box.Text = initial ?? "";
            box.Font = Dpi.F(11f, FontStyle.Regular);
            box.Size = Dpi.Sz(400, 28);
            box.Location = new Point(Dpi.Px(20), Dpi.Px(18) + capH + Dpi.Px(6));
            Controls.Add(box);

            Label hint = new Label();
            hint.Text = "";
            hint.ForeColor = Theme.Danger;
            hint.AutoSize = false;
            hint.Size = new Size(capW, hintH);
            hint.Location = new Point(Dpi.Px(20), box.Bottom + Dpi.Px(4));
            hint.BackColor = Theme.White;
            hint.Visible = false;
            Controls.Add(hint);

            int btnY = hint.Bottom + Dpi.Px(8);

            Action commit = delegate
            {
                string v = box.Text.Trim();
                if (validate != null)
                {
                    string err = validate(v);
                    if (!string.IsNullOrEmpty(err))
                    {
                        hint.Text = err;
                        hint.Visible = true;
                        box.Focus();
                        return;
                    }
                }
                Value = v;
                DialogResult = DialogResult.OK;
                Close();
            };

            SoftButton ok = new SoftButton();
            ok.Kind = SoftKind.Primary;
            ok.Text = "确定";
            ok.Size = Dpi.Sz(96, 34);
            ok.Location = new Point(Dpi.Px(324), btnY);
            ok.Click += delegate { commit(); };
            Controls.Add(ok);

            SoftButton cancel = new SoftButton();
            cancel.Text = "取消";
            cancel.Size = Dpi.Sz(90, 34);
            cancel.Location = new Point(Dpi.Px(224), btnY);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(cancel);

            box.KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                commit();
            };
            Shown += delegate { box.Focus(); box.SelectAll(); };
        }
    }

    // ---------------- 浮窗 ----------------

    // 球：窗体比球大一圈，给右上角标留位置；Region 取「球 ∪ 角标」，空白处点击穿透。
    class FloatingBall : Form
    {
        public const int BallSize = 56;
        public const int BallTop = 8;

        public Action Moved;   // 拖动结束时通知主窗记位置
        public Action Dragging; // 拖动过程中通知主窗，让气泡跟着球走

        int unread;
        public int Unread
        {
            get { return unread; }
            set
            {
                int v = value < 0 ? 0 : value;
                if (unread == v) return;
                unread = v;
                UpdateRegion();
                Invalidate();
            }
        }

        bool down, moved;
        Point grab, grabAt;
        Timer hover;

        public Action Clicked;
        public Action Hovered;
        public Func<ContextMenuStrip> MenuFactory;

        public FloatingBall()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Size = Dpi.Sz(BallSize + 8, BallSize + BallTop);
            BackColor = Color.White;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            UpdateRegion();

            hover = new Timer();
            hover.Interval = 350;
            hover.Tick += delegate { hover.Stop(); if (Hovered != null) Hovered(); };
        }

        public Rectangle BallRect
        {
            get { return new Rectangle(0, Dpi.Px(BallTop), Dpi.Px(BallSize - 1), Dpi.Px(BallSize - 1)); }
        }

        public Rectangle BallScreenBounds
        {
            get { return new Rectangle(Left, Top + Dpi.Px(BallTop), Dpi.Px(BallSize), Dpi.Px(BallSize)); }
        }

        Rectangle BadgeBounds()
        {
            int d = Dpi.Px(unread >= 10 ? 22 : 18);
            return new Rectangle(Width - d - Dpi.Px(3), unread >= 10 ? 0 : Dpi.Px(2), d, d);
        }

        void UpdateRegion()
        {
            if (Width <= 0 || Height <= 0) return;
            using (GraphicsPath p = new GraphicsPath())
            {
                p.FillMode = FillMode.Winding;
                p.AddEllipse(BallRect);
                if (unread > 0) p.AddEllipse(BadgeBounds());
                // Control.Region 的 setter 自己会 Dispose 旧 Region（已用 nativeRegion 实验确认），
                // 这里直接赋新值即可，不要再手动释放旧值。
                // setter 异常时新对象可能尚未被接管，按引用判断后释放，避免 GDI 泄漏。
                try
                {
                    Region next = new Region(p);
                    try { Region = next; }
                    catch { try { if (!ReferenceEquals(Region, next)) next.Dispose(); } catch { } }
                }
                catch { }
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x00000080;   // WS_EX_TOOLWINDOW：不进 Alt-Tab
                return cp;
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateRegion();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.White);

            Rectangle r = BallRect;
            Image img = Brand.Avatar;
            if (img != null)
            {
                // 头像铺到圆外 3px，让窗口 Region 去裁圆：
                // 多裁掉最外侧约 1px 发丝高光，不压暗、不加黑圈
                Rectangle ir = new Rectangle(r.X - 3, r.Y - 3, r.Width + 6, r.Height + 6);
                g.DrawImage(img, ir);
            }
            // 圆内 1px 的深色细边：浅背景有轮廓，深背景看不见
            using (Pen pen = new Pen(Color.FromArgb(70, 0, 0, 0), 1f))
                g.DrawEllipse(pen, new Rectangle(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2));

            if (unread > 0)
            {
                string s = unread > 99 ? "99+" : unread.ToString();
                Rectangle bd = BadgeBounds();
                Theme.Pill(g, bd, s, Color.FromArgb(226, 60, 60), Color.White, Theme.FTiny);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            down = true;
            moved = false;
            grab = Cursor.Position;
            grabAt = Location;
        }


        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!down) { hover.Stop(); hover.Start(); return; }
            Point now = Cursor.Position;
            int dx = now.X - grab.X, dy = now.Y - grab.Y;
            if (!moved && Math.Abs(dx) + Math.Abs(dy) < 4) return;
            moved = true;
            hover.Stop();
            Location = new Point(grabAt.X + dx, grabAt.Y + dy);
            if (Dragging != null) Dragging();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            bool wasDown = down;
            down = false;
            if (e.Button == MouseButtons.Right)
            {
                if (MenuFactory != null)
                {
                    ContextMenuStrip m = MenuFactory();
                    if (m != null)
                    {
                        // 点菜单项时 Closed 先到；立即 Dispose 会让点击回调碰到已释放对象。
                        // 与 MainForm.ShowMenu 一致，排到下一拍再释放。
                        m.Closed += delegate
                        {
                            try
                            {
                                m.BeginInvoke(new MethodInvoker(delegate
                                {
                                    if (!m.IsDisposed) m.Dispose();
                                }));
                            }
                            catch { }
                        };
                        m.Show(Cursor.Position);
                    }
                }
                return;
            }
            if (!wasDown) return;
            if (moved)                        // 拖动结束：记住位置
            {
                if (Moved != null) Moved();
                return;
            }
            if (Clicked != null) Clicked();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && hover != null) { hover.Stop(); hover.Dispose(); hover = null; }
            base.Dispose(disposing);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hover.Stop();
        }
    }
    // 看板行提示：owner-draw 的 ListView 自带 tooltip 真机不弹，
    // 用和悬浮气泡同类的无焦点小窗，跨进程也能看见
    class BoardTipForm : Form
    {
        Label text;

        public BoardTipForm()
        {
            Text = "看板提示";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Theme.Line;
            Padding = new Padding(1);

            text = new Label();
            text.AutoSize = true;
            text.MaximumSize = new Size(Dpi.Px(430), Dpi.Px(420));
            text.BackColor = Color.FromArgb(255, 253, 242);
            text.ForeColor = Theme.Ink;
            text.Font = Theme.FSmall;
            text.Padding = new Padding(Dpi.Px(8), Dpi.Px(6), Dpi.Px(8), Dpi.Px(6));
            Controls.Add(text);
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000;   // WS_EX_NOACTIVATE：不抢焦点
                cp.ExStyle |= 0x00000080;   // WS_EX_TOOLWINDOW：不进 Alt+Tab
                return cp;
            }
        }

        public void ShowTip(string s, Point at)
        {
            text.Text = s;
            Size = new Size(text.PreferredWidth + 2, text.PreferredHeight + 2);
            Rectangle wa = Screen.FromPoint(at).WorkingArea;
            int x = at.X + Dpi.Px(16);
            int y = at.Y + Dpi.Px(20);
            if (x + Width > wa.Right) x = wa.Right - Width - Dpi.Px(4);
            if (y + Height > wa.Bottom) y = at.Y - Height - Dpi.Px(8);
            Location = new Point(Math.Max(wa.Left, x), Math.Max(wa.Top, y));
            if (!Visible) Show();
            else Invalidate();
        }
    }

    class Bubble : Form
    {
        Label line1, line2;
        Timer life;

        public Bubble()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Theme.White;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;

            line1 = new Label();
            line1.AutoSize = false;
            line1.Font = Dpi.F(9.5f, FontStyle.Bold);
            line1.ForeColor = Theme.Ink;
            line1.BackColor = Theme.White;
            Controls.Add(line1);

            line2 = new Label();
            line2.AutoSize = false;
            line2.Font = Theme.FSmall;
            line2.ForeColor = Theme.Sub;
            line2.BackColor = Theme.White;
            Controls.Add(line2);

            life = new Timer();
            life.Interval = 5000;
            life.Tick += delegate
            {
                life.Stop();
                if (Expired != null) Expired(); else Hide();
            };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && life != null) { life.Stop(); life.Dispose(); life = null; }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (GraphicsPath p = Theme.Round(new Rectangle(0, 0, Width - 1, Height - 1), Dpi.Px(10)))
            using (Pen pen = new Pen(Theme.Line, 1f))
                e.Graphics.DrawPath(pen, p);
        }

        void RoundIt()
        {
            if (Width <= 0 || Height <= 0) return;
            using (GraphicsPath p = Theme.Round(new Rectangle(0, 0, Width, Height), Dpi.Px(10)))
            {
                try
                {
                    Region next = new Region(p);
                    try { Region = next; }
                    catch { try { if (!ReferenceEquals(Region, next)) next.Dispose(); } catch { } }
                }
                catch { }
            }
        }

        public void ShowText(string a, string b, Rectangle ball)
        {
            ShowText(a, b, ball, false, null);
        }

        public Action Expired;

        // 按球的当前位置摆气泡；拖动时 Follow 只挪位置，不改文字、不重置倒计时
        void PlaceNear(Rectangle ball)
        {
            Rectangle wa = Screen.FromRectangle(ball).WorkingArea;
            int x = ball.Left + ball.Width / 2 - Width / 2;
            int y = ball.Top - Height - Dpi.Px(8);
            if (y < wa.Top + Dpi.Px(8)) y = ball.Bottom + Dpi.Px(8);
            if (x < wa.Left + Dpi.Px(8)) x = wa.Left + Dpi.Px(8);
            if (x + Width > wa.Right - Dpi.Px(8)) x = wa.Right - Width - Dpi.Px(8);
            Point p = new Point(x, y);
            if (Location != p) Location = p;
        }

        public void Follow(Rectangle ball)
        {
            if (!Visible || Width <= 0 || Height <= 0) return;
            PlaceNear(ball);
        }

        public void ShowText(string a, string b, Rectangle ball, bool sticky, Action onExpire)
        {
            line1.Text = a ?? "";
            line2.Text = b ?? "";
            using (Graphics g = CreateGraphics())
            {
                int w1 = TextRenderer.MeasureText(line1.Text, line1.Font).Width;
                int w2 = TextRenderer.MeasureText(line2.Text, line2.Font).Width;
                int w = Math.Max(w1, w2) + Dpi.Px(34);
                w = Math.Max(Dpi.Px(220), Math.Min(Dpi.Px(480), w));
                Width = w;
            }
            Height = string.IsNullOrEmpty(line2.Text) ? Dpi.Px(40) : Dpi.Px(62);
            line1.SetBounds(Dpi.Px(14), Dpi.Px(10), Width - Dpi.Px(28), Dpi.Px(20));
            line2.SetBounds(Dpi.Px(14), Dpi.Px(32), Width - Dpi.Px(28), Dpi.Px(20));
            PlaceNear(ball);
            Show();
            RoundIt();
            BringToFront();
            life.Stop();
            Expired = onExpire;
            if (!sticky) life.Start();   // 常驻就不自动消失
        }
    }
}
