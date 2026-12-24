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
    // ---------------- 加一个 AI ----------------

    // 新建任务：先挑建在哪个工作区，再起名
    class NewTaskForm : Form
    {
        public string TaskName = "";
        public Workspace Workspace;

        readonly Func<Workspace> createWs;
        string head = "新建任务";
        // 属性带 setter：外部改标题（向导第 2 步）要立刻反映到窗口标题
        public string Head
        {
            get { return head; }
            set { head = value; Text = value; }
        }

        public NewTaskForm(List<Workspace> list, Workspace current, Func<Workspace> createNew)
        {
            createWs = createNew;
            Text = Head;
            ClientSize = Dpi.Sz(460, 250);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.White;
            Font = Theme.FBody;

            Label cap1 = new Label();
            cap1.Text = "建在哪个工作区";
            cap1.ForeColor = Theme.Sub;
            cap1.AutoSize = false;
            cap1.Size = Dpi.Sz(420, 20);
            cap1.Location = Dpi.Pt(20, 16);
            cap1.BackColor = Theme.White;
            Controls.Add(cap1);

            ComboBox box = new ComboBox();
            box.DropDownStyle = ComboBoxStyle.DropDownList;
            box.Font = Dpi.F(10.5f, FontStyle.Regular);
            box.Size = Dpi.Sz(420, 28);
            box.Location = Dpi.Pt(20, 38);
            foreach (Workspace w in list) box.Items.Add(w);
            Workspace sentinel = new Workspace();
            sentinel.Name = "＋ 新建工作区…";
            box.Items.Add(sentinel);
            if (current != null) box.SelectedItem = current;
            if (box.SelectedIndex < 0 && box.Items.Count > 0) box.SelectedIndex = 0;
            Controls.Add(box);

            // 选中「＋ 新建工作区…」就立刻弹文件夹选择；取消则退回上一个工作区。
            // 不再等「确定」才开始选文件夹（用户 2026-11-25 指出的顺序问题）。
            Workspace lastReal = box.SelectedItem as Workspace;
            bool picking = false;
            box.SelectedIndexChanged += delegate
            {
                if (picking) return;
                Workspace picked = box.SelectedItem as Workspace;
                if (picked == null) return;
                if (picked.Path.Length > 0) { lastReal = picked; return; }
                if (createWs == null)
                {
                    if (lastReal != null) box.SelectedItem = lastReal;
                    return;
                }

                picking = true;
                try
                {
                    Workspace made = createWs();
                    if (made == null)
                    {
                        if (lastReal != null) box.SelectedItem = lastReal;
                        else if (box.Items.Count > 0) box.SelectedIndex = 0;
                        return;
                    }
                    int idx = -1;
                    for (int i = 0; i < box.Items.Count; i++)
                    {
                        Workspace x = box.Items[i] as Workspace;
                        if (x != null && x.Path.Length > 0 && Fs.Same(x.Path, made.Path))
                        {
                            idx = i;
                            break;
                        }
                    }
                    if (idx < 0)
                    {
                        idx = box.Items.IndexOf(sentinel);
                        if (idx < 0) idx = box.Items.Count;
                        box.Items.Insert(idx, made);
                    }
                    box.SelectedIndex = idx;
                    lastReal = made;
                }
                finally { picking = false; }
            };

            // 「＋ 新建工作区…」就在下拉里，不再另放一个按钮（两个入口是重复）

            Label cap2 = new Label();
            cap2.Text = "任务名（就是文件夹名）";
            cap2.ForeColor = Theme.Sub;
            cap2.AutoSize = false;
            cap2.Size = Dpi.Sz(420, 20);
            cap2.Location = Dpi.Pt(20, 78);
            cap2.BackColor = Theme.White;
            Controls.Add(cap2);

            TextBox name = new TextBox();
            name.Font = Dpi.F(11f, FontStyle.Regular);
            name.Size = Dpi.Sz(420, 28);
            name.Location = Dpi.Pt(20, 100);
            Controls.Add(name);

            Label tip = new Label();
            tip.Text = "建好后会生成 readme.md、ledger.md、agents\\<代号>\\（里面有 inbox\\、inbox\\在做\\、outbox\\）和 产出\\；回执里的产物地址写绝对路径。";
            tip.ForeColor = Theme.Muted;
            tip.Font = Theme.FSmall;
            tip.AutoSize = false;
            tip.Size = Dpi.Sz(420, 48);
            tip.Location = Dpi.Pt(20, 136);
            tip.BackColor = Theme.White;
            Controls.Add(tip);

            SoftButton ok = new SoftButton();
            ok.Kind = SoftKind.Primary;
            ok.Text = "确定";
            ok.Size = Dpi.Sz(96, 34);
            ok.Location = Dpi.Pt(344, 190);
            ok.Click += delegate
            {
                Workspace picked = box.SelectedItem as Workspace;
                if (picked == null) return;
                if (picked.Path.Length == 0)
                {
                    if (createWs == null) return;
                    picked = createWs();
                    if (picked == null) return;
                }
                TaskName = (name.Text ?? "").Trim();
                Workspace = picked;
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(ok);

            SoftButton cancel = new SoftButton();
            cancel.Text = "取消";
            cancel.Size = Dpi.Sz(90, 34);
            cancel.Location = Dpi.Pt(244, 190);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(cancel);

            Shown += delegate { name.Focus(); };
        }
    }
    // iOS 那种开关：滑道 + 圆钮
    // 选主管：一人一行——名字、它能干什么、右边一个徽章
    class FatherForm : Form
    {
        public string Picked = "";
        public bool AddNew;
        ListBox list;
        List<string> codes;

        public FatherForm(List<string> codesIn, string current, Dictionary<string, bool> running)
        {
            Text = "选一个 AI Agent 当主管";
            codes = codesIn;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.White;
            Font = Theme.FBody;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            Label cap = new Label();
            cap.Text = "活归它安排，你只负责复制粘贴。旧主管手里的活不会自动转给新主管。";
            cap.ForeColor = Theme.Sub;
            cap.AutoSize = false;
            cap.Size = Dpi.Sz(520, 20);
            cap.Location = Dpi.Pt(20, 16);
            cap.BackColor = Theme.White;
            Controls.Add(cap);

            list = new ListBox();
            list.Font = Dpi.F(10.5f, FontStyle.Regular);
            list.BorderStyle = BorderStyle.None;
            list.DrawMode = DrawMode.OwnerDrawFixed;
            list.ItemHeight = Dpi.Px(46);
            list.IntegralHeight = false;
            list.Location = Dpi.Pt(14, 44);
            int listRows = Math.Max(3, Math.Min(6, codesIn.Count));
            // Dpi.Sz 内部已经乘过一次缩放；高度这里自己乘，别再套 Dpi.Sz（否则 scale²）
            list.Size = new Size(Dpi.Px(532), Dpi.Px(46) * listRows + Dpi.Px(6));
            list.DrawItem += DrawRow;
            int sel = 0;
            for (int i = 0; i < codesIn.Count; i++)
                if (Fs.Same(codesIn[i], current)) sel = i;
            list.Items.AddRange(codesIn.ToArray());

            // 状态存一份，画的时候要用
            List<string> states = new List<string>();
            foreach (string c in codesIn)
            {
                bool on = running.ContainsKey(Scanner.Canonical(c)) && running[Scanner.Canonical(c)];
                states.Add(on ? "运行中" : "已关闭");
            }
            list.Tag = states;
            if (list.Items.Count > 0) list.SelectedIndex = sel;
            Controls.Add(list);

            int y = Dpi.Px(44) + list.Height + Dpi.Px(16);

            SoftButton add = new SoftButton();
            add.Kind = SoftKind.Ghost;
            add.Text = "添加一个 AI Agent…（手动选 exe）";
            add.Size = Dpi.Sz(236, 30);
            add.Location = new Point(Dpi.Px(20), y);
            add.Click += delegate { AddNew = true; DialogResult = DialogResult.OK; Close(); };
            Controls.Add(add);

            SoftButton ok = new SoftButton();
            ok.Kind = SoftKind.Primary;
            ok.Text = "就他";
            ok.Size = Dpi.Sz(96, 34);
            ok.Location = new Point(Dpi.Px(456), y - Dpi.Px(2));
            ok.Click += delegate
            {
                if (list.SelectedIndex >= 0 && list.SelectedIndex < codes.Count)
                    Picked = codes[list.SelectedIndex];
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(ok);

            SoftButton cancel = new SoftButton();
            cancel.Text = "取消";
            cancel.Size = Dpi.Sz(90, 34);
            cancel.Location = new Point(Dpi.Px(356), y - Dpi.Px(2));
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(cancel);

            ClientSize = new Size(Dpi.Px(560), y + Dpi.Px(34) + Dpi.Px(14));
        }

        void DrawRow(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= list.Items.Count) return;
            string code = list.Items[e.Index] as string;
            List<string> states = list.Tag as List<string>;

            Graphics g = e.Graphics;
            bool here = (e.State & DrawItemState.Selected) != 0;
            Rectangle r = e.Bounds;

            using (SolidBrush back = new SolidBrush(here ? Theme.AccentSoft : Theme.White))
                g.FillRectangle(back, r);
            if (here)
            {
                using (Pen p = new Pen(Theme.Accent, 1f))
                    g.DrawRectangle(p, r.Left, r.Top, r.Width - 1, r.Height - 1);
            }

            // 小圆点：绿=运行中，灰=已关闭
            bool on = states != null && e.Index < states.Count && states[e.Index] == "运行中";
            using (SolidBrush dot = new SolidBrush(on ? Theme.Success : Color.FromArgb(210, 214, 222)))
                g.FillEllipse(dot, r.Left + Dpi.Px(10), r.Top + Dpi.Px(10), Dpi.Px(7), Dpi.Px(7));

            // 名字
            TextRenderer.DrawText(g, Scanner.DisplayName(code), Theme.FRowName,
                new Rectangle(r.Left + Dpi.Px(26), r.Top + Dpi.Px(6), r.Width - Dpi.Px(120), Dpi.Px(20)),
                Theme.Ink, TextFormatFlags.Left | TextFormatFlags.NoPadding);

            // 它能干什么
            TextRenderer.DrawText(g, Scanner.Blurb(code), Theme.FSmall,
                new Rectangle(r.Left + Dpi.Px(26), r.Top + Dpi.Px(25), r.Width - Dpi.Px(120), Dpi.Px(18)),
                Theme.Muted, TextFormatFlags.Left | TextFormatFlags.NoPadding);

            // 徽章
            bool adapted = Scanner.Adapted(code);
            string badge = adapted ? "已适配" : "仅识别";
            Color fg = adapted ? Theme.Success : Color.FromArgb(196, 132, 32);
            Color bg = adapted ? Theme.SuccessSoft : Theme.GoldSoft;
            int bw = Dpi.Px(56), bh = Dpi.Px(20);
            Rectangle br = new Rectangle(r.Right - bw - Dpi.Px(12), r.Top + Dpi.Px(13), bw, bh);
            Theme.Fill(g, br, bh / 2, bg);
            TextRenderer.DrawText(g, badge, Theme.FTiny, br, fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }
    class ControllerForm : Form
    {
        public string ExePath = "";
        public string Code = "";
        public string Display = "";

        TextBox pathBox;

        public ControllerForm()
        {
            Text = "添加一个 AI Agent";
            ClientSize = Dpi.Sz(520, 186);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.White;
            Font = Theme.FBody;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            Label cap = new Label();
            cap.Text = "选它的启动程序（.exe）。程序会按文件名给它起个代号。";
            cap.ForeColor = Theme.Sub;
            cap.AutoSize = false;
            cap.Size = Dpi.Sz(480, 22);
            cap.Location = Dpi.Pt(20, 16);
            cap.BackColor = Theme.White;
            Controls.Add(cap);

            pathBox = new TextBox();
            pathBox.Font = Dpi.F(10f, FontStyle.Regular);
            pathBox.ReadOnly = true;
            pathBox.Size = Dpi.Sz(384, 28);
            pathBox.Location = Dpi.Pt(20, 44);
            Controls.Add(pathBox);

            SoftButton browse = new SoftButton();
            browse.Text = "浏览…";
            browse.Size = Dpi.Sz(86, 28);
            browse.Location = Dpi.Pt(414, 44);
            browse.Click += delegate { Browse(); };
            Controls.Add(browse);

            Label hint = new Label();
            hint.Text = "选中后会在 agents\\ 下建 <代号>\\inbox 和 outbox。";
            hint.ForeColor = Theme.Muted;
            hint.Font = Theme.FSmall;
            hint.AutoSize = false;
            hint.Size = Dpi.Sz(480, 20);
            hint.Location = Dpi.Pt(20, 80);
            hint.BackColor = Theme.White;
            Controls.Add(hint);

            Label codeLine = new Label();
            codeLine.ForeColor = Theme.Sub;
            codeLine.Font = Theme.FSmall;
            codeLine.AutoSize = false;
            codeLine.Size = Dpi.Sz(480, 20);
            codeLine.Location = Dpi.Pt(20, 104);
            codeLine.BackColor = Theme.White;
            codeLine.Name = "codeLine";
            Controls.Add(codeLine);

            SoftButton ok = new SoftButton();
            ok.Kind = SoftKind.Primary;
            ok.Text = "确定";
            ok.Size = Dpi.Sz(96, 34);
            ok.Location = Dpi.Pt(404, 136);
            ok.Click += delegate
            {
                if (Code.Length == 0) { return; }
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(ok);

            SoftButton cancel = new SoftButton();
            cancel.Text = "取消";
            cancel.Size = Dpi.Sz(90, 34);
            cancel.Location = Dpi.Pt(304, 136);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(cancel);
        }

        // 同名程序会算出同一个代号：已存在但 exe 不是同一个，就加 _2/_3，别让两套 AI 共用格子
        string UniqueCode(string code)
        {
            string cand = code;
            for (int n = 2; n <= 99; n++)
            {
                bool taken = false;
                try
                {
                    foreach (Scanner.Found f in Scanner.ScanCached())
                    {
                        if (!string.Equals(Scanner.Canonical(f.Code), Scanner.Canonical(cand), StringComparison.OrdinalIgnoreCase)) continue;
                        if (f.ExePath.Length == 0 || Fs.Same(f.ExePath, ExePath)) continue;
                        taken = true;
                        break;
                    }
                }
                catch { }
                if (!taken) return cand;
                cand = code + "_" + n;
            }
            return code + "_" + DateTime.Now.ToString("HHmmss");
        }

        void Browse()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = "选这个 AI 的启动程序";
                d.Filter = "程序 (*.exe)|*.exe|所有文件|*.*";
                d.CheckFileExists = true;
                if (d.ShowDialog(this) != DialogResult.OK) return;

                ExePath = d.FileName;
                pathBox.Text = ExePath;

                string file = Path.GetFileNameWithoutExtension(ExePath);
                Display = file;

                // 代号：小写、去空格和符号，只留字母数字
                string code = "";
                foreach (char c in file.ToLowerInvariant())
                    if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')) code += c;
                if (code.Length == 0) code = "agent";
                Code = UniqueCode(code);

                Label line = null;
                foreach (Control c in Controls) if (c.Name == "codeLine") line = c as Label;
                if (line != null) line.Text = "代号：" + Code + "　显示名：" + Display;
            }
        }
    }
    class ToggleSwitch : Control
    {
        bool on;
        public bool On
        {
            get { return on; }
            set { if (on == value) return; on = value; Invalidate(); }
        }

        public Action Toggled;

        public ToggleSwitch()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
            Cursor = Cursors.Hand;
            Size = Dpi.Sz(46, 26);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Color.White);

            int h = Dpi.Px(24);
            int w = Dpi.Px(44);
            Rectangle track = new Rectangle(0, (Height - h) / 2, w, h);
            Theme.Fill(g, track, h / 2, on ? Theme.Accent : Color.FromArgb(226, 229, 235));

            int knob = h - Dpi.Px(4);
            int kx = on ? track.Right - knob - Dpi.Px(2) : track.Left + Dpi.Px(2);
            Rectangle k = new Rectangle(kx, track.Top + Dpi.Px(2), knob, knob);
            using (SolidBrush b = new SolidBrush(Color.White)) g.FillEllipse(b, k);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            on = !on;
            Invalidate();

            if (Toggled != null) Toggled();
        }
    }

    // 设置：一行一件事，标题 + 灰字说明 + 右边开关
    // 把「不看的」放回来
    class RestoreAiForm : Form
    {
        ListBox list;
        List<string> codes;

        public RestoreAiForm()
        {
            Text = "已忽略的 AI";
            ClientSize = Dpi.Sz(360, 280);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.White;
            Font = Theme.FBody;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            list = new ListBox();
            list.Font = Dpi.F(10.5f, FontStyle.Regular);
            list.Location = Dpi.Pt(18, 18);
            list.Size = Dpi.Sz(324, 190);
            list.BorderStyle = BorderStyle.FixedSingle;
            codes = Cfg.HiddenAi();
            foreach (string c in codes) list.Items.Add(Scanner.DisplayName(c));
            if (list.Items.Count > 0) list.SelectedIndex = 0;
            Controls.Add(list);

            SoftButton ok = new SoftButton();
            ok.Kind = SoftKind.Primary;
            ok.Text = "放回来";
            ok.Size = Dpi.Sz(100, 32);
            ok.Location = Dpi.Pt(242, 224);
            ok.Click += delegate
            {
                if (list.SelectedIndex < 0 || list.SelectedIndex >= codes.Count) { Close(); return; }
                List<string> now = Cfg.HiddenAi();
                now.Remove(codes[list.SelectedIndex]);
                Cfg.SetHiddenAi(now);
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(ok);

            SoftButton all = new SoftButton();
            all.Kind = SoftKind.Ghost;
            all.Text = "全部放回";
            all.Size = Dpi.Sz(96, 32);
            all.Location = Dpi.Pt(18, 224);
            all.Click += delegate
            {
                Cfg.SetHiddenAi(new List<string>());
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(all);

            SoftButton cancel = new SoftButton();
            cancel.Text = "算了";
            cancel.Size = Dpi.Sz(90, 32);
            cancel.Location = Dpi.Pt(140, 224);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(cancel);
        }
    }

    // 管理手动添加的自定义 AI，以及从模糊目录/商店包发现的「疑似 AI（待你确认）」
    class CustomAiForm : Form
    {
        ListBox customBox;
        ListBox pendingBox;
        SoftButton btnConfirm;
        List<Cfg.CustomAgent> customs;
        List<Scanner.Found> pendings;

        public CustomAiForm()
        {
            Text = "自定义与疑似 AI（管理与确认扫描结果）";
            ClientSize = Dpi.Sz(440, 420);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.White;
            Font = Theme.FBody;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            Label lb1 = new Label();
            lb1.Text = "已保存的自定义 AI（移出不影响历史工单）：";
            lb1.AutoSize = true;
            lb1.Location = Dpi.Pt(18, 14);
            Controls.Add(lb1);

            customBox = new ListBox();
            customBox.Font = Dpi.F(9.5f, FontStyle.Regular);
            customBox.Location = Dpi.Pt(18, 38);
            customBox.Size = Dpi.Sz(404, 120);
            customBox.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(customBox);

            SoftButton btnRemove = new SoftButton();
            btnRemove.Kind = SoftKind.Ghost;
            btnRemove.Text = "移出自定义";
            btnRemove.Size = Dpi.Sz(110, 28);
            btnRemove.Location = Dpi.Pt(312, 164);
            btnRemove.Click += delegate
            {
                if (customBox.SelectedIndex < 0 || customBox.SelectedIndex >= customs.Count) return;
                Cfg.CustomAgent ca = customs[customBox.SelectedIndex];
                if (!Cfg.RemoveCustomAgent(ca.Code))
                {
                    MessageBox.Show(this, "移出自定义 AI 失败（配置文件可能只读或不可写），请检查运行日志。", "严父", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                Scanner.InvalidateScanCache();
                ReloadLists();
                DialogResult = DialogResult.OK;
            };
            Controls.Add(btnRemove);

            Label lb2 = new Label();
            lb2.Text = "疑似 AI（扫描发现，待你确认并指认程序后加入主看板）：";
            lb2.AutoSize = true;
            lb2.Location = Dpi.Pt(18, 200);
            Controls.Add(lb2);

            pendingBox = new ListBox();
            pendingBox.Font = Dpi.F(9.5f, FontStyle.Regular);
            pendingBox.Location = Dpi.Pt(18, 224);
            pendingBox.Size = Dpi.Sz(404, 134);
            pendingBox.BorderStyle = BorderStyle.FixedSingle;
            pendingBox.SelectedIndexChanged += delegate { UpdatePendingConfirmButton(); };
            Controls.Add(pendingBox);

            btnConfirm = new SoftButton();
            btnConfirm.Kind = SoftKind.Primary;
            btnConfirm.Text = "确认加入看板";
            btnConfirm.Size = Dpi.Sz(136, 30);
            btnConfirm.Location = Dpi.Pt(18, 372);
            btnConfirm.Click += delegate
            {
                if (pendingBox.SelectedIndex < 0 || pendingBox.SelectedIndex >= pendings.Count) return;
                Scanner.Found fp = pendings[pendingBox.SelectedIndex];
                bool hasExe = !string.IsNullOrEmpty(fp.ExePath) && File.Exists(fp.ExePath);
                string err;
                if (hasExe)
                {
                    if (!Scanner.TryConfirmPending(fp, out err))
                    {
                        MessageBox.Show(this, err, "严父", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                }
                else
                {
                    using (OpenFileDialog dlg = new OpenFileDialog())
                    {
                        dlg.Title = "选择「" + Scanner.DisplayName(fp.Code) + "」的可执行程序";
                        dlg.Filter = "可执行程序 (*.exe)|*.exe";
                        dlg.CheckFileExists = true;
                        dlg.Multiselect = false;
                        string initDir = "";
                        if (!string.IsNullOrEmpty(fp.InstallPath) && Directory.Exists(fp.InstallPath))
                            initDir = fp.InstallPath;
                        else if (fp.DataPaths != null)
                        {
                            foreach (string dp in fp.DataPaths)
                            {
                                if (!string.IsNullOrEmpty(dp) && Directory.Exists(dp)) { initDir = dp; break; }
                            }
                        }
                        if (initDir.Length > 0) dlg.InitialDirectory = initDir;
                        if (dlg.ShowDialog(this) != DialogResult.OK || string.IsNullOrEmpty(dlg.FileName)) return;

                        if (!Scanner.TryConfirmPendingWithExe(fp, dlg.FileName, out err))
                        {
                            MessageBox.Show(this, err, "严父", MessageBoxButtons.OK, MessageBoxIcon.Information);
                            return;
                        }
                    }
                }
                ReloadLists();
                DialogResult = DialogResult.OK;
            };
            Controls.Add(btnConfirm);

            SoftButton btnClose = new SoftButton();
            btnClose.Text = "关闭";
            btnClose.Size = Dpi.Sz(90, 30);
            btnClose.Location = Dpi.Pt(332, 372);
            btnClose.Click += delegate { Close(); };
            Controls.Add(btnClose);

            ReloadLists();
        }

        void ReloadLists()
        {
            customBox.Items.Clear();
            customs = Cfg.CustomAgents();
            foreach (Cfg.CustomAgent ca in customs)
            {
                string tail = ca.ExePath.Length > 0 ? (" — " + ca.ExePath) : "";
                customBox.Items.Add(ca.Display + " (" + ca.Code + ")" + tail);
            }
            if (customBox.Items.Count > 0) customBox.SelectedIndex = 0;

            pendingBox.Items.Clear();
            pendings = Scanner.ScanPending();
            foreach (Scanner.Found fp in pendings)
            {
                string srcTag = fp.Source == "appx_pending" ? "[商店包]" : "[目录]";
                string exeTag = !string.IsNullOrEmpty(fp.ExePath) ? "[有exe]" : "[无exe·需手选]";
                string path = !string.IsNullOrEmpty(fp.ExePath)
                    ? fp.ExePath
                    : (fp.InstallPath.Length > 0
                        ? fp.InstallPath
                        : (fp.DataPaths != null && fp.DataPaths.Count > 0 ? fp.DataPaths[0] : ""));
                pendingBox.Items.Add(srcTag + exeTag + " " + Scanner.DisplayName(fp.Code) + (path.Length > 0 ? " — " + path : ""));
            }
            if (pendingBox.Items.Count > 0) pendingBox.SelectedIndex = 0;
            UpdatePendingConfirmButton();
        }

        void UpdatePendingConfirmButton()
        {
            if (btnConfirm == null) return;
            if (pendings == null || pendingBox.SelectedIndex < 0 || pendingBox.SelectedIndex >= pendings.Count)
            {
                btnConfirm.Text = "确认加入看板";
                btnConfirm.Enabled = false;
                return;
            }
            Scanner.Found fp = pendings[pendingBox.SelectedIndex];
            bool hasExe = !string.IsNullOrEmpty(fp.ExePath) && File.Exists(fp.ExePath);
            btnConfirm.Text = hasExe ? "确认加入看板" : "给这条指定 exe…";
            btnConfirm.Enabled = true;
        }
    }

    class SettingsForm : Form
    {
        int cur;   // 从上往下排到哪了

        public SettingsForm()
        {
            Text = "设置";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.White;
            Font = Theme.FBody;

            Build();
        }

        void Build()
        {
            SuspendLayout();
            // Clear() 只移除不 Dispose，反复切换开发者模式会攒窗口句柄；倒序逐个释放
            for (int i = Controls.Count - 1; i >= 0; i--)
            {
                Control c = Controls[i];
                Controls.RemoveAt(i);
                c.Dispose();
            }
            // 先把宽度定下来：后面算右侧按钮位置要用，不能等最后才设
            ClientSize = new Size(Dpi.Px(340), Dpi.Px(200));
            cur = Dpi.Px(14);

            Row("桌面浮窗", "float", "1");
            Row("气泡提示", "bubble", "1");
            Row("声音提示", "sound", "1");
            Row("开发者模式", "dev", "0");

            cur += Dpi.Px(6);
            int nPending = Scanner.ScanPending().Count;
            string customBtnText = nPending > 0 ? ("自定义 / 疑似 AI (" + nPending + ")") : "自定义 / 疑似 AI";
            Ghost(customBtnText, 20, 178, delegate
            {
                using (CustomAiForm f = new CustomAiForm()) f.ShowDialog(this);
                Build();
            });
            cur += Dpi.Px(34);

            if (Cfg.Dev)
            {
                cur += Dpi.Px(6);
                Ghost("新手指引测试", 20, 130, delegate { MainForm f = Owner as MainForm; if (f != null) f.PreviewFirstRun(); Close(); });
                Ghost("气泡功能测试", 156, 130, delegate { MainForm f = Owner as MainForm; if (f != null) f.TestBubble(); Close(); });
                cur += Dpi.Px(34);
            }

            cur += Dpi.Px(8);
            SoftButton help = new SoftButton();
            help.Text = "帮助";
            help.Size = Dpi.Sz(76, 28);
            help.Location = new Point(Dpi.Px(20), cur);
            help.Click += delegate { using (HelpForm f = new HelpForm()) f.ShowDialog(this); };
            Controls.Add(help);

            if (Cfg.Dev)
            {
                SoftButton openLog = new SoftButton();
                openLog.Kind = SoftKind.Ghost;
                openLog.Text = "运行日志";
                openLog.Size = Dpi.Sz(92, 28);
                openLog.Location = new Point(ClientSize.Width - Dpi.Px(18) - openLog.Width, cur);
                openLog.Click += delegate
                {
                    try
                    {
                        if (File.Exists(Program.LogFile)) Process.Start("notepad.exe", "\"" + Program.LogFile + "\"");
                        else MessageBox.Show("还没有日志：程序还没写过。\n\n应该在：" + Program.LogFile, "严父");
                    }
                    catch (Exception ex) { MessageBox.Show("打不开：" + ex.Message, "严父"); }
                };
                Controls.Add(openLog);
            }

            // 诊断摘要：只带版本/架构/开关/位置类别/工单统计，不带路径、工作区名和标题
            SoftButton diag = new SoftButton();
            diag.Kind = SoftKind.Ghost;
            diag.Text = "复制诊断摘要";
            diag.Size = Dpi.Sz(118, 28);
            int diagRight = ClientSize.Width - Dpi.Px(18);
            if (Cfg.Dev) diagRight -= Dpi.Px(92 + 8);
            diag.Location = new Point(diagRight - diag.Width, cur);
            diag.Click += delegate
            {
                MainForm f = Owner as MainForm;
                if (f == null) return;
                ShowDiagPreview(f.DiagText());
            };
            Controls.Add(diag);

            int nHidden = Cfg.HiddenAi().Count;
            if (nHidden > 0)
            {
                SoftButton back = new SoftButton();
                back.Kind = SoftKind.Ghost;
                back.Text = "已忽略 " + nHidden + " 个";
                back.Size = Dpi.Sz(94, 28);
                // 开发者模式这一行已有 帮助/复制诊断摘要/运行日志；把「已忽略」挪到下一行，避免和「复制诊断摘要」重叠（045 指出）
                if (Cfg.Dev) cur += Dpi.Px(34);
                back.Location = new Point(Dpi.Px(Cfg.Dev ? 20 : 102), cur);
                back.Click += delegate
                {
                    using (RestoreAiForm f = new RestoreAiForm()) f.ShowDialog(this);
                    Close();
                };
                Controls.Add(back);
            }

            // 版本号：设置窗底部直接显示当前是哪一版（2026-12-20 加）
            cur += Dpi.Px(28) + Dpi.Px(6);
            Label verLabel = new Label();
            verLabel.Text = "版本：" + Brand.DisplayVersion;
            verLabel.AutoSize = true;
            verLabel.ForeColor = Theme.Sub;
            verLabel.BackColor = Theme.White;
            verLabel.Font = Dpi.F(9.5f, FontStyle.Regular);
            verLabel.Location = new Point(Dpi.Px(20), cur);
            Controls.Add(verLabel);
            cur += Dpi.Px(22);

            // 高度 = 最后一个控件（版本行）之后 + 底部留白 10
            ClientSize = new Size(Dpi.Px(340), cur + Dpi.Px(10));
            ResumeLayout();
        }

        // 复制前先给全文预览：摘要里万一有残留尾巴，用户能看见
        void ShowDiagPreview(string text)
        {
            using (Form f = new Form())
            {
                f.Text = "诊断摘要预览";
                f.StartPosition = FormStartPosition.CenterParent;
                f.Size = Dpi.Sz(660, 500);
                f.MinimizeBox = false;
                f.ShowInTaskbar = false;
                f.Font = Theme.FBody;
                f.BackColor = Theme.White;
                f.KeyPreview = true;
                f.KeyDown += delegate (object s, KeyEventArgs e)
                {
                    if (e.KeyCode == Keys.Escape) f.Close();
                };

                TextBox box = new TextBox();
                box.Multiline = true;
                box.ReadOnly = true;
                box.ScrollBars = ScrollBars.Both;
                box.WordWrap = false;
                box.Dock = DockStyle.Fill;
                box.Font = Theme.FBody;
                box.BackColor = Theme.White;
                box.Text = text;

                Panel bottom = new Panel();
                bottom.Dock = DockStyle.Bottom;
                bottom.Height = Dpi.Px(52);
                bottom.BackColor = Theme.White;

                SoftButton copy = new SoftButton();
                copy.Kind = SoftKind.Primary;
                copy.Text = "复制";
                copy.Size = Dpi.Sz(88, 30);
                copy.Click += delegate
                {
                    try
                    {
                        // 复制失败时定时器重试，不阻塞界面
                        Program.SetClipboardAsync(text, delegate (bool ok)
                        {
                            if (f.IsDisposed) return;
                            if (ok) f.Close();
                            else MessageBox.Show("复制失败：剪贴板被别的程序占着，稍后再点一次", "严父");
                        });
                    }
                    catch (Exception ex) { MessageBox.Show("复制失败：" + ex.Message, "严父"); }
                };

                SoftButton cancel = new SoftButton();
                cancel.Kind = SoftKind.Ghost;
                cancel.Text = "取消";
                cancel.Size = Dpi.Sz(76, 30);
                cancel.Click += delegate { f.Close(); };

                bottom.Controls.Add(copy);
                bottom.Controls.Add(cancel);
                bottom.Resize += delegate
                {
                    copy.Location = new Point(bottom.Width - Dpi.Px(20) - copy.Width, Dpi.Px(11));
                    cancel.Location = new Point(copy.Left - Dpi.Px(8) - cancel.Width, Dpi.Px(11));
                };

                f.Controls.Add(box);
                f.Controls.Add(bottom);
                f.ShowDialog(this);
            }
        }

        void Ghost(string text, int x, int w, EventHandler onClick)
        {
            SoftButton b = new SoftButton();
            b.Kind = SoftKind.Ghost;
            b.Text = text;
            b.Size = new Size(Dpi.Px(w), Dpi.Px(28));
            b.Location = new Point(Dpi.Px(x), cur);
            b.Click += onClick;
            Controls.Add(b);
        }

        void Row(string title, string key, string def)
        {
            Label t = new Label();
            t.Text = title;
            t.Font = Dpi.F(10.5f, FontStyle.Bold);
            t.ForeColor = Theme.Ink;
            t.AutoSize = false;
            t.Size = Dpi.Sz(170, 24);
            t.Location = new Point(Dpi.Px(22), cur + Dpi.Px(4));
            t.BackColor = Theme.White;
            Controls.Add(t);

            ToggleSwitch s = new ToggleSwitch();
            s.On = Cfg.Get(key, def) != "0";
            s.Location = new Point(Dpi.Px(340) - Dpi.Px(68), cur + Dpi.Px(1));
            string k = key;
            s.Toggled = delegate
            {
                MainForm f = Owner as MainForm;
                if (f != null)
                {
                    // 写失败要当场说：模态窗后面主窗状态栏看不见
                    if (!f.SetCfgSafe(k, s.On ? "1" : "0"))
                    {
                        s.On = !s.On;   // 回滚视觉状态
                        MessageBox.Show(this, "这个开关没保存上（配置写不进去）。\n原因：config.ini 被占用或只读。\n下一步：关掉占用它的程序再试，或看「设置 → 运行日志」。",
                            "严父", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                }
                else if (!Cfg.Set(k, s.On ? "1" : "0"))
                {
                    s.On = !s.On;
                }
                if (k == "dev") { Build(); return; }
                if (f != null) f.ApplySwitches();
            };
            Controls.Add(s);

            cur += Dpi.Px(46);
        }
    }


    class HelpForm : Form
    {
        public HelpForm()
        {
            Text = Brand.Name + " · 帮助";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            ClientSize = Dpi.Sz(720, 620);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.White;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;

            RichTextBox box = new RichTextBox();
            box.Dock = DockStyle.Fill;
            box.BorderStyle = BorderStyle.None;
            box.BackColor = Theme.White;
            box.ForeColor = Theme.Ink;
            box.Font = Dpi.F(10f, FontStyle.Regular);
            box.ReadOnly = true;
            box.ScrollBars = RichTextBoxScrollBars.Vertical;
            box.Text = "版本：" + Brand.DisplayVersion + "\r\n\r\n" + Body;

            Panel pad = new Panel();
            pad.Dock = DockStyle.Fill;
            pad.Padding = Dpi.Pad(22, 18, 18, 14);
            pad.BackColor = Theme.White;
            pad.Controls.Add(box);
            Controls.Add(pad);
        }

        const string Body =
@"严父 · 帮助

这一页只讲一件事：界面上每个能点的地方，点下去会发生什么。
顺序跟你眼睛看到的差不多 —— 左边、上边、中间、桌面右下角。


一、左边这一栏

＋ 新建任务
    在这个工作区里再开一件事。
    还没有工作区的时候，它只在底下提示你先建一个，不会硬建。

＋ 新建工作区
    挑一个文件夹当这摊活的窝。点完左边就多一行。

（还没有工作区）
    不是按钮，是提醒你上面那个还没点过。

工作区那一行
    点一下：把它下面的任务收起来，或者展开。
    点行末的 ⋯：重命名、打开文件夹、归档、删除。

任务那一行
    点一下：右边切到这个任务。
    点行末的 ⋯：打开产出文件夹、归档这个任务、重命名、打开任务文件夹、删除。

已归档任务 N
    点一下：展开 / 收起收起来的那一堆。东西都还在，只是不占地方。

归档里的某一条
    点一下：把它放回来。

设置
    点一下：开设置窗口。开关都在里头，见第七节。

栏边那条竖线
    按住左右拖：调这一栏多宽（180～320）。
    双击：回默认宽度。


二、右上那块卡（你现在打开的这个任务）

工单
    这块卡的名字。下面一行一张单，就是这个任务干过的所有活。

选一个 AI 当主管 / 换主管
    点开列表挑一个。挑完它就是这个任务的主管。
    列表里还有「添加一个 AI Agent…」，认不出你的 AI 时从这儿自己加。

主管：某某　／　还没选主管
    现在是谁在管。空着的时候点「叫主管」，会先让你选。

叫主管
    把一段交代活儿的话复制到剪贴板。你粘给那个 AI，
    它就知道自己该干什么、东西往哪放。

AI Agents
    电脑上认得的 AI，一张卡一个。
    卡上那个点：绿色＝正开着，灰色＝装了没开，浅灰＝没装。
    描金边那张，是当前任务的主管。
    卡片左键点它没有动作，右键才出菜单。

↻ 重新检测
    再扫一遍。刚装完新 AI 却没出现，点这个。

▾ 收起 / ▸ 展开
    把这一堆卡片收起来，或者放出来。

已忽略 N 个
    只有忽略过 AI 才出现。点开能把它们「放回来」或「全部放回」。


三、看板：一张单一行

八列：编号、派单人、接单人、工单标题、产物位置、创建时间、修改时间、状态。
前六列拿眼睛看，后两列用手：

看板第二行是筛选和搜索：
    全部 / 进行中 / 要看一下 / 待转告 四个页签，点一下只看那一类。
    右边搜索框能搜编号、标题、派单人、接单人、产物位置；Esc 清空。
    两个条件会叠在一起，底部会写「筛出 N 个」。

产物位置
    点一下：这一行的东西在哪，复制到剪贴板。
    双击这一行：直接打开那个位置。

右键这一行：
    把回执转告主管（复制 + 顶窗口）
        回执内容复制好，窗口顶到最前，你直接粘给主管。
    主管已经处理了
        你确认主管那边收下这件活了。
    撤销我的确认（回到已完成）
        上面两条点错了，用这个退回去。
    重命名这个文件… / 忽略这张单（只在文件名异常时出现）
        改名后程序重新认；忽略会把文件移到任务下的「忽略」文件夹，不删。
    复制位置 / 打开位置
        不用双击也能走这两条路。
    打开这个任务的产出 / 打开这个任务
        一步跳到对应文件夹。
    把 30 天前的旧条收起来
        太老的条从看板上拿下去，文件一份不动。


四、状态那两个字是什么意思

待执行    派下去了，还没人接。
执行中    有人接走了，正在干。
已完成    干完了，东西也放到位了。
已提交    你点过「把回执转告主管」。
已处理    你点过「主管已经处理了」。

后面可能跟一句「· 疑卡」：接了超过一天还没交。
它只是提醒你去看一眼，状态还是执行中，不是新状态。

下面这几种不是状态，是出问题了，也都不算完成：

地址没写    回执里没写东西放在哪。
地址不全    写了，但不是能直接打开的完整路径。
地址失效    写了路径，可那儿是空的，或者文件已经没了。
地址读不到  文件在，但程序没权限读（被占用或权限不够）。
产物为空    路径在，但文件是 0 字节。空占位不算交付。
撞号        同一个编号出现了两张单。编号后面带 ⚠，
            两行都留着，不合并，你自己看一眼该留哪个。
文件名异常  文件名里没有编号，或者编号不合规。编号后面带 ⚠名；
            右键能「重命名这个文件」或「忽略这张单」。


五、桌面那个小球

按住拖    挪到屏幕别处。位置会记住。
单击      把主窗口叫出来。
悬停      停半秒，旁边浮出一行字：现在干到哪了。
右键      打开严父 / 叫主管 / 设置 / 使用说明 /
          切工作区 / 隐藏浮窗 / 退出。

球右上角一个数字
    你没看的时候，它交了几件。看一眼就清了。

球旁边常驻那行字
    设置里「气泡提示」开着才一直挂着。交活时会换成提醒。

托盘图标（屏幕右下角那片小图标）
    左键点一下开主窗，右键是上面那套菜单，双击也开主窗。


六、点 × 不等于退出

点右上角 × 只是收进托盘，程序照跑、照盯，球也在。
真要它停：托盘右键「退出」。


七、设置里那几个开关

桌面浮窗      关掉：小球和气泡都不出现。
气泡提示      关掉：什么气泡都不弹，包括交活提醒。
声音提示      关掉：一声不响。
开发者模式    排查问题用的，平时别碰。

这一页还有几个按钮：
帮助          就是这一页。
运行日志      打开日志文件。出毛病了，把它给能看代码的人。
已忽略 N 个    同上，把你忽略过的 AI 放回来。
自定义/疑似AI 管理已保存的自定义 AI，并确认扫描发现的疑似 AI（无 exe 时可给它指定 .exe）。
              它与选主管里的「添加一个 AI Agent…（手动选 exe）」分工不同：那边是手动新建，这边是管理与确认扫描结果。
复制诊断摘要  版本、架构、开关、工单统计，不含路径和标题，
              出毛病时直接粘给维护者。


八、常问的几件

AI 没被认出来？
    先点「↻ 重新检测」。还不行，就在 AI Agents 那边自己加一个，
    选它的 .exe。

删了能找回来吗？
    归档的能放回来；删除的进回收站。

会不会动我别的东西？
    只在工作区那个文件夹里建它自己要用的东西，不联网、不上传。


九、版权与免责

署名      B站 @痒局长　·　GitHub @AinJuZen
版权      © 2026 痒局长
提供方式  本软件按「原样」提供，不包含任何明示或默示保证。
许可      MIT License——可自由使用、修改、分发（含商用）；保留署名与许可声明（详见 LICENSE）。
责任      使用本软件及所管理 AI 的产物，风险由使用者自行承担。
关系      与所管理的 AI/软件厂商无隶属、无背书关系。

底栏那一行也能点，点开就是这六条。
";    }

    // ---------------- 入口 ----------------

    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] static extern IntPtr FindWindow(string cls, string title);

        static readonly string LogPath = PickLogPath();
        static readonly object LogLock = new object();
        // 最近一次真正写成功的路径：主路径写不进去会改道 %TEMP%，LogFile 要跟着走
        static string logWrittenPath = "";

        // 最近一次未处理异常（脱敏后一行），设置里的「复制诊断摘要」用
        public static string LastIssue = "";

        static string DescribeIssue(Exception ex)
        {
            if (ex == null) return "未知异常";
            string s = ex.GetType().Name + "：" + (ex.Message ?? "");
            try
            {
                // 顺序很重要：先把路径整段换掉，再替换用户目录/临时目录前缀。
                // 反过来会把盘符先吃掉，后面的路径正则一条都不匹配。
                // 引号里的路径可能跨行：先在整段文本上吃一次（单引号里有 O'Brien，仍留给逐行规则）
                s = Regex.Replace(s, @"""[A-Za-z]:\\[\s\S]*?""", "<路径>");
                s = Regex.Replace(s, @"""\\\\[\s\S]*?""", "<路径>");
                // 先按行切：.NET 文件类异常消息常带换行，$ 只有逐行跑才算行尾
                string[] segs = s.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
                for (int li = 0; li < segs.Length; li++) segs[li] = RedactLine(segs[li]);
                s = string.Join("\n", segs);

                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (!string.IsNullOrEmpty(home)) s = s.Replace(home, "%USERPROFILE%");
                string temp = Path.GetTempPath().TrimEnd('\\');
                if (!string.IsNullOrEmpty(temp)) s = s.Replace(temp, "%TEMP%");
                string user = Environment.UserName;
                // 纯子串替换会把 user32.dll 改成 %USER%32.dll；按词边界、且太短不换
                if (!string.IsNullOrEmpty(user) && user.Length >= 4)
                    s = Regex.Replace(s, "(?<![A-Za-z0-9_])" + Regex.Escape(user) + "(?![A-Za-z0-9_])",
                        "%USER%", RegexOptions.IgnoreCase);
            }
            catch (Exception rex)
            {
                // 脱敏失败不能把原文漏出去：宁可少信息，也不能带真实路径
                try { Log("脱敏失败：" + rex.Message); } catch { }
                return "未知异常（脱敏失败，详见运行日志）";
            }
            s = s.Replace("\r", " ").Replace("\n", " ");
            if (s.Length > 240) s = s.Substring(0, 240) + "…";
            return s;
        }

        // 单行脱敏：多行消息先切行，$ 才是行尾（V39 回执 P2-B）
        static string RedactLine(string s)
        {
            // 1) 引号里的整段路径：允许空格、单引号，吃到最后一个引号
            s = Regex.Replace(s, @"""[A-Za-z]:\\[^\r\n]*""", "<路径>");
            s = Regex.Replace(s, @"'[A-Za-z]:\\[^\r\n]*'", "<路径>");
            s = Regex.Replace(s, @"""\\\\[^\r\n]*""", "<路径>");
            s = Regex.Replace(s, @"'\\\\[^\r\n]*'", "<路径>");
            // 2) 到扩展名为止（允许路径里有空格）；盘符前不能是字母，避免 https://
            s = Regex.Replace(s, @"(?<![A-Za-z0-9_])[A-Za-z]:\\[^\r\n""<>|]*?\.\w{1,8}(?=\s|$|[，。；、）)\]""'])", "<路径>");
            s = Regex.Replace(s, @"(?<![A-Za-z0-9_])[A-Za-z]:/[^\r\n""<>|]*?\.\w{1,8}(?=\s|$|[，。；、）)\]""'])", "<路径>");
            // 2b) 带扩展名的 UNC
            s = Regex.Replace(s, @"\\\\[^\\\s\r\n""<>|]+\\[^\r\n""<>|]*?\.\w{1,8}(?=\s|$|[，。；、）)\]""'])", "<路径>");
            // 2c) 无扩展名目录：吃到中文标点或行尾；半角冒号不算边界（它是下一个盘符的一部分）
            s = Regex.Replace(s, @"(?<![A-Za-z0-9_])[A-Za-z]:\\[^\r\n""<>|]*?[：，。；、）)\]]", "<路径>");
            s = Regex.Replace(s, @"(?<![A-Za-z0-9_])[A-Za-z]:\\[^\r\n""<>|]*$", "<路径>");
            s = Regex.Replace(s, @"\\\\[^\\\s\r\n""<>|]+\\[^\r\n""<>|]*?[：，。；、）)\]]", "<路径>");
            s = Regex.Replace(s, @"\\\\[^\\\s\r\n""<>|]+\\[^\r\n""<>|]*$", "<路径>");
            // 3) 不含空格的路径
            s = Regex.Replace(s, @"(?<![A-Za-z0-9_])[A-Za-z]:\\[^\s\r\n\t""<>|]*", "<路径>");
            s = Regex.Replace(s, @"(?<![A-Za-z0-9_])[A-Za-z]:/[^\s\r\n\t""<>|]*", "<路径>");
            // 4) UNC（不含空格；至少 服务器名\共享名 两段，避免误伤正文里的两个反斜杠）
            s = Regex.Replace(s, @"\\\\[^\\\s\r\n\t""<>|]+\\[^\s\r\n\t""<>|]+", "<路径>");
            // 5) 裸盘符只在后面是空白/结束时换，避免「选项 A:取消」被误伤
            s = Regex.Replace(s, @"(?<![A-Za-z0-9_])[A-Za-z]:(?=\s|$)", "<路径>");
            return s;
        }

        static string PickLogPath()
        {
            // 优先写在程序旁边，好找；写不进去就用临时目录
            try
            {
                string dir = Path.GetDirectoryName(Application.ExecutablePath);
                string p = Path.Combine(dir, "严父_运行日志.txt");
                File.AppendAllText(p, "", Encoding.UTF8);
                return p;
            }
            catch { return Path.Combine(Path.GetTempPath(), "严父_运行日志.txt"); }
        }

        // 返回最近一次实际写入的路径（主路径被占用时是 %TEMP% 的兜底文件）
        public static string LogFile
        {
            get
            {
                string p = logWrittenPath;
                return string.IsNullOrEmpty(p) ? LogPath : p;
            }
        }

        public static void Log(string line)
        {
            lock (LogLock)
            {
                try
                {
                    string p = LogPath;
                    try
                    {
                        // 超过 2 MB 轮转一份；.1 被占用时换带时间戳的名字，最后兜底截断
                        if (File.Exists(p) && new FileInfo(p).Length > 2 * 1024 * 1024)
                        {
                            bool moved = false;
                            string bak = p + ".1";
                            try
                            {
                                if (File.Exists(bak)) { try { File.SetAttributes(bak, FileAttributes.Normal); } catch { } File.Delete(bak); }
                                File.Move(p, bak);
                                moved = true;
                            }
                            catch { }
                            if (!moved)
                            {
                                try { File.Move(p, p + "." + DateTime.Now.ToString("yyyyMMddHHmmssfff") + "." + Guid.NewGuid().ToString("N").Substring(0, 4) + ".bak"); moved = true; }
                                catch { }
                            }
                            if (!moved) { try { File.WriteAllText(p, ""); } catch { } }
                            // 时间戳 .bak 只留最近 3 个：.1 长期被占用时目录不会线性膨胀
                            try
                            {
                                string dir = Path.GetDirectoryName(p);
                                string pat = Path.GetFileName(p) + ".*.bak";
                                FileInfo[] baks = new DirectoryInfo(dir).GetFiles(pat);
                                if (baks.Length > 3)
                                {
                                    Array.Sort(baks, delegate (FileInfo x, FileInfo y) { return y.LastWriteTime.CompareTo(x.LastWriteTime); });
                                    for (int i = 3; i < baks.Length; i++)
                                    {
                                        try { File.SetAttributes(baks[i].FullName, FileAttributes.Normal); } catch { }
                                        try { baks[i].Delete(); } catch { }
                                    }
                                }
                            }
                            catch { }
                        }
                    }
                    catch { }
                    string one = DateTime.Now.ToString("HH:mm:ss.fff") + "  " + line + Environment.NewLine;
                    try { File.AppendAllText(p, one, Encoding.UTF8); logWrittenPath = p; }
                    catch
                    {
                        // 日志被别的程序独占时，至少还能落到临时目录
                        string alt = Path.Combine(Path.GetTempPath(), "严父_运行日志.txt");
                        try { File.AppendAllText(alt, one, Encoding.UTF8); logWrittenPath = alt; } catch { }
                    }
                }
                catch { }
            }
        }

        [DllImport("user32.dll", SetLastError = true)] static extern bool OpenClipboard(IntPtr hWndNewOwner);
        [DllImport("user32.dll", SetLastError = true)] static extern bool EmptyClipboard();
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr GetClipboardData(uint uFormat);
        [DllImport("user32.dll", SetLastError = true)] static extern bool CloseClipboard();
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr GlobalLock(IntPtr hMem);
        [DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr hMem);
        [DllImport("kernel32.dll")] static extern IntPtr GlobalFree(IntPtr hMem);

        const uint CF_UNICODETEXT = 13;
        const uint GMEM_MOVEABLE = 0x0002;

        // 自写一次一发：绕开 .NET Clipboard.SetText 内部的 10 次 × 100ms 重试（单次就冻 UI 约 1.1 秒）
        // Keep ownership through readback. Only the operation and error code are diagnostic.
        [ThreadStatic] internal static string ClipDiagnostic;
        static bool ClipError(string stage)
        {
            ClipDiagnostic = stage + ":" + Marshal.GetLastWin32Error();
            return false;
        }

        public static bool SetClipboard(string text)
        {
            ClipDiagnostic = "start";
            text = text ?? "";
            if (text.IndexOf('\0') >= 0) { ClipDiagnostic = "embedded-null"; return false; }
            IntPtr mem = IntPtr.Zero;
            bool closed = false, verified = false;
            try
            {
                byte[] data = Encoding.Unicode.GetBytes(text + "\0");
                mem = GlobalAlloc(GMEM_MOVEABLE, (UIntPtr)(uint)data.Length);
                if (mem == IntPtr.Zero) return ClipError("alloc");
                IntPtr dst = GlobalLock(mem);
                if (dst == IntPtr.Zero) return ClipError("write-lock");
                try { Marshal.Copy(data, 0, dst, data.Length); }
                finally { GlobalUnlock(mem); }
                using (Control owner = new Control())
                {
                    if (!OpenClipboard(owner.Handle)) return ClipError("open");
                    try
                    {
                        if (!EmptyClipboard()) return ClipError("empty");
                        if (SetClipboardData(CF_UNICODETEXT, mem) == IntPtr.Zero) return ClipError("set");
                        mem = IntPtr.Zero;
                        IntPtr h = GetClipboardData(CF_UNICODETEXT);
                        if (h == IntPtr.Zero) return ClipError("read");
                        IntPtr src = GlobalLock(h);
                        if (src == IntPtr.Zero) return ClipError("read-lock");
                        try { verified = string.Equals(Marshal.PtrToStringUni(src), text, StringComparison.Ordinal); }
                        finally { GlobalUnlock(h); }
                    }
                    finally { closed = CloseClipboard(); if (!closed) ClipError("close"); }
                }
                if (closed) ClipDiagnostic = verified ? "verified" : "mismatch";
                return closed && verified;
            }
            catch (Exception ex) { ClipDiagnostic = ex.GetType().Name; return false; }
            finally { if (mem != IntPtr.Zero) GlobalFree(mem); }
        }

        // 同一时刻只保留一条重试链：连点「复制」不会叠出多个 Timer
        static Timer clipTimer;
        static int clipSession;
        static Action<bool, string> clipPending;

        // 兼容旧调用：只关心成功/失败
        public static void SetClipboardAsync(string text, Action<bool> done)
        {
            SetClipboardAsync(text, delegate (bool ok, string reason)
            {
                if (done != null) done(ok);
            });
        }

        // reason：失败原因（旧链被顶掉 / 剪贴板被占）；成功为空
        public static void SetClipboardAsync(string text, Action<bool, string> done)
        {
            // 先作废旧链，再走成功快路径：否则旧链下一个 tick 会把新内容盖回去（DSH 152 P2）
            int session = ++clipSession;
            Action<bool, string> oldPending = clipPending;
            clipPending = null;
            StopClipTimer();
            // 旧链被顶掉也要给那次点击一个回调，但不能谎报“剪贴板被占”
            if (oldPending != null) SafeDone(oldPending, false, "已被新的复制请求取代");
            if (SetClipboard(text)) { SafeDone(done, true, ""); return; }
            clipPending = done;
            int left = 10;
            Timer t = new Timer();
            clipTimer = t;
            t.Interval = 200;
            t.Tick += delegate
            {
                t.Stop();
                if (session != clipSession) { t.Dispose(); return; }   // 新链入口已把旧 pending 回调
                if (SetClipboard(text)) { t.Dispose(); clipPending = null; if (clipTimer == t) clipTimer = null; SafeDone(done, true, ""); return; }
                if (--left <= 0) { t.Dispose(); clipPending = null; if (clipTimer == t) clipTimer = null; SafeDone(done, false, "剪贴板被别的程序占着"); }
                else t.Start();
            };
            t.Start();
        }

        static void StopClipTimer()
        {
            Timer old = clipTimer;
            clipTimer = null;
            if (old == null) return;
            try { old.Stop(); old.Dispose(); } catch { }
        }

        // 回调里可能有已关闭窗体/状态栏：异常不能冒到全局处理器，但要留痕
        static void SafeDone(Action<bool> done, bool ok)
        {
            if (done == null) return;
            try { done(ok); }
            catch (Exception ex) { try { Log("剪贴板回调异常：" + ex.Message); } catch { } }
        }

        static void SafeDone(Action<bool, string> done, bool ok, string reason)
        {
            if (done == null) return;
            try { done(ok, reason ?? ""); }
            catch (Exception ex) { try { Log("剪贴板回调异常：" + ex.Message); } catch { } }
        }

        // 同一 key 在 seconds 内只写一条：扫盘持久故障时别按轮询刷屏
        // value 是“到期时间”，清理只删已到期项；不再删最旧一半，避免把还在窗口内的 key 挤掉后级联重放（V48.2 复评 P3-2）
        static readonly Dictionary<string, DateTime> LogThrottle = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        static DateTime LastLogThrottleCleanup = DateTime.MinValue;
        static readonly TimeSpan LogThrottleCleanupEvery = TimeSpan.FromMinutes(1);

        public static void LogEvery(string key, string line, int seconds)
        {
            DateTime now = DateTime.Now;
            lock (LogThrottle)
            {
                DateTime expiry;
                if (LogThrottle.TryGetValue(key, out expiry) && now < expiry) return;
                LogThrottle[key] = now.AddSeconds(seconds);
                // 全表清理限频：最多每分钟一次，避免大量 key 时每次调用都 O(N) 扫（V48.3 复评 P3）
                if (LogThrottle.Count > 512 && (now - LastLogThrottleCleanup) >= LogThrottleCleanupEvery)
                {
                    LastLogThrottleCleanup = now;
                    List<string> stale = new List<string>();
                    foreach (KeyValuePair<string, DateTime> kv in LogThrottle)
                        if (kv.Value <= now) stale.Add(kv.Key);
                    foreach (string k in stale) LogThrottle.Remove(k);
                }
            }
            Log(line);
        }

        sealed class LogStampInfo
        {
            public string Stamp;
            public DateTime SeenUtc;
        }

        static readonly Dictionary<string, LogStampInfo> LogStamp = new Dictionary<string, LogStampInfo>(StringComparer.OrdinalIgnoreCase);
        const int LogStampHighWater = 8192;
        static readonly TimeSpan LogStampMaxIdle = TimeSpan.FromMinutes(30);
        static DateTime LastLogStampCleanupUtc = DateTime.MinValue;
        static readonly TimeSpan LogStampCleanupEvery = TimeSpan.FromMinutes(1);

        // 同一路径 + 同一 mtime 只写一条：坏文件不改，就不按扫描周期重复刷（工单 138 问题 5）。
        // 键是路径，正常情况下一个坏路径一条；超过高水位时只清理 30 分钟没再见的僵尸键，
        // 仍活跃的坏文件不淘汰，避免 8192 以上级联全刷；清理限频每分钟一次，避免 O(N²)（V48.3 复评 P3）。
        public static void LogOncePerStamp(string key, string stamp, string line)
        {
            DateTime now = DateTime.UtcNow;
            lock (LogStamp)
            {
                LogStampInfo info;
                if (LogStamp.TryGetValue(key, out info))
                {
                    info.SeenUtc = now;
                    if (info.Stamp == (stamp ?? "")) return;
                    info.Stamp = stamp ?? "";
                }
                else
                {
                    LogStamp[key] = new LogStampInfo { Stamp = stamp ?? "", SeenUtc = now };
                }
                if (LogStamp.Count > LogStampHighWater && (now - LastLogStampCleanupUtc) >= LogStampCleanupEvery)
                {
                    LastLogStampCleanupUtc = now;
                    List<string> stale = new List<string>();
                    foreach (KeyValuePair<string, LogStampInfo> kv in LogStamp)
                        if ((now - kv.Value.SeenUtc) > LogStampMaxIdle) stale.Add(kv.Key);
                    foreach (string k in stale) LogStamp.Remove(k);
                    // 仍 > 高水位说明当前活跃坏文件超过 8192；保留活跃项，内存换正确去重
                }
            }
            Log(line);
        }

        [STAThread]
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static void RunGui()
        {
            Log("=== 进程启动 · 严父 " + Brand.DisplayVersion + " ===");
            try { Log("配置：" + Cfg.PathFile()); } catch { }
            AppDomain.CurrentDomain.UnhandledException += delegate (object s, UnhandledExceptionEventArgs a)
            {
                string detail = a.ExceptionObject == null ? "null" : a.ExceptionObject.ToString();
                LastIssue = DescribeIssue(a.ExceptionObject as Exception);
                Log("!!! 未处理异常: " + detail);
            };
            System.Windows.Forms.Application.ThreadException += delegate (object s, System.Threading.ThreadExceptionEventArgs a)
            {
                LastIssue = DescribeIssue(a.Exception);
                Log("!!! 界面线程异常: " + a.Exception.Message + "\n" + a.Exception.StackTrace);
                try
                {
                    MessageBox.Show("出了个错，程序还活着：\n\n" + a.Exception.Message +
                        "\n\n日志在：" + LogFile, "严父", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                catch { }
            };
            System.Windows.Forms.Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);

            bool mine;
            using (System.Threading.Mutex mutex = new System.Threading.Mutex(true, "Local\\yanfu_gui_v13", out mine))
            {
                if (!mine)
                {
                    Log("已经有实例在跑，本次启动退出");
                    // 按“自己的进程名”找主窗口：试用版进程名不是 DRAF，硬编码会匹配 0 个
                    IntPtr h = IntPtr.Zero;
                    try
                    {
                        string myName = Process.GetCurrentProcess().ProcessName;
                        List<Process> cand = new List<Process>();
                        cand.AddRange(Process.GetProcessesByName(myName));
                        if (!myName.Equals("DRAF", StringComparison.OrdinalIgnoreCase))
                        {
                            try { cand.AddRange(Process.GetProcessesByName("DRAF")); } catch { }
                        }
                        foreach (Process p in cand)
                        {
                            if (p.Id == Process.GetCurrentProcess().Id) continue;
                            if (p.MainWindowHandle != IntPtr.Zero) { h = p.MainWindowHandle; break; }
                        }
                    }
                    catch { }
                    if (h != IntPtr.Zero) { ShowWindow(h, 9); SetForegroundWindow(h); }
                    else
                    {
                        // 窗口没找到（可能收在托盘里）：给个提示，不要静默退出
                        string pname = Process.GetCurrentProcess().ProcessName;
                        MessageBox.Show(
                            "严父已经在运行了。\n\n它可能收在托盘里：请看任务栏右下角的「^」，或者任务管理器里找 " + pname + " 进程结束它。",
                            "严父", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    return;
                }
                try
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Log("准备建主窗口");
                    MainForm form = new MainForm();
                    Log("主窗口建好了，进入消息循环");
                    Application.Run(form);
                    Log("=== 消息循环结束（正常退出）===");
                }
                catch (Exception ex)
                {
                    Log("!!! 启动失败: " + ex.ToString());
                    try
                    {
                        MessageBox.Show("启动失败：\n\n" + ex.Message + "\n\n详细日志：\n" + LogFile,
                            "严父 · 启动失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    catch { }
                }
            }
        }
    }
}
