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
using System.Security.Cryptography;
using System.Text;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace YanFu
{
    // ---------------- DPI ----------------

    static class Dpi
    {
        static float scale = 0f;

        public static float Scale
        {
            get
            {
                if (scale <= 0f)
                {
                    try
                    {
                        using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                            scale = g.DpiX / 96f;
                    }
                    catch { scale = 1f; }
                    if (scale <= 0f) scale = 1f;
                }
                return scale;
            }
        }

        public static int Px(int v) { return (int)Math.Round(v * Scale); }
        public static Size Sz(int w, int h) { return new Size(Px(w), Px(h)); }
        public static Point Pt(int x, int y) { return new Point(Px(x), Px(y)); }
        public static Padding Pad(int l, int t, int r, int b)
        {
            return new Padding(Px(l), Px(t), Px(r), Px(b));
        }
        public static Font F(float size, FontStyle style)
        {
            return new Font("Microsoft YaHei UI", size * Scale, style);
        }
    }

    // ---------------- 主题 ----------------

    static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(246, 247, 249);
        // 文件夹小图标（侧栏工作区行、空状态用）
        public static void FolderGlyph(Graphics g, Rectangle r, Color c)
        {
            using (Pen pen = new Pen(c, 1.4f))
            {
                int tabW = (int)(r.Width * 0.45f);
                using (GraphicsPath p = new GraphicsPath())
                {
                    p.AddLine(r.Left, r.Bottom, r.Left, r.Top + r.Height / 5);
                    p.AddLine(r.Left, r.Top + r.Height / 5, r.Left + tabW, r.Top + r.Height / 5);
                    p.AddLine(r.Left + tabW, r.Top, r.Left + tabW + r.Width / 5, r.Top);
                    p.AddLine(r.Left + tabW + r.Width / 5, r.Top, r.Right, r.Top + r.Height / 4);
                    p.AddLine(r.Right, r.Top + r.Height / 4, r.Right, r.Bottom);
                    p.AddLine(r.Right, r.Bottom, r.Left, r.Bottom);
                    p.CloseFigure();
                    g.DrawPath(pen, p);
                }
            }
        }
        public static readonly Color Side = Color.FromArgb(247, 248, 250);
        public static readonly Color White = Color.White;
        public static readonly Color Ink = Color.FromArgb(28, 30, 36);
        public static readonly Color Sub = Color.FromArgb(96, 100, 110);
        public static readonly Color Muted = Color.FromArgb(150, 155, 165);
        public static readonly Color Line = Color.FromArgb(228, 231, 236);
        public static readonly Color Hover = Color.FromArgb(238, 240, 244);
        public static readonly Color Accent = Color.FromArgb(47, 111, 237);
        public static readonly Color AccentSoft = Color.FromArgb(233, 240, 255);
        public static readonly Color AccentSoftHover = Color.FromArgb(220, 232, 255);
        public static readonly Color Gold = Color.FromArgb(178, 132, 40);
        public static readonly Color GoldSoft = Color.FromArgb(252, 246, 230);
        public static readonly Color GoldLine = Color.FromArgb(240, 217, 168);
        public static readonly Color Success = Color.FromArgb(28, 148, 88);
        public static readonly Color SuccessSoft = Color.FromArgb(230, 247, 238);
        public static readonly Color Warning = Color.FromArgb(196, 122, 20);
        public static readonly Color WarningSoft = Color.FromArgb(255, 246, 230);
        public static readonly Color Danger = Color.FromArgb(200, 60, 60);
        public static readonly Color DangerSoft = Color.FromArgb(253, 236, 236);

        public static readonly Font FName = Dpi.F(11f, FontStyle.Bold);
        public static readonly Font FRowName = Dpi.F(10.5f, FontStyle.Bold);
        public static readonly Font FTitle = Dpi.F(16f, FontStyle.Bold);
        public static readonly Font FBody = Dpi.F(9.5f, FontStyle.Regular);
        public static readonly Font FSmall = Dpi.F(8.5f, FontStyle.Regular);
        public static readonly Font FTiny = Dpi.F(7.5f, FontStyle.Regular);
        public static readonly Font FButton = Dpi.F(9.5f, FontStyle.Bold);

        public static GraphicsPath Round(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            int d = Math.Max(2, radius * 2);
            if (d > r.Width) d = Math.Max(2, r.Width);
            if (d > r.Height) d = Math.Max(2, r.Height);
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Fill(Graphics g, Rectangle r, int radius, Color c)
        {
            using (GraphicsPath p = Round(r, radius))
            using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, p);
        }

        public static void Stroke(Graphics g, Rectangle r, int radius, Color c, float w)
        {
            using (GraphicsPath p = Round(r, radius))
            using (Pen pen = new Pen(c, w)) g.DrawPath(pen, p);
        }

        public static int TextWidth(Graphics g, string s, Font f)
        {
            if (string.IsNullOrEmpty(s) || f == null) return 0;
            return TextRenderer.MeasureText(g, s, f, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.NoPadding).Width;
        }

        public static void Pill(Graphics g, Rectangle r, string text, Color fill, Color fore, Font f)
        {
            Fill(g, r, r.Height / 2, fill);
            TextRenderer.DrawText(g, text, f, r, fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    // ---------------- 品牌 ----------------


    static class Flags
    {
        // 定稿前改成 false：设置里的四个自测入口全部隐藏（代码留着，排障时再打开）
        public const bool SelfTestTools = true;
    }

    // 提示音：自己合成一段柔和的「叮—咚」，不用系统那个刺耳的 Asterisk
    static class Chime
    {
        static System.Media.SoundPlayer player;

        public static void Play()
        {
            try
            {
                if (player == null) player = new System.Media.SoundPlayer(BuildWav());
                player.Play();
            }
            catch { }
        }

        // 44.1k / 16bit / 单声道：A5 → D6，指数衰减，起音带 15ms 淡入
        static System.IO.Stream BuildWav()
        {
            int rate = 44100;
            double[] notes = new double[] { 880.0, 1174.66 };
            int per = (int)(rate * 0.13);
            int total = per * notes.Length + rate / 10;
            short[] data = new short[total];

            for (int n = 0; n < notes.Length; n++)
            {
                double f = notes[n];
                int start = n * per;
                for (int i = 0; i < per; i++)
                {
                    double t = (double)i / rate;
                    double env = Math.Exp(-6.0 * t) * Math.Min(1.0, i / (rate * 0.015));
                    double s = Math.Sin(2 * Math.PI * f * t) * 0.5
                             + Math.Sin(2 * Math.PI * f * 2 * t) * 0.12;
                    int idx = start + i;
                    if (idx < total) data[idx] += (short)(s * env * 7000);
                }
            }

            System.IO.MemoryStream ms = new System.IO.MemoryStream();
            System.IO.BinaryWriter w = new System.IO.BinaryWriter(ms);
            int bytes = total * 2;
            w.Write(new char[] { (char)82, (char)73, (char)70, (char)70 });   // RIFF
            w.Write(36 + bytes);
            w.Write(new char[] { (char)87, (char)65, (char)86, (char)69 });   // WAVE
            w.Write(new char[] { (char)102, (char)109, (char)116, (char)32 }); // fmt 
            w.Write(16);
            w.Write((short)1);        // PCM
            w.Write((short)1);        // mono
            w.Write(rate);
            w.Write(rate * 2);
            w.Write((short)2);
            w.Write((short)16);
            w.Write(new char[] { (char)100, (char)97, (char)116, (char)97 }); // data
            w.Write(bytes);
            foreach (short s in data) w.Write(s);
            w.Flush();
            ms.Position = 0;
            return ms;
        }
    }

    static class Buff
    {
        static readonly PropertyInfo Pi =
            typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic);

        public static void On(Control c)
        {
            if (c == null) return;
            try { if (Pi != null) Pi.SetValue(c, true, null); } catch { }
            foreach (Control child in c.Controls) On(child);
        }
    }

    static class Brand
    {
        public const string Name = "严父";
        // 兼容旧引用；新代码用 FileVersion。返回完整四段，和 FileVersion 同口径，
        // 不再冒出三段 0.48.0 的第三套版本（复核 P3-2）。
        public static string Version
        {
            get { return FileVersion; }
        }

        // 日志/诊断显示用：跟 exe 的 AssemblyFileVersion 对齐
        public static string FileVersion
        {
            get
            {
                try
                {
                    System.Diagnostics.FileVersionInfo f =
                        System.Diagnostics.FileVersionInfo.GetVersionInfo(typeof(Brand).Assembly.Location);
                    if (f != null && !string.IsNullOrEmpty(f.FileVersion)) return f.FileVersion;
                }
                catch { }
                // 兜底不能回指 Version：Version 又返回 FileVersion，会互相递归到栈溢出。
                try
                {
                    System.Version v = typeof(Brand).Assembly.GetName().Version;
                    if (v != null) return v.ToString();
                }
                catch { }
                return "0.0.0.0";
            }
        }
        // 界面/标题/诊断显示用的完整版本号：取 AssemblyInformationalVersion（如 0.49.0.0）
        static string displayVersion;
        public static string DisplayVersion
        {
            get
            {
                if (displayVersion != null) return displayVersion;
                string value = null;
                try
                {
                    object[] attrs = typeof(Brand).Assembly.GetCustomAttributes(
                        typeof(System.Reflection.AssemblyInformationalVersionAttribute), false);
                    if (attrs != null && attrs.Length > 0)
                    {
                        string v = ((System.Reflection.AssemblyInformationalVersionAttribute)attrs[0]).InformationalVersion;
                        if (!string.IsNullOrWhiteSpace(v)) value = v.Trim();
                    }
                }
                catch { }
                if (string.IsNullOrWhiteSpace(value)) value = FileVersion;
                displayVersion = value;
                return value;
            }
        }
        public const string Slogan = "Drill Your AI Agents";
        public const string Tagline = "提拔一位AI主管，狠狠军训其它智能体";
        public const string MyFather = "你的严父";
        public const string Credit = "B站 @痒局长　·　GitHub @AinJuZen";
        public const string Copyright = "© 2026 痒局长";
        public const string License = "本软件按「原样」提供，不包含任何明示或默示保证。";
        public const string Disclaimer = "MIT 许可：可自由使用、修改、分发（含商用），保留署名与许可声明。";
        public const string Legal =
            "署名：B站 @痒局长　·　GitHub @AinJuZen\r\n" +
            "版权：© 2026 痒局长\r\n" +
            "提供方式：本软件按「原样」提供，不包含任何明示或默示保证。\r\n" +
            "许可：MIT License——可自由使用、修改、分发（含商用），保留署名与许可声明。\r\n" +
            "责任：使用本软件及所管理 AI 的产物，风险由使用者自行承担。\r\n" +
            "关系：与所管理的 AI/软件厂商无隶属、无背书关系。";

        static Image avatar;
        static Image meme;

        public static Image Avatar
        {
            get { if (avatar == null) avatar = Decode(AVATAR_B64); return avatar; }
        }

        public static Image Meme
        {
            get { if (meme == null) meme = Decode(MEME_B64); return meme; }
        }

        static Image Decode(string b64)
        {
            try
            {
                byte[] b = Convert.FromBase64String(b64);
                using (MemoryStream ms = new MemoryStream(b)) return Image.FromStream(ms);
            }
            catch { return null; }
        }

        const string AVATAR_B64 = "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";
        const string MEME_B64 = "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";
    }

    // ---------------- 文件（原子写） ----------------

    static class Fs
    {
        public static readonly UTF8Encoding Bom = new UTF8Encoding(true);
        public static readonly UTF8Encoding NoBom = new UTF8Encoding(false);

        // 自己刚写过的路径：文件监听用来过滤自写事件（只记最近 2 秒）
        static readonly Dictionary<string, DateTime> selfWrites =
            new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        static readonly object selfLock = new object();

        public static void NoteSelfWrite(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                try { path = Path.GetFullPath(path); } catch { }
                lock (selfLock)
                {
                    selfWrites[path] = DateTime.UtcNow;
                    if (selfWrites.Count > 512)
                    {
                        DateTime cut = DateTime.UtcNow.AddSeconds(-10);
                        List<string> drop = new List<string>();
                        foreach (KeyValuePair<string, DateTime> kv in selfWrites)
                            if (kv.Value < cut) drop.Add(kv.Key);
                        foreach (string k in drop) selfWrites.Remove(k);
                    }
                }
            }
            catch { }
        }

        public static bool IsRecentSelfWrite(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            try
            {
                try { path = Path.GetFullPath(path); } catch { }
                lock (selfLock)
                {
                    DateTime at;
                    return selfWrites.TryGetValue(path, out at) &&
                           (DateTime.UtcNow - at).TotalSeconds <= 2;
                }
            }
            catch { return false; }
        }

        // 同一路径的 .tmp/.old 是固定名：多线程同时写会互相踩踏，进程内统一串行
        static readonly object WriteLock = new object();

        public static bool Write(string path, string text, Encoding enc)
        {
            lock (WriteLock)
            {
            try
            {
                NoteSelfWrite(path);
                NoteSelfWrite(path + ".tmp");
                NoteSelfWrite(path + ".old");
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                string tmp = path + ".tmp";
                File.WriteAllText(tmp, text ?? "", enc ?? NoBom);
                string old = path + ".old";
                // 上次回退留下的旧副本可能就是唯一一份：主文件不在先恢复，别直接删
                if (!File.Exists(path) && File.Exists(old))
                {
                    try { File.Move(old, path); } catch { }
                }
                if (!File.Exists(path)) { File.Move(tmp, path); CleanOld(old); return true; }

                try { if (File.Exists(old)) File.Delete(old); } catch { }

                // 正常路径：Replace 是原子的
                try { File.Replace(tmp, path, null); CleanOld(old); return true; } catch { }

                // 受限环境（沙箱 / 网络盘 / 非 NTFS）：先把原文件挪到 .old，再挪新文件
                // 失败时把 .old 挪回来，绝不让原文件凭空消失
                try
                {
                    try { File.Move(path, old); } catch { }
                    File.Move(tmp, path);
                    CleanOld(old);
                    return true;
                }
                catch
                {
                    try { if (!File.Exists(path) && File.Exists(old)) File.Move(old, path); } catch { }
                }

                // 最后兜底：复制前先留一份旧副本，失败时尽量恢复
                try
                {
                    try { if (File.Exists(path)) File.Copy(path, old, true); } catch { }
                    File.Copy(tmp, path, true);
                    try { File.Delete(tmp); } catch { }
                    CleanOld(old);
                    return true;
                }
                catch (Exception ex)
                {
                    try { if (!File.Exists(path) && File.Exists(old)) File.Move(old, path); } catch { }
                    // 内层失败也要清掉 .tmp，别在用户目录里留垃圾
                    try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                    Program.LogEvery("写文件失败|" + path + "|" + ex.Message,
                        "写文件失败（回退也失败）：" + path + " · " + ex.Message, 60);
                    return false;
                }
            }
            catch (Exception ex)
            {
                try { if (File.Exists(path + ".tmp")) File.Delete(path + ".tmp"); } catch { }
                Program.LogEvery("写文件失败|" + path + "|" + ex.Message,
                    "写文件失败：" + path + " · " + ex.Message, 60);
                return false;
            }
            }
        }

        // 写成功后清掉回退用的 .old，别让它留在工作区里被当成真实文件。
        // 只读属性会跟着 File.Move 过来，先清属性再删。
        static void CleanOld(string old)
        {
            try
            {
                if (!File.Exists(old)) return;
                try { File.SetAttributes(old, FileAttributes.Normal); } catch { }
                File.Delete(old);
            }
            catch { }
        }

        // 边车文件（.yf-status.tsv / .yf-claim.tsv）在任务根目录，加隐藏免得被当垃圾删掉
        // （DeepSeek 116 的 P4）。失败只影响观感，不记日志。
        public static void MarkHidden(string path)
        {
            try
            {
                FileAttributes a = File.GetAttributes(path);
                if ((a & FileAttributes.Hidden) == 0) File.SetAttributes(path, a | FileAttributes.Hidden);
            }
            catch { }
        }

        public static void Quarantine(string path)
        {
            try
            {
                if (!File.Exists(path)) return;
                File.Move(path, path + ".bad");
            }
            catch (Exception ex) { Program.Log("隔离失败：" + path + " · " + ex.Message); }
        }

        public static string ReadOr(string path, string fallback)
        {
            bool ignored;
            return ReadOr(path, fallback, out ignored);
        }

        // failed=true：文件在但读不到（占用/权限），不是“没有”。
        public static string ReadOr(string path, string fallback, out bool failed)
        {
            failed = false;
            try
            {
                if (File.Exists(path)) return DecodeText(File.ReadAllBytes(path));
                // 主文件缺失、.old 还在：可能是上次写入中断，先恢复再读
                string old = path + ".old";
                if (File.Exists(old))
                {
                    try { File.Move(old, path); return DecodeText(File.ReadAllBytes(path)); }
                    catch
                    {
                        try { return DecodeText(File.ReadAllBytes(old)); }
                        catch { failed = true; return fallback; }
                    }
                }
                return fallback;
            }
            catch { failed = true; return fallback; }
        }

        // AI 写回执不一定用 UTF-8：先按严格 UTF-8 解，失败回退 GBK(936)。
        // BOM 另行处理，避免把 U+FEFF 带进正文（外部复评 127 的 P1）。
        // 逐行独立判定：一行坏字节只影响那一行，不会把整份文件带偏（146 的 P1-2）。
        public static string DecodeText(byte[] b)
        {
            if (b == null || b.Length == 0) return "";
            if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE)
                return Encoding.Unicode.GetString(b, 2, b.Length - 2);
            if (b.Length >= 2 && b[0] == 0xFE && b[1] == 0xFF)
                return Encoding.BigEndianUnicode.GetString(b, 2, b.Length - 2);
            // 无 BOM 的 UTF-16：ASCII 配置在高位字节会有大量 0x00，按奇偶位置判字节序
            int limit = Math.Min(b.Length, 4096), zero = 0, evenZero = 0, oddZero = 0;
            for (int i = 0; i < limit; i++)
                if (b[i] == 0) { zero++; if ((i & 1) == 0) evenZero++; else oddZero++; }
            if (limit >= 8 && zero * 10 >= limit * 3)
            {
                if (oddZero > evenZero * 3) return Encoding.Unicode.GetString(b);
                if (evenZero > oddZero * 3) return Encoding.BigEndianUnicode.GetString(b);
            }
            string text = string.Join("\r\n", SplitLines(b).ToArray());
            byte last = b[b.Length - 1];
            if (last == (byte)'\n' || last == (byte)'\r') text += "\r\n";
            return text;
        }

        // 读文本一律走这里：逐行独立判定编码（严格 UTF-8 失败才按 GBK），
        // 一行坏字节不会把整份文件带偏；UTF-8 BOM 去掉。
        public static string ReadTextSafe(string path)
        {
            try { return DecodeText(File.ReadAllBytes(path)); }
            catch { return ""; }
        }

        public static string[] ReadLinesSafe(string path)
        {
            bool ignored;
            return ReadLinesSafe(path, out ignored);
        }

        // failed=true：文件在但读不到（占用/权限）；不存在不算失败。
        public static string[] ReadLinesSafe(string path, out bool failed)
        {
            failed = false;
            byte[] raw;
            try { raw = File.ReadAllBytes(path); }
            catch (FileNotFoundException) { return new string[0]; }
            catch (DirectoryNotFoundException) { return new string[0]; }
            catch { failed = true; return new string[0]; }
            // UTF-16 必须走文本切行：按字节切会在 0x0A 处断，BOM/NUL 全进正文
            if (raw.Length >= 2 && ((raw[0] == 0xFF && raw[1] == 0xFE) || (raw[0] == 0xFE && raw[1] == 0xFF)))
                return SplitTextLines(DecodeText(raw));
            // 无 BOM 的 UTF-16：配置键名是 ASCII，约一半字节是 NUL；按 NUL 的位置判 LE/BE
            if (raw.Length >= 4 && (raw.Length % 2) == 0)
            {
                int nul = 0, nulOdd = 0;
                for (int i = 0; i < raw.Length; i++)
                {
                    if (raw[i] != 0) continue;
                    nul++;
                    if ((i & 1) == 1) nulOdd++;
                }
                // 12.5% 而不是 25%：中文占比高的 UTF-16 无 BOM 配置，NUL 占比会降到 16%-23%，
                // 25% 会把它们误判成 UTF-8；正常文本的 NUL 远低于 12.5%，放宽不会误伤。
                if (nul * 8 >= raw.Length)
                {
                    bool le = nulOdd * 2 >= nul;
                    return SplitTextLines(le ? Encoding.Unicode.GetString(raw) : Encoding.BigEndianUnicode.GetString(raw));
                }
            }
            return SplitLines(raw).ToArray();
        }

        // 文本按行切，语义与 SplitLines 一致：末尾有换行就不再补空元素
        static string[] SplitTextLines(string text)
        {
            List<string> lines = new List<string>();
            if (string.IsNullOrEmpty(text)) return lines.ToArray();
            int start = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c != '\r' && c != '\n') continue;
                lines.Add(text.Substring(start, i - start));
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                start = i + 1;
            }
            if (start < text.Length) lines.Add(text.Substring(start));
            return lines.ToArray();
        }

        static List<string> SplitLines(byte[] raw)
        {
            List<string> lines = new List<string>();
            if (raw == null || raw.Length == 0) return lines;
            int start = 0;
            int i = 0;
            while (i < raw.Length)
            {
                byte b = raw[i];
                if (b != (byte)'\n' && b != (byte)'\r') { i++; continue; }
                int end = i;
                if (b == (byte)'\r' && i + 1 < raw.Length && raw[i + 1] == (byte)'\n') i++;
                lines.Add(DecodeLine(raw, start, end - start));
                i++;
                start = i;
            }
            // 末尾没有换行符时，最后一段才算一行；有换行符就不再补空行
            if (start < raw.Length) lines.Add(DecodeLine(raw, start, raw.Length - start));
            if (lines.Count > 0 && lines[0].Length > 0 && lines[0][0] == '\uFEFF') lines[0] = lines[0].Substring(1);
            return lines;
        }

        static string DecodeLine(byte[] raw, int off, int len)
        {
            if (len <= 0) return "";
            try { return new UTF8Encoding(false, true).GetString(raw, off, len); }
            catch (DecoderFallbackException) { }
            try { return Encoding.GetEncoding(936).GetString(raw, off, len); }
            catch { }
            return Encoding.UTF8.GetString(raw, off, len);
        }

        public static bool DirExists(string p)
        {
            try { return !string.IsNullOrEmpty(p) && Directory.Exists(p); }
            catch { return false; }
        }

        // 工作区所在盘还在不在：Directory.Exists 对共享盘掉线、休眠 U 盘、权限变化都返回 false，
        // 盘根判断才能分清“目录被删”和“盘暂时摸不到”（DeepSeek 119 的 P2）
        public static bool DriveAvailable(string p)
        {
            try
            {
                string root = Path.GetPathRoot(p);
                return !string.IsNullOrEmpty(root) && Directory.Exists(root);
            }
            catch { return false; }
        }

        public static bool FileExists(string p)
        {
            try { return !string.IsNullOrEmpty(p) && File.Exists(p); }
            catch { return false; }
        }

        // 网络盘/UNC：FileSystemWatcher 在 SMB 上缓冲只有 64KB，溢出后不可靠，
        // 这类路径不挂实时监听，靠轮询（外部复评 134 的 P2）。
        public static bool IsNetworkPath(string p)
        {
            try
            {
                if (string.IsNullOrEmpty(p)) return false;
                if (p.StartsWith(@"\\", StringComparison.Ordinal)) return true;
                string root = Path.GetPathRoot(p);
                if (string.IsNullOrEmpty(root)) return false;
                DriveInfo di = new DriveInfo(root);
                return di.DriveType == DriveType.Network;
            }
            catch { return false; }
        }

        public static string Name(string path)
        {
            try
            {
                string n = Path.GetFileName((path ?? "").TrimEnd('\\'));
                return n.Length > 0 ? n : "新建";
            }
            catch { return "新建"; }
        }

        public static bool Same(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            try
            {
                string x = Path.GetFullPath(a).TrimEnd('\\');
                string y = Path.GetFullPath(b).TrimEnd('\\');
                return string.Equals(x, y, StringComparison.OrdinalIgnoreCase);
            }
            catch { return string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase); }
        }

        // 工作区根目录：顶层有 index.md，或老结构根目录直接躺着 <代号>\inbox / outbox。
        // 任何“按任务”的删除/改名/归档都必须先拒绝，否则 Path == 工作区 的那条
        // “旧任务（根目录）”会把整个工作区搬走（Codex 007 P0-B）
        public static bool IsWorkspaceRootPath(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return false;
                path = path.TrimEnd('\\');
                if (!Directory.Exists(path)) return false;
                if (File.Exists(Path.Combine(path, "index.md"))) return true;
                foreach (string dir in Directory.GetDirectories(path))
                {
                    string name = Path.GetFileName(dir);
                    if (string.Equals(name, "agents", StringComparison.OrdinalIgnoreCase)) continue;
                    if (string.Equals(name, "产出", StringComparison.OrdinalIgnoreCase)) continue;
                    if (string.Equals(name, "旧条", StringComparison.OrdinalIgnoreCase)) continue;
                    if (string.Equals(name, "_归档", StringComparison.OrdinalIgnoreCase)) continue;
                    if (Directory.Exists(Path.Combine(dir, "inbox"))) return true;
                    if (Directory.Exists(Path.Combine(dir, "outbox"))) return true;
                }
            }
            catch { }
            return false;
        }

        // 任务改名专用：拒绝对工作区根目录 Directory.Move
        public static bool MoveDir(string from, string to)
        {
            if (IsWorkspaceRootPath(from))
            {
                Program.Log("拒绝把工作区根当任务改名：" + from);
                return false;
            }
            try { Directory.Move(from, to); return true; }
            catch (Exception ex) { Program.Log("改名失败：" + from + " · " + ex.Message); return false; }
        }

        public static bool ToRecycleBin(string path)
        {
            return ToRecycleBinCore(path, false);
        }

        // 只给“删除工作区”这个显式动作用；任务级删除一律走 ToRecycleBin
        public static bool ToRecycleBinAllowWorkspaceRoot(string path)
        {
            return ToRecycleBinCore(path, true);
        }

        static bool ToRecycleBinCore(string path, bool allowWorkspaceRoot)
        {
            try
            {
                if (!Directory.Exists(path)) return true;
                if (!allowWorkspaceRoot && IsWorkspaceRootPath(path))
                {
                    Program.Log("拒绝把工作区根送回收站：" + path);
                    return false;
                }
                // 网络盘没有回收站：FOF_ALLOWUNDO 在 UNC 上会被系统静默忽略，
                // 文件被永久删除但 SHFileOperation 仍返回 0 —— 必须在这里拒绝，别给用户假承诺。
                if (IsNetworkPath(path))
                {
                    Program.Log("回收站跳过（网络盘没有回收站）：" + path);
                    return false;
                }
                // FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT | FOF_NOERRORUI
                const ushort flags = 0x0040 | 0x0010 | 0x0004 | 0x0400;
                string from = path.TrimEnd('\\') + "\0\0";
                if (IntPtr.Size == 4)
                {
                    SHFILEOPSTRUCTW32 op32 = new SHFILEOPSTRUCTW32();
                    op32.wFunc = 3;
                    op32.pFrom = from;
                    op32.fFlags = flags;
                    int r32 = SHFileOperationW32(ref op32);
                    return r32 == 0 && !op32.fAnyOperationsAborted && !Directory.Exists(path);
                }
                SHFILEOPSTRUCTW64 op64 = new SHFILEOPSTRUCTW64();
                op64.wFunc = 3;
                op64.pFrom = from;
                op64.fFlags = flags;
                int r64 = SHFileOperationW64(ref op64);
                return r64 == 0 && !op64.fAnyOperationsAborted && !Directory.Exists(path);
            }
            catch { return false; }
        }

        // 073 P3-1 回滚：Windows SDK shellapi.h 在 !_WIN64 时 #include <pshpack1.h> → x86 原生 SHFILEOPSTRUCTW 本就是 1 字节对齐
        //          （Size=30，fAnyOperationsAborted off=18）；Pack=1 才是对的（Gemini 072 反证；WorkBuddy 069 的 P3-1 是误判）
        [StructLayout(LayoutKind.Sequential, Pack = 1, CharSet = CharSet.Unicode)]
        struct SHFILEOPSTRUCTW32
        {
            public IntPtr hwnd;
            public uint wFunc;
            [MarshalAs(UnmanagedType.LPWStr)] public string pFrom;
            [MarshalAs(UnmanagedType.LPWStr)] public string pTo;
            public ushort fFlags;
            [MarshalAs(UnmanagedType.Bool)] public bool fAnyOperationsAborted;
            public IntPtr hNameMappings;
            [MarshalAs(UnmanagedType.LPWStr)] public string lpszProgressTitle;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct SHFILEOPSTRUCTW64
        {
            public IntPtr hwnd;
            public uint wFunc;
            [MarshalAs(UnmanagedType.LPWStr)] public string pFrom;
            [MarshalAs(UnmanagedType.LPWStr)] public string pTo;
            public ushort fFlags;
            [MarshalAs(UnmanagedType.Bool)] public bool fAnyOperationsAborted;
            public IntPtr hNameMappings;
            [MarshalAs(UnmanagedType.LPWStr)] public string lpszProgressTitle;
        }

        [DllImport("shell32.dll", EntryPoint = "SHFileOperationW", CharSet = CharSet.Unicode)]
        static extern int SHFileOperationW32(ref SHFILEOPSTRUCTW32 op);

        [DllImport("shell32.dll", EntryPoint = "SHFileOperationW", CharSet = CharSet.Unicode)]
        static extern int SHFileOperationW64(ref SHFILEOPSTRUCTW64 op);
    }

    // ---------------- 配置 ----------------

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
        // 不能因为便携文件存在就直接返回——V38g 期间动过界面的用户，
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
                    // 源文件只备份、不改名：回退 V38f 时它还要读 %APPDATA%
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
                // 048 F6：hidden_ai / custom_agents 也做并集（之前只并 workspaces/projects，静默丢自定义 AI / 忽略表）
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

        // 048 F6：自定义 AI / 忽略表也是“列表型”配置，合并时做并集（别让一份配置里的条目静默消失）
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
            // 048 N2/N3：必须用读端同一个「按记录边界重组」解析；先按 ';' 盲切会把坏行拆成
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
            // 052 M1 护栏：合并结果必须能被同一个解析器回读成同样的条数；对不上就宁可不合并（保留目标原值），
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

        // 只备份不改名：回退 V38f 时它还要读 %APPDATA% 原文件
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

        // 旧记账（V38m 及更早）：源不比 .migrated 备份新，说明上次已经并过。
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
            // 兼容 V38m：目标还没 merged_from 时，仍看源侧 .migrated；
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
                // 别把中文配置悄悄改成 UTF-8（复核 P2-1）。
                // 其他单字节编码（如 cp1251）会被 GBK 往返保持原字节；读侧本来就不支持，
                // 不会因为写回再丢一层（复核 P3-2，接受边界，不阻断）。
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
        // 034 新记录（仅在字段含 ; 或 | 时启用 5 字段显式版本标记 v2）：code|encDisplay|encExePath|encProcName|v2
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

        // 048 N1 / 052 M1：';' 既可能是记录分隔符，也可能是 V49.5 之前写坏的 code 内容。
        // 重组规则（按「像一条记录才收」）：
        //   - 4 字段 = 旧式记录；5 字段且末段 v2 = v2 记录；
        //   - 都不像就把下一段拼回来再判（旧坏 code 带 ';' 的那一种）；
        //   - 但拼接只会让 '|' 变多：字段数一旦 > 5 就永远不可能再合法 →
        //     立刻把已累积的当畸形记录吐出、从当前段重新开始（052 M1：不许吞下一条）；
        //   - 空段直接丢（052 M3：';;' / 前导 ';' 不许把下一条的代号改成 ';b'）。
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
        // 033 BUG3：仅用于隔离故障注入测试的内部钩子（生产路径恒为 null）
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

            // P2-2 + P2-3: 无论 exe 是否为空，统一走已有产品身份核对并输出明确冲突对象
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

            // P2-2: 拒绝保存无 exe 的自定义 AI，避免产生永久 run=False 的僵尸项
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

        // 033 BUG3：手动添加与疑似确认共用的“保存 custom_agents + 解除忽略”事务封装。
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

    static class Parser
    {
        public static string Field(string text, string key)
        {
            if (string.IsNullOrEmpty(text)) return "";
            Match m = Regex.Match(text, "^[ \\t]*" + Regex.Escape(key) + "[：:][ \\t]*(.*)$", RegexOptions.Multiline);
            if (!m.Success) return Section(text, key);   // 没有头部字段就退到 ## 小节写法
            string v = m.Groups[1].Value.Trim();
            if (v.Length > 0) return v;
            return Section(text, key);
        }

        public static string Section(string text, string key)
        {
            if (string.IsNullOrEmpty(text)) return "";
            Match m = Regex.Match(text, "(?ms)^##\\s*" + Regex.Escape(key) + "\\s*$(.*?)(?=^##\\s|\\z)");
            if (!m.Success) return "";
            foreach (string raw in m.Groups[1].Value.Split('\n'))
            {
                string s = raw.Trim().Trim('\r').Trim();
                if (s.Length == 0) continue;
                if (s.StartsWith(">") || s.StartsWith("<!--")) continue;
                return s;
            }
            return "";
        }

        public static string FirstOf(string text, params string[] keys)
        {
            foreach (string k in keys)
            {
                string v = Field(text, k);
                if (v.Length > 0) return v;
            }
            return "";
        }

        // 一次把头部字段读成字典；缺失的字段仍回退到 FirstOf 的 ## 小节写法
        public static Dictionary<string, string> HeaderMap(string text)
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(text)) return map;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                int i = 0;
                while (i < line.Length && (line[i] == ' ' || line[i] == '\t')) i++;
                if (i >= line.Length) continue;
                int cut = -1;
                for (int j = i; j < line.Length; j++)
                {
                    if (line[j] == ':' || line[j] == '：') { cut = j; break; }
                }
                if (cut <= i) continue;
                string key = line.Substring(i, cut - i).Trim();
                if (key.Length == 0) continue;
                if (map.ContainsKey(key)) continue;   // 首个匹配优先，和 Field 一致
                map[key] = line.Substring(cut + 1).Trim();
            }
            return map;
        }

        public static string FirstFrom(Dictionary<string, string> headers, string text, params string[] keys)
        {
            if (headers != null)
            {
                foreach (string k in keys)
                {
                    string v;
                    if (headers.TryGetValue(k, out v) && v.Length > 0) return v;
                }
            }
            return FirstOf(text, keys);
        }

        // 字段允许冒号、空白或紧接绝对路径，避免把“地址簿”“路径说明”识别成字段。
        const string FieldBoundary = @"(?=$|[ \t:：“「""]|\x60|[A-Za-z]:[\\/]|\\\\)";
        const string DeliveryHeading = @"[ \t]*#{1,6}[ \t]*东西在哪" + FieldBoundary + @"[ \t]*[:：]?[ \t]*";

        public static List<string> Paths(string text)
        {
            List<string> found = new List<string>();
            if (string.IsNullOrEmpty(text)) return found;

            // 090 AUD-03（Grok 20261226）：纯 CR（旧 Mac / 某些工具）也当换行 → 统一成 \n 再解析
            if (text.IndexOf('\r') >= 0) text = text.Replace("\r\n", "\n").Replace('\r', '\n');

            // 1) “东西在哪”小节：同时提取标题同行内容与正文多行列表（直到下一个 Markdown 标题或文末）
            foreach (Match m in Regex.Matches(text, @"(?m)^" + DeliveryHeading + @"([^\n]*)(?:\n(?![ \t]*#{1,6}[ \t]+)([\s\S]*?))?(?=\n[ \t]*#{1,6}[ \t]+|\z)"))
            {
                Collect(m.Groups[1].Value, found);
                if (m.Groups[2].Success) Collect(m.Groups[2].Value, found);
            }

            // 2) 显式字段行：东西在哪 / 东西在 / 产物位置 / 输出位置 / 路径 / 地址
            string[] lines2 = text.Split('\n');
            for (int li2 = 0; li2 < lines2.Length; li2++)
            {
                // 077 P4-5：围栏判定看原始行（不走 CleanLine）
                int fl2 = FenceRun(lines2[li2].Trim());
                string line = CleanLine(lines2[li2]);
                // 073 P4-N3：围栏配对（未闭合不吞后文）
                if (fl2 > 0)
                {
                    int cj2 = -1;
                    for (int k = li2 + 1; k < lines2.Length; k++)
                    {
                        string sk2 = lines2[k].Trim();
                        if (ClosesFence(lines2[li2], sk2, fl2)) { cj2 = k; break; }
                        if (CleanLine(lines2[k]).Trim().StartsWith("#")) break;
                    }
                    if (cj2 > li2) li2 = cj2;
                    continue;
                }
                if (line.Length == 0) continue;
                Match hm = Regex.Match(line, @"^" + DeliveryHeading + @"(.*)$");
                if (hm.Success) { Collect(hm.Groups[1].Value, found); continue; }
                Match lm = Regex.Match(line, @"^(?:东西在哪|东西在|产物位置|输出位置|路径|地址)" + FieldBoundary + @"\s*[:：]?\s*(.*)$");
                if (lm.Success) Collect(lm.Groups[1].Value, found);
            }

            // 3) 没有显式字段：兜底只认「整行就是一个绝对路径」（允许前面带很短的标签），
            //    不把散文里引用的参考文件/模板当成交付地址（否则没交付的单会被判“已完成”）
            if (found.Count == 0) CollectWholeLines(text, found);
            return found;
        }

        // 兜底用：整行必须本身是绝对路径；允许「产物：E:\x\y.md」这种短标签前缀
        static void CollectWholeLines(string text, List<string> found)
        {
            if (string.IsNullOrEmpty(text)) return;
            string[] lines3 = text.Split('\n');
            for (int li3 = 0; li3 < lines3.Length; li3++)
            {
                // 077 P4-5：围栏判定看原始行（不走 CleanLine）
                int fl3 = FenceRun(lines3[li3].Trim());
                string s = CleanLine(lines3[li3]).Trim();
                // 073 P4-N3：围栏配对（未闭合不吞后文）
                if (fl3 > 0)
                {
                    int cj3 = -1;
                    for (int k = li3 + 1; k < lines3.Length; k++)
                    {
                        string sk3 = lines3[k].Trim();
                        if (ClosesFence(lines3[li3], sk3, fl3)) { cj3 = k; break; }
                        if (CleanLine(lines3[k]).Trim().StartsWith("#")) break;
                    }
                    if (cj3 > li3) li3 = cj3;
                    continue;
                }
                if (s.Length == 0) continue;
                if (s.StartsWith("<!--") || s.StartsWith("#") || s.StartsWith("|")) continue;
                string direct = CleanPath(s);
                if (IsPureAbsolute(direct)) { AddPath(found, direct); continue; }
                int cut = s.IndexOfAny(new char[] { ':', '：' });
                if (cut > 0 && cut <= 8)
                {
                    string rest = CleanPath(s.Substring(cut + 1));
                    if (IsPureAbsolute(rest)) AddPath(found, rest);
                }
            }
        }

        static bool IsPureAbsolute(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            if (s.IndexOf('\t') >= 0 || s.IndexOf('|') >= 0 || s.IndexOf(',') >= 0) return false;
            if (!AbsolutePath(s)) return false;
            if (s.IndexOf(' ') >= 0) return File.Exists(s) || Directory.Exists(s);
            return true;
        }

        static string CleanLine(string raw)
        {
            string s = (raw ?? "").Trim().Trim('\r').Trim();
            int i = 0;
            while (i < s.Length && (s[i] == '-' || s[i] == '*' || s[i] == '>' || s[i] == ' ' || s[i] == '\t')) i++;
            return s.Substring(i).Trim();
        }

        static bool ClosesFence(string opening, string closing, int minimum)
        {
            return closing.Length >= minimum && closing[0] == opening.Trim()[0] &&
                FenceRun(closing) == closing.Length;
        }

        // 075 P4-4：围栏长度（行首 ≥3 个相同反引号或波浪号）；四反引号围栏里的 ``` 不算收尾
        static int FenceRun(string s)
        {
            if (s.Length < 3 || (s[0] != '`' && s[0] != '~')) return 0;
            int n = 0;
            while (n < s.Length && s[n] == s[0]) n++;
            return n >= 3 ? n : 0;
        }

        static void Collect(string body, List<string> found)
        {
            if (string.IsNullOrEmpty(body)) return;
            string[] lines = body.Split('\n');
            for (int li = 0; li < lines.Length; li++)
            {
                // 077 P4-5：围栏判定看**原始行**（去空白后是否 ≥3 反引号开头），不走 CleanLine 剥列表前缀
                //          （否则 "- ```示例```" 被剥成围栏标记，两列表项之间的真实路径会被整段跳过）
                int fl = FenceRun(lines[li].Trim());
                string s = CleanLine(lines[li]);
                // 070 P4-4：``` 围栏块（含内部示例路径）整块跳过，不只跳过围栏标记行
                // 073 P4-N3：只认「有配对收尾」的围栏；未闭合的 ``` 不吞后文（只跳过该行，同 V50.3）
                if (fl > 0)
                {
                    int cj = -1;
                    for (int k = li + 1; k < lines.Length; k++)
                    {
                        string sk = lines[k].Trim();
                        if (ClosesFence(lines[li], sk, fl)) { cj = k; break; }
                        if (CleanLine(lines[k]).Trim().StartsWith("#")) break;   // 075 P4-4b：不跨小节配对
                    }
                    if (cj > li) li = cj;
                    continue;
                }
                if (s.Length == 0) continue;
                if (s.StartsWith("<!--") || s.StartsWith("#") || s.StartsWith("|")) continue;
                foreach (string one in s.Split('|'))
                {
                    List<string> abs = ExtractPaths(one);
                    if (abs.Count > 0)
                    {
                        foreach (string p in abs) AddPath(found, p);
                        continue;
                    }
                    string p2 = CleanPath(one);
                    if (p2.Length == 0) continue;
                    if (p2.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                        p2.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                        p2.StartsWith("file://", StringComparison.OrdinalIgnoreCase)) continue;
                    // 相对路径（带斜杠）保留，仍走“地址不全”判定；纯散文不当作路径
                    if (p2.IndexOf('\\') >= 0 || p2.IndexOf('/') >= 0) AddPath(found, p2);
                }
            }
        }

        static List<string> ExtractPaths(string s)
        {
            List<string> list = new List<string>();
            if (string.IsNullOrEmpty(s)) return list;
            foreach (Match m in Regex.Matches(s, @"(?:[A-Za-z]:[\\/]|\\\\)[^\r\n|,]*"))
            {
                string p = CleanPath(m.Value);
                if (p.Length == 0) continue;
                if (!File.Exists(p) && !Directory.Exists(p))
                {
                    // 优先从右向左在分隔符处试探真实存在的最长路径前缀，
                    // 避免把 Program Files (x86) 或 方案（终版）.md 提前截断
                    string matched = null;
                    char[] seps = new char[] { ' ', '（', '(', '，', '。', '；', ';', '、', '）', ')', '】', ']', '》' };
                    int pos = p.Length;
                    while (pos > 2)
                    {
                        int idx = p.LastIndexOfAny(seps, pos - 1);
                        if (idx <= 2) break;
                        string cand = CleanPath(p.Substring(0, idx));
                        if (cand.Length > 2 && (File.Exists(cand) || Directory.Exists(cand)))
                        {
                            // 070 P3-2a：命中项后面若还像「路径」（\ / 或 (x86) 这类），说明这是把不存在的文件路径
                            // 截成了父目录 → 不算命中，继续往左找；只有后面是「备注」（空白/中文标点开头）才接受。
                            string suf = p.Substring(idx);
                            char sc = suf.Length > 0 ? suf[0] : ' ';
                            bool noteLike = (sc == ' ' || sc == '\t' || sc == '（' || sc == '，' || sc == '。' || sc == '；' || sc == '、' || sc == '】' || sc == '》') && suf.IndexOf('\\') < 0 && suf.IndexOf('/') < 0;
                            if (noteLike) { matched = cand; break; }
                            pos = idx;
                            continue;
                        }
                        pos = idx;
                    }
                    if (matched != null)
                    {
                        p = matched;
                    }
                    else
                    {
                        // 磁盘上找不到时，只按中文备注标点截断，保留英文括号/方括号路径。
                        // 070 P3-2b：（终版）.md 这类「中文括号+扩展名」是文件名的一部分 → 不当备注标点。
                        int cut = -1;
                        for (int ci = 0; ci < p.Length; ci++)
                        {
                            char ch = p[ci];
                            if ("（，。；、】》".IndexOf(ch) < 0) continue;
                            if (ch == '（')
                            {
                                int close = p.IndexOf('）', ci + 1);
                                if (close > ci)
                                {
                                    // 073 P4-N2：括号像「路径的一部分」→ 不当备注标点：① 收尾在行尾 ② 后接 \ / . ③ 括号内含 .
                                    bool pathLike = (close == p.Length - 1);
                                    if (!pathLike)
                                    {
                                        char after = p[close + 1];
                                        if (after == '\\' || after == '/' || after == '.') pathLike = true;
                                    }
                                    if (!pathLike && p.Substring(ci + 1, close - ci - 1).IndexOf('.') >= 0) pathLike = true;
                                    if (pathLike) continue;
                                }
                            }
                            cut = ci;
                            break;
                        }
                        if (cut > 2) p = CleanPath(p.Substring(0, cut));
                        // 070 P3-2a：没有标点时，尾部的「 备注」也去掉（尾巴含中文、且不像路径的尾巴）
                        int sp = p.LastIndexOf(' ');
                        // 073 P4-N1：空格前一个字符必须是 ASCII（…exe 备注）才当备注；纯中文末段（我的 项目 终版）不切
                        // 075 P4-3：前一字符是 '）' 也算备注（…（待定 v1.0） 备注 → 切）
                        if (sp > 2 && (p[sp - 1] < 128 || p[sp - 1] == '）'))
                        {
                            string tail = p.Substring(sp + 1);
                            if (tail.Length > 0 && tail.IndexOf('\\') < 0 && tail.IndexOf('/') < 0 && tail.IndexOf('.') < 0 && Regex.IsMatch(tail, "[\\u4e00-\\u9fff]"))
                                p = p.Substring(0, sp).TrimEnd();
                        }
                    }
                }
                if (p.Length > 0) AddPath(list, p);
            }
            return list;
        }

        static string CleanPath(string s)
        {
            string p = (s ?? "").Trim().Trim('\r');
            p = p.Trim('`', '"', '\'', ' ', '\t', '<', '>', '*', '_');
            return p.TrimEnd(':', '：', ';', '；', '。', '，', '、');
        }

        static void AddPath(List<string> list, string p)
        {
            if (string.IsNullOrEmpty(p)) return;
            foreach (string old in list)
                if (string.Equals(old, p, StringComparison.OrdinalIgnoreCase)) return;
            list.Add(p);
        }

        public static bool AbsolutePath(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            if (s.Length >= 3 && char.IsLetter(s[0]) && s[1] == ':' && (s[2] == '\\' || s[2] == '/')) return true;
            return s.StartsWith(@"\\");
        }

        public static string IdOf(string file)
        {
            string name = Path.GetFileNameWithoutExtension(file);
            Match m = Regex.Match(name, "^(?:YF|T)-\\d{8}-\\d{3,}", RegexOptions.IgnoreCase);
            return m.Success ? m.Value.ToUpperInvariant() : "";
        }

        public static string SuffixOf(string file)
        {
            string name = Path.GetFileNameWithoutExtension(file);
            Match m = Regex.Match(name, "^(?:YF|T)-\\d{8}-\\d{3,}(.*)$", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.Trim().ToLowerInvariant() : "";
        }

        // 回执放错格也认：只看文件名后缀（回执/reply/receipt）。
        // 正文里的“东西在哪”不再参与分类——派单标题/正文出现这四个字是普通文字（工单 138 问题 1）。
        public static bool LooksLikeReply(string file, string text)
        {
            string suffix = SuffixOf(file);
            return suffix.IndexOf("回执", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   suffix.IndexOf("reply", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   suffix.IndexOf("receipt", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }

    // ---------------- 认人 ----------------

    static class Scanner
    {
        // 代号 | 显示名 | 进程名（分号分隔）
        static readonly string[][] Catalog = new string[][]
        {
            new string[] { "doubaowork",      "豆包工作",          "DoubaoWork;doubao;Doubao" },
            new string[] { "workbuddy",       "WorkBuddy",         "WorkBuddy;workbuddy;WorkBuddy-app;workbuddy-app" },
            new string[] { "deepseekharness", "DeepSeek Harness",  "DeepSeek Harness;deepseekharness" },
            new string[] { "traecn",          "Trae CN",           "Trae CN;TraeCN" },
            new string[] { "copilotapp",      "Copilot",           "Microsoft Copilot;Copilot" },
            new string[] { "qoder",           "Qoder",             "Qoder CN;Qoder" },
            new string[] { "cursor",          "Cursor",            "Cursor" },
            new string[] { "claudecode",      "Claude",            "Claude;claude" },
            new string[] { "kimi",            "Kimi",              "Kimi;kimi" },
            new string[] { "chatgpt",          "ChatGPT",           "ChatGPT;OpenAI" },
            new string[] { "codex",            "Codex",             "Codex;codex;OpenAI Codex" },
            new string[] { "qwen",             "通义千问",           "通义千问;Qwen" },
            new string[] { "wenxin",           "文心一言",           "文心一言;文心;ERNIE" },
            new string[] { "ollama",           "Ollama",            "Ollama" },
            new string[] { "lmstudio",         "LM Studio",         "LM Studio" },
            new string[] { "windsurf",         "Windsurf",          "Windsurf" },
            new string[] { "zed",              "Zed",               "Zed" },
            new string[] { "gemini",           "Gemini",            "Gemini" }
        };

        // 已安装清单：读注册表 Uninstall，比翻目录靠谱（Copilot 这种装在 厂商\名字 下的目录翻不到）
        static List<string[]> ReadInstalled()
        {
            List<string[]> list = new List<string[]>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            RegistryHive[] hives = new RegistryHive[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser };
            RegistryView[] views = new RegistryView[] { RegistryView.Registry64, RegistryView.Registry32 };
            string sub = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
            foreach (RegistryHive hive in hives)
            {
                foreach (RegistryView view in views)
                {
                    try
                    {
                        using (RegistryKey house = RegistryKey.OpenBaseKey(hive, view))
                        using (RegistryKey k = house.OpenSubKey(sub))
                        {
                            if (k == null) continue;
                            foreach (string name in k.GetSubKeyNames())
                            {
                                try
                                {
                                    using (RegistryKey one = k.OpenSubKey(name))
                                    {
                                        if (one == null) continue;
                                        object dn = one.GetValue("DisplayName");
                                        if (dn == null) continue;
                                        string loc = "";
                                        object l = one.GetValue("InstallLocation");
                                        if (l != null) loc = l.ToString();
                                        string icon = "";
                                        object ic = one.GetValue("DisplayIcon");
                                        if (ic != null) icon = ic.ToString();
                                        string key = dn.ToString() + "\u0001" + loc;
                                        if (!seen.Add(key)) continue;
                                        list.Add(new string[] { dn.ToString(), loc, icon });
                                    }
                                }
                                catch { }
                            }
                        }
                    }
                    catch { }
                }
            }
            return list;
        }

        // MSIX/商店包不一定写 Uninstall 注册表（Codex 就是），
        // 从当前用户的包仓库里补一层「装了但没开」的识别。
        static Dictionary<string, string> ReadAppxInstalled()
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string sub = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(sub))
                {
                    if (k == null) return map;
                    foreach (string name in k.GetSubKeyNames())
                    {
                        string code;
                        if (!IsOfficialOpenAiPackageFullName(name, out code)) continue;
                        if (map.ContainsKey(code)) continue;
                        string dir = "";
                        try
                        {
                            using (RegistryKey one = k.OpenSubKey(name))
                            {
                                if (one != null)
                                {
                                    object v = one.GetValue("PackageRootFolder");
                                    if (v != null) dir = v.ToString();
                                }
                            }
                        }
                        catch { }
                        map[code] = dir;
                    }
                }
            }
            catch { }
            return map;
        }

        // 用户自己加的 AI：记住它的显示名，界面用原名
        // 一句话说明它能干什么（老版本那张图里的灰字）
        static readonly Dictionary<string, string> Blurbs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "doubaowork",      "写东西、改文字、整理资料" },
            { "workbuddy",       "做表格、整文件、跑杂活" },
            { "deepseekharness", "啃难题、复杂推理" },
            { "traecn",          "改代码、修程序" },
            { "copilotapp",      "查资料、轻问答" },
            { "qoder",           "写代码、改工程" },
            { "cursor",          "写代码" },
            { "claudecode",      "写长文、做分析" },
            { "kimi",            "读长文档" },
            { "chatgpt",         "通用问答" },
            { "codex",           "派单、审代码、跑终端" },
            { "qwen",            "中文问答" },
            { "wenxin",          "中文问答" },
            { "ollama",          "本地跑小模型" },
            { "lmstudio",        "本地跑小模型" },
            { "windsurf",        "写代码" },
            { "zed",             "写代码" },
            { "gemini",          "通用问答" }
        };

        public static string Blurb(string code)
        {
            string k = Norm(Canonical(code));
            if (Blurbs.ContainsKey(k)) return Blurbs[k];
            return "自己加的，认得出启动程序";
        }

        // 名单里的是「已适配」，扫出来的陌生进程是「仅识别」
        public static bool Adapted(string code)
        {
            string k = Norm(Canonical(code));
            foreach (string[] row in Catalog) if (Norm(row[0]) == k) return true;
            return false;
        }

        public static void Remember(string code, string display)
        {
            string k = Norm(code);
            if (k.Length == 0) return;
            lock (discoveredLock) discovered[k] = string.IsNullOrEmpty(display) ? code : display;
        }

        public static string Norm(string s)
        {
            return (s ?? "").Trim().ToLowerInvariant().Replace(" ", "");
        }

        public static string DisplayName(string code)
        {
            string k = Norm(code);
            foreach (string[] row in Catalog)
            {
                if (Norm(row[0]) == k || Norm(row[1]) == k) return row[1];
                foreach (string alias in row[2].Split(';'))
                    if (Norm(alias) == k) return row[1];
            }
            lock (discoveredLock) { if (discovered.ContainsKey(k)) return discovered[k]; }
            foreach (Cfg.CustomAgent ca in Cfg.CustomAgents())
                if (Norm(ca.Code) == k && ca.Display.Length > 0) return ca.Display;
            if (k == "doubao") return "豆包";
            if (k == "trae") return "Trae CN";
            return string.IsNullOrEmpty(code) ? "" : code;
        }

        // 代号认不认识：名单里的规范名/显示名/别名、用户自定义、扫到过的、两个历史别名
        public static bool IsKnown(string code)
        {
            string k = Norm(code);
            if (k.Length == 0) return false;
            foreach (string[] row in Catalog)
            {
                if (Norm(row[0]) == k || Norm(row[1]) == k) return true;
                foreach (string alias in row[2].Split(';'))
                    if (Norm(alias) == k) return true;
            }
            foreach (Cfg.CustomAgent ca in Cfg.CustomAgents())
                if (Norm(ca.Code) == k) return true;
            bool seen;
            lock (discoveredLock) seen = discovered.ContainsKey(k);
            return seen || Canonical(code) != k;
            // 历史别名/短名（trae、豆包）仍算认识，但只用于显示，不参与进程匹配
        }

        public static string Canonical(string code)
        {
            string k = Norm(code);
            if (k == "doubao") return "doubaowork";
            if (k == "trae") return "traecn";
            foreach (string[] row in Catalog)
            {
                if (Norm(row[0]) == k || Norm(row[1]) == k) return row[0];
                foreach (string alias in row[2].Split(';'))
                    if (Norm(alias) == k) return row[0];
            }
            // 标题里的短名也要归一（豆包 → doubaowork 等），别只认代号/显示名
            foreach (KeyValuePair<string, string[]> kv in TitleAliases)
                foreach (string t in kv.Value)
                    if (Norm(t) == k) return kv.Key;
            return k;
        }

        // 「像 AI 工具」的判定：只认明确的产品词，保留 agent/warp/bolt/harness，由 IsNonAiUtilityOrProbe 拦截探针/更新器/后台服务/常见非 AI 品牌
        static readonly string[] AiWords = new string[]
        {
            "agent","copilot","cursor","claude","chatgpt","gpt","kimi","qwen","千问","通义","文心","ernie",
            "ollama","lm studio","lmstudio","windsurf","gemini","codeium","cline","aider","continue",
            "trae","qoder","workbuddy","豆包","doubao","deepseek","harness","manus","dify","n8n",
            "coze","扣子","元宝","yuanbao","智谱","chatglm","glm","moonshot","minimax","stepfun",
            "百川","baichuan","codex","warp","devin","bolt","lovable","roo code","kilo code","augment",
            "llm","sider","monica","perplexity","poe","replit","huggingface","comfyui","midjourney",
            "suno","kling","可灵","即梦","海螺","天工","讯飞","星火","通义听悟","kimi chat",
            "grok","antigravity","openclaw","codebuddy","cherry studio","cherrystudio","chatbox","kiro","opencode"
        };

        // 极短英文词（3 字符）只做独立词边界精确匹配，不子串误撞
        static readonly string[] ShortExactAiWords = new string[] { "xai", "jan" };

        static readonly string[] NonAiUtilityTokens = new string[]
        {
            "updater","update","installer","uninstall","crashpad","crashreport","telemetry",
            "service","daemon","broker","monitor","helper","watchdog","probe","selftest","negctl"
        };

        // 常见非 AI 品牌与系统/运行库黑名单（注意：不拦裸 "office"，保留 OfficePLUS Agent）
        static readonly string[] NonAiBrandBlocklist = new string[]
        {
            "nvidia","intel","amd","radeon","geforce","chrome","chromium","microsoft edge","msedge",
            "firefox","steam","epic games","python","nodejs","node.js","npm","pnpm","yarn",
            "cache","temp","driver","runtime","redistributable","vcredist","dotnet",".net",
            "microsoft office","office16","office 365","directx","vulkan","adobe","realtek","aida64",
            "海螺水泥","海螺型材","海螺环保","百川股份","百川能源","星火计划","星火教育",
            "天工开物","天工巧匠","元宝山","元宝区"
        };

        static bool HasNonAscii(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++)
                if (s[i] > 127) return true;
            return false;
        }

        // 中文/非 ASCII 放行 >=2 字（救活 豆包/通义/文心/元宝 等 13+ 两字词）；纯英文维持 >=3（绝不放裸 "ai"）
        static int MinKeywordLen(string k)
        {
            return HasNonAscii(k) ? 2 : 3;
        }

        // 排除测试探针（v48626_* / v4853_*）、更新器/后台服务与非 AI 品牌，保留 OfficePLUS Agent 等正常 AI 产品
        public static bool IsNonAiUtilityOrProbe(string name)
        {
            string raw = (name ?? "").Trim();
            if (raw.Length == 0) return true;
            string low = raw.ToLowerInvariant();
            if (Regex.IsMatch(low, @"\Av\d{4,6}_", RegexOptions.CultureInvariant)) return true;
            string n = Norm(raw);
            if (n.EndsWith("svc", StringComparison.OrdinalIgnoreCase)) return true;
            foreach (string tok in NonAiUtilityTokens)
            {
                if (n.IndexOf(tok, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            foreach (string blk in NonAiBrandBlocklist)
            {
                if (low.IndexOf(blk, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                string bn = Norm(blk);
                if (bn.Length >= 4 && n.IndexOf(bn, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        // 注册表里的名字常带版本号、括号后缀（WorkBuddy 5.9.3 / Trae CN (User)），先洗干净
        public static string CleanName(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = Regex.Replace(s, @"[\(\（][^\)\）]*[\)\）]", " ");
            s = Regex.Replace(s, @"\s+v?\d+(\.\d+)+.*$", " ");
            s = Regex.Replace(s, @"\s{2,}", " ").Trim();
            return s;
        }

        public static bool LooksLikeAi(string name)
        {
            if (IsNonAiUtilityOrProbe(name)) return false;
            string n = Norm(name);
            if (n.Length < 2) return false;
            foreach (string w in AiWords)
            {
                string k = Norm(w);
                if (k.Length < MinKeywordLen(k)) continue;
                if (n.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            string low = (name ?? "").Trim().ToLowerInvariant();
            foreach (string sw in ShortExactAiWords)
            {
                if (Regex.IsMatch(low, @"(?<![a-z0-9])" + Regex.Escape(sw) + @"(?![a-z0-9])", RegexOptions.CultureInvariant))
                    return true;
            }
            return false;
        }

        // 名单外发现的，名字存这儿，界面上显示原名
        static Dictionary<string, string> discovered = new Dictionary<string, string>();
        static readonly object discoveredLock = new object();

        public static List<string> Known()
        {
            List<string> list = new List<string>();
            foreach (string[] row in Catalog) list.Add(row[0]);
            return list;
        }

        public static string CodeOfProcess(string processName)
        {
            string n = Norm(processName);
            if (n.Length == 0) return "";
            // 优先级：Catalog > custom_agents
            foreach (string[] row in Catalog)
            {
                foreach (string p in row[2].Split(';'))
                    if (Norm(p) == n) return row[0];
            }
            foreach (Cfg.CustomAgent ca in Cfg.CustomAgents())
            {
                if (ca.ProcessName.Length > 0 && Norm(ca.ProcessName) == n) return ca.Code;
                if (Norm(ca.Code) == n) return ca.Code;
            }
            return "";
        }

        // 同一个进程名可能属于两套产品：Codex 桌面版的进程名和窗口标题都是 ChatGPT，
        // 只能靠安装路径里的包名区分。
        //
        // V48.5.26（005）用路径子串匹配 openai.codex：C:\Apps\OpenAI.Codex_notes\ChatGPT.exe
        // 这种用户自己起的目录也会被判成 Codex（Codex 复核·阻塞一）。
        // V48.5.26-006 改成「精确安装规则」：
        //   1) 只看路径里的目录段（不看文件名），该段必须整段等于 openai.codex / openai.chatgpt，
        //      或者以「包名_版本_架构_发布者」开头（MSIX 包目录）。openai.codex_notes 这种不合规。
        //   2) 路径读不到（权限不足）时，同名进程分不清是 Codex 桌面版还是 ChatGPT 客户端 —— 标歧义，
        //      返回空串，不猜。进程名就是 Codex 本体（Codex CLI）时不算歧义。
        const string OfficialOpenAiPublisher = "2p2nqsd0c76g0";

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern uint GetLongPathNameW(string lpszShortPath, StringBuilder lpszLongPath, uint cchBuffer);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern int GetPackageFullName(IntPtr hProcess, ref int packageFullNameLength, StringBuilder packageFullName);

        // 校验官方 OpenAI MSIX 包全名：四段 ushort 版本 + 官方发布者 2p2nqsd0c76g0
        // 覆盖真实包族名：OpenAI.Codex / OpenAI.CodexBeta -> codex；OpenAI.ChatGPT-Desktop / OpenAI.ChatGPT -> chatgpt
        public static bool IsOfficialOpenAiPackageFullName(string fullName, out string code)
        {
            code = "";
            if (string.IsNullOrWhiteSpace(fullName)) return false;
            var m = Regex.Match(fullName.Trim(),
                @"\AOpenAI\.(CodexBeta|Codex|ChatGPT-Desktop|ChatGPT)_([0-9]+(?:\.[0-9]+){3})_(?:x64|x86|arm64|neutral)__([a-z0-9]+)\z",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (!m.Success) return false;
            foreach (string part in m.Groups[2].Value.Split('.'))
            {
                ushort value;
                if (!ushort.TryParse(part, out value)) return false;
            }
            if (!string.Equals(m.Groups[3].Value, OfficialOpenAiPublisher, StringComparison.OrdinalIgnoreCase)) return false;
            string prod = m.Groups[1].Value.ToLowerInvariant();
            if (prod == "codex" || prod == "codexbeta") code = "codex";
            else if (prod == "chatgpt-desktop" || prod == "chatgpt") code = "chatgpt";
            else return false;
            return true;
        }

        static string NormalizeProcessPath(string exePath)
        {
            string path = (exePath ?? "").Trim().Replace('/', '\\');
            if (path.StartsWith(@"\\?\", StringComparison.Ordinal) && path.Length > 6 && path[5] == ':')
                path = path.Substring(4);
            if (path.Length > 0 && path.IndexOf('~') >= 0)
            {
                try
                {
                    if (File.Exists(path))
                    {
                        StringBuilder sb = new StringBuilder(1024);
                        uint len = GetLongPathNameW(path, sb, (uint)sb.Capacity);
                        if (len > 0 && len < sb.Capacity) path = sb.ToString();
                    }
                }
                catch { }
            }
            return path;
        }

        static string SystemProgramFilesDrive()
        {
            try
            {
                string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                if (!string.IsNullOrEmpty(pf) && pf.Length >= 2 && pf[1] == ':') return pf.Substring(0, 2);
            }
            catch { }
            return "C:";
        }

        public static string CodeOfProcessPath(string processName, string exePath)
        {
            string n = Norm(processName);
            string path = NormalizeProcessPath(exePath);
            if (path.Length == 0)
            {
                if (n == "codex" || n == "openaicodex") return "codex";   // 进程名就是身份
                if (n == "chatgpt" || n == "openai") return "";            // 路径不可读：不猜
                return CodeOfProcess(processName);
            }
            string byRule = CodeByInstallRule(path);
            if (byRule.Length > 0) return byRule;
            // ChatGPT/OpenAI 进程名在 Codex 与 ChatGPT 间共享：未通过精确安全安装规则一律判歧义，
            // 绝不静默落入 chatgpt（包括 8.3 短路径、伪造发布者、非系统盘 Program Files、非标准目录）
            if (n == "chatgpt" || n == "openai") return "";
            if (path.IndexOf("openai.codex", StringComparison.OrdinalIgnoreCase) >= 0) return "";
            // 048 F3：路径已知但没命中精确安装规则时，codex 不能再靠名字旁路（和 chatgpt 同口径）；
            // 只有路径读不到（上面的 path.Length==0 分支）才认进程名。
            if (n == "codex" || n == "openaicodex") return "";
            return CodeOfProcess(processName);
        }

        // 精确安装规则（修复 010 P2-1）：
        // 1) MSIX 路径规则仅认系统盘 Program Files\WindowsApps\（不再放宽 <任意盘>:\WindowsApps\，防止普通用户自建 C:\WindowsApps 伪造）；
        //    迁移到非系统盘的真实 MSIX 进程在实机由 ResolveLiveProcessCode 通过内核 GetPackageFullName 直接核验。
        //    且 Codex / CodexBeta / ChatGPT-Desktop / ChatGPT 均强制校验四段 ushort 版本 + 官方发布者 2p2nqsd0c76g0。
        // 2) 非 MSIX 传统安装：仅认系统盘 Program Files / Program Files (x86) 下的 OpenAI.Codex / OpenAI.ChatGPT，
        //    拒绝非系统盘可写目录伪装。
        static string CodeByInstallRule(string exePath)
        {
            string path = NormalizeProcessPath(exePath);
            if (path.Length == 0) return "";
            if (Regex.IsMatch(path, @"~[0-9]", RegexOptions.CultureInvariant)) return "";

            var msix = Regex.Match(path,
                @"\A([A-Za-z]:)\\Program Files(?: \(x86\))?\\WindowsApps\\([^\\]+)\\app\\(?:ChatGPT|Codex)\.exe\z",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (msix.Success)
            {
                if (!string.Equals(msix.Groups[1].Value, SystemProgramFilesDrive(), StringComparison.OrdinalIgnoreCase)) return "";
                string code;
                return IsOfficialOpenAiPackageFullName(msix.Groups[2].Value, out code) ? code : "";
            }

            var pf = Regex.Match(path,
                @"\A([A-Za-z]:)\\Program Files(?: \(x86\))?\\OpenAI\.(Codex|ChatGPT)\\(?:ChatGPT|Codex)\.exe\z",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (pf.Success)
            {
                if (!string.Equals(pf.Groups[1].Value, SystemProgramFilesDrive(), StringComparison.OrdinalIgnoreCase)) return "";
                return pf.Groups[2].Value.ToLowerInvariant();
            }
            // 048 N4 / 052 M2：官方 npm 分发的 Codex CLI（@openai/codex 包）——不能只凭路径布局判身份，
            // 还要落在 npm/pnpm 全局前缀下 + 包目录 package.json 的 name 校验（见 IsOfficialNpmCodexPath）。
            if (IsOfficialNpmCodexPath(path)) return "codex";
            return "";
        }

        // 052 M2 / 054 P1+P2：npm / pnpm 分发的 Codex CLI 规则（前缀 + 路径布局 + 包名校验）
        //   - 前缀不再写死：读 npm 实际 prefix（npm_config_prefix 环境变量 / ~/.npmrc 的 prefix / `npm root -g` 缓存 300s）
        //     + 常见位置（%APPDATA%\npm、%ProgramFiles%\nodejs、%LOCALAPPDATA%\pnpm、%LOCALAPPDATA%\Volta\lib）
        //     ✗ 已删：任意用户路径的通用正则回退（060 N4 — 不再信任别的用户的 %APPDATA%\npm / pnpm / Volta）
        //   - 必须在某个可信前缀之下（.pnpm 虚拟 store 也必须在可信前缀下，不再单独放行）
        //   - 禁 '..' 路径段；必须以 \node_modules\@openai\codex\ 下的 codex.exe 结尾
        //   - 若包目录里有 package.json：必须出现 "name": "@openai/codex"（任意层级 name 字段）；无文件=不额外要求；是目录=拒（054 P4）；结果按 路径+mtime+长度 缓存（060 P6）
        // 056 N6：缓存加锁——多线程同时首次命中时只跑一次 npm root -g，不再各跑一遍
        static readonly object npmPrefixLock = new object();
        static List<string> npmPrefixCache = null;
        static DateTime npmPrefixCacheAt = DateTime.MinValue;

        // 056 N2：只接受「完全限定」的绝对路径（盘符+根 或 UNC）。
        // 相对路径被 Path.GetFullPath 按当前工作目录解析，等于凭空造出一个可写目录下的「可信前缀」；
        // "C:foo" 这种盘相对路径同理。
        static bool IsFullyQualifiedPath(string p)
        {
            if (string.IsNullOrEmpty(p)) return false;
            if (p.StartsWith("\\\\", StringComparison.Ordinal)) return true;
            return p.Length >= 3 && p[1] == ':' && (p[2] == '\\' || p[2] == '/');
        }

        static string NormNpmPrefix(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string t = s.Trim().Trim('"').Trim();
            if (t.Length == 0) return "";
            if (!IsFullyQualifiedPath(t)) return "";
            try { t = Path.GetFullPath(t); } catch { return ""; }
            if (!t.EndsWith("\\")) t += "\\";
            return t;
        }

        static List<string> TrustedNpmPrefixes()
        {
            // 056 N6：整段加锁——并发首次命中时只跑一次 npm root -g，后到的线程直接拿缓存
            lock (npmPrefixLock)
            {
                if (npmPrefixCache != null && (DateTime.UtcNow - npmPrefixCacheAt).TotalSeconds < 300) return npmPrefixCache;
                npmPrefixCache = ComputeTrustedNpmPrefixes();
                npmPrefixCacheAt = DateTime.UtcNow;
                return npmPrefixCache;
            }
        }

        static List<string> ComputeTrustedNpmPrefixes()
        {
            List<string> list = new List<string>();
            try
            {
                list.Add(NormNpmPrefix(Environment.GetEnvironmentVariable("npm_config_prefix")));
                list.Add(NormNpmPrefix(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm")));
                list.Add(NormNpmPrefix(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "nodejs")));
                list.Add(NormNpmPrefix(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "nodejs")));
                list.Add(NormNpmPrefix(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "pnpm")));
                list.Add(NormNpmPrefix(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Volta\\lib")));
                try
                {
                    string rc = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".npmrc");
                    if (File.Exists(rc))
                    {
                        foreach (string line in File.ReadAllLines(rc))
                        {
                            string t = line.Trim();
                            if (t.Length == 0 || t.StartsWith("#") || t.StartsWith(";")) continue;
                            int eq = t.IndexOf('=');
                            if (eq <= 0) continue;
                            if (string.Equals(t.Substring(0, eq).Trim(), "prefix", StringComparison.OrdinalIgnoreCase))
                                list.Add(NormNpmPrefix(t.Substring(eq + 1).Trim()));
                        }
                    }
                }
                catch { }
                try
                {
                    string outp = RunNpmRootG();          // 056 N1：限时执行，保证本调用在 ~2s 内返回
                    foreach (string ln in outp.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        string r = ln.Trim();
                        if (r.Length == 0) continue;
                        if (!IsFullyQualifiedPath(r)) continue;   // 056 N2：相对行直接丢，不按 CWD 解析
                        if (r.EndsWith("node_modules", StringComparison.OrdinalIgnoreCase))
                            r = r.Substring(0, r.Length - "node_modules".Length);
                        list.Add(NormNpmPrefix(r));
                    }
                }
                catch { }
                list.RemoveAll(delegate(string s) { return string.IsNullOrEmpty(s); });
            }
            catch { }
            return list;
        }

        // 056 N1：`cmd /c npm root -g` 的限时执行。
        //   V49.9 的写法把 ReadToEnd() 放在 WaitForExit(1500) 之前，而 ReadToEnd 会阻塞到子进程退出，
        //   那个 1500ms 超时与随后的 Kill() 实际不可达（实测假 npm 睡 7s 时本调用阻塞了 7098ms）。
        //   现在改成：stdout/stderr 交给后台线程读，主线程限时等；超时即 Kill 并放弃等待，
        //   保证即使孙进程（npm.cmd 自己又是一个 cmd）仍持有管道，本调用也在 ~2s 内返回。
        //   stderr 只排空、不参与前缀判定（056 N5）。
        // 058 M1：杀进程树（taskkill /T /F）。pr.Kill() 只杀直接子进程 cmd.exe，
        // 真正的 npm/node 孙进程仍活着并握着 stdout/stderr 管道。
        static void KillProcessTree(int pid)
        {
            try
            {
                System.Diagnostics.ProcessStartInfo k = new System.Diagnostics.ProcessStartInfo();
                k.FileName = "taskkill.exe";
                k.Arguments = "/T /F /PID " + pid;
                k.UseShellExecute = false;
                k.CreateNoWindow = true;
                k.RedirectStandardOutput = true;
                k.RedirectStandardError = true;
                Process tk = new Process();
                bool joined = false;
                try
                {
                    tk.StartInfo = k;
                    tk.Start();
                    // 068（067 P4-2）：两条读线程边跑边排空 → taskkill 输出即使 >4KB 也不会白等到 1000ms 超时再 Kill。
                    System.Threading.Thread ktOut = new System.Threading.Thread(delegate() { try { tk.StandardOutput.ReadToEnd(); } catch { } });
                    System.Threading.Thread ktErr = new System.Threading.Thread(delegate() { try { tk.StandardError.ReadToEnd(); } catch { } });
                    ktOut.IsBackground = true;
                    ktErr.IsBackground = true;
                    ktOut.Start();
                    ktErr.Start();
                    try { if (!tk.WaitForExit(1000)) tk.Kill(); } catch { }
                    try { tk.WaitForExit(300); } catch { }
                    try { joined = ktOut.Join(500) && ktErr.Join(500); } catch { }
                    if (joined)
                    {
                        // 070 P4-2：只有读线程确实都退出了才 Close 两管；否则别去碰它们还在读的对象（交 GC）
                        try { tk.StandardOutput.Close(); } catch { }
                        try { tk.StandardError.Close(); } catch { }
                    }
                }
                finally
                {
                    if (joined) { try { tk.Dispose(); } catch { } }
                }
            }
            catch { }
        }

        static string RunNpmRootG()
        {
            System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo();
            psi.FileName = "cmd.exe";
            psi.Arguments = "/c npm root -g";
            psi.UseShellExecute = false;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.CreateNoWindow = true;
            using (Process pr = new Process())
            {
                pr.StartInfo = psi;
                try { pr.Start(); } catch { return ""; }
                StringBuilder sb = new StringBuilder();
                System.Threading.ManualResetEvent done = new System.Threading.ManualResetEvent(false);
                int remaining = 2;
                // 066：两条专用后台线程各读一管（stdout 收、stderr 排空）——
                //      既有 BUG-03 的并发排空（防 stderr >4KB 管道死锁），又不占 ThreadPool 线程
                //      （V50.1 的 BeginOutputReadLine/BeginErrorReadLine 实测 threads 6→18 不回落）。
                System.Threading.Thread tOut = new System.Threading.Thread(delegate()
                {
                    try { string s = pr.StandardOutput.ReadToEnd(); lock (sb) { sb.Append(s); } } catch { }
                    if (System.Threading.Interlocked.Decrement(ref remaining) == 0) { try { done.Set(); } catch { } }
                });
                System.Threading.Thread tErr = new System.Threading.Thread(delegate()
                {
                    try { pr.StandardError.ReadToEnd(); } catch { }
                    if (System.Threading.Interlocked.Decrement(ref remaining) == 0) { try { done.Set(); } catch { } }
                });
                tOut.IsBackground = true;
                tErr.IsBackground = true;
                tOut.Start();
                tErr.Start();
                if (!done.WaitOne(1500))
                {
                    // 058 M1：pr.Kill() 只杀 cmd.exe 本身，npm/node 子进程会成孤儿、还握着管道 → taskkill /T /F 杀整棵树
                    try { KillProcessTree(pr.Id); } catch { }
                    try { if (!pr.HasExited) pr.Kill(); } catch { }
                    try { pr.WaitForExit(500); } catch { }
                    // 058 M1/M2 & 066：关掉两条管道 → 卡在 ReadToEnd 的读线程立刻退出（不残留线程）
                    try { pr.StandardOutput.Close(); } catch { }
                    try { pr.StandardError.Close(); } catch { }
                    // 067 P4-1：先 Join 等两条读线程退出，只有确实都退出了才 Dispose event
                    //          （否则晚到的 done.Set() 会打到已释放的 event——不再靠 try/catch 吞异常）
                    bool joined = false;
                    try { joined = tOut.Join(500) && tErr.Join(500); } catch { }
                    if (joined) { try { done.Dispose(); } catch { } }
                    return "";   // 超时的 sb 可能是残缺输出，不拿来当可信前缀
                }
                try { pr.WaitForExit(300); } catch { }
                // 070 P4-1：正常路径也用 Join 结果门控 Dispose（与超时路径同口径）
                bool joinedOk = false;
                try { joinedOk = tOut.Join(200) && tErr.Join(200); } catch { }
                if (joinedOk) { try { done.Dispose(); } catch { } }
                lock (sb) { return sb.ToString(); }
            }
        }
        // 060 P6：package.json 的结果缓存（路径 + mtime + 长度），避免每次判定都读盘。
        static readonly object npmPkgCacheLock = new object();
        static readonly Dictionary<string, string> npmPkgCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        static bool NpmPackageJsonOk(string pj)
        {
            try
            {
                if (Directory.Exists(pj)) return false;      // 054 P4：是目录 → 不当没文件，直接拒
                if (!File.Exists(pj)) return true;            // 没有 package.json：不额外要求
                DateTime mt = File.GetLastWriteTimeUtc(pj);
                long len = new FileInfo(pj).Length;
                string key = pj + "|" + mt.Ticks + "|" + len;
                lock (npmPkgCacheLock)
                {
                    string hit;
                    if (npmPkgCache.TryGetValue(key, out hit)) return hit == "1";
                }
                string txt = File.ReadAllText(pj);
                bool ok = Regex.IsMatch(txt, "\"name\"\\s*:\\s*\"@openai/codex\"", RegexOptions.CultureInvariant);
                lock (npmPkgCacheLock)
                {
                    if (npmPkgCache.Count > 64) npmPkgCache.Clear();
                    npmPkgCache[key] = ok ? "1" : "0";
                }
                return ok;
            }
            catch { return false; }
        }

        static bool IsOfficialNpmCodexPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string p = path.Replace('/', '\\');
            // 056 N3：按路径段判断 ".."，不再全串 IndexOf（后者会误杀 a..b 这类合法目录名）
            {
                string[] segs = p.Split(new char[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < segs.Length; i++)
                    if (string.Equals(segs[i], "..", StringComparison.Ordinal)) return false;
            }
            const string marker = @"\node_modules\@openai\codex\";
            if (p.IndexOf(marker, StringComparison.OrdinalIgnoreCase) < 0) return false;
            if (!Regex.IsMatch(p, @"\\node_modules\\@openai\\codex\\(?:.+\\)?codex\.exe\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) return false;
            bool underPrefix = false;
            foreach (string pfx in TrustedNpmPrefixes())
            {
                if (pfx.Length > 0 && p.StartsWith(pfx, StringComparison.OrdinalIgnoreCase)) { underPrefix = true; break; }
            }
            // 058 N4：不再用「任意用户的 %APPDATA%\npm」通用正则回退——只信 TrustedNpmPrefixes() 里的
            // 当前用户 / 本机 npm 前缀（含 %APPDATA%\npm、Program Files\nodejs、%LOCALAPPDATA%\pnpm|Volta、
            // npm_config_prefix、~/.npmrc 的 prefix、npm root -g）。别的用户的 npm 目录不再是可信前缀。
            if (!underPrefix) return false;
            int at = p.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (at >= 0)
            {
                string pkgDir = p.Substring(0, at + marker.Length);
                string pj = pkgDir + "package.json";
                // 060 P6：package.json 判定加缓存（key = 路径 + mtime ticks + 长度），别每次都读盘
                if (!NpmPackageJsonOk(pj)) return false;
            }
            return true;
        }

        // 实机优先取内核可验证的 MSIX PackageFullName（不依赖路径字符串伪装）
        public static string TryProcessPackageFullName(Process p)
        {
            if (p == null) return "";
            try
            {
                IntPtr h = p.Handle;
                if (h == IntPtr.Zero) return "";
                int len = 0;
                int rc = GetPackageFullName(h, ref len, null);
                // ERROR_INSUFFICIENT_BUFFER = 122
                if (rc != 122 || len <= 0 || len > 1024) return "";
                StringBuilder sb = new StringBuilder(len);
                rc = GetPackageFullName(h, ref len, sb);
                if (rc == 0) return sb.ToString();
            }
            catch { }
            return "";
        }

        // 实机运行扫描与窗口激活统一入口：先核验内核包身份，再走规范路径规则；
        // 若进程位于任何 WindowsApps 路径下却无内核包身份（非 MSIX 伪造进程），一律拒绝返回空串（修复 010 P2-1）。
        static string ResolveLiveProcessCode(Process p, string pname, out string ppath)
        {
            ppath = "";
            string nameCode = CodeOfProcess(pname);
            if (nameCode == "chatgpt" || nameCode == "codex")
            {
                ppath = TryProcessPath(p);
                string pkgFull = TryProcessPackageFullName(p);
                if (pkgFull.Length > 0)
                {
                    string pkgCode;
                    return IsOfficialOpenAiPackageFullName(pkgFull, out pkgCode) ? pkgCode : "";
                }
                if (ppath.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) >= 0) return "";
                return CodeOfProcessPath(pname, ppath);
            }
            return nameCode;
        }

        // 取进程映像路径：MainModule 在权限不足/进程退出时会抛异常，失败返回空
        public static string TryProcessPath(Process p)
        {
            if (p == null) return "";
            try
            {
                if (p.MainModule != null) return NormalizeProcessPath(p.MainModule.FileName ?? "");
            }
            catch { }
            return "";
        }

        public class Found
        {
            public string Code = "";
            public string Process = "";
            public string ExePath = "";
            public bool Running;
            public bool Installed;
            public string InstallPath = "";
            public List<string> DataPaths = new List<string>();
            public bool AutoDiscovered;
            public bool PendingConfirm;
            public string Source = "";
        }

        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);
        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT rect);
        [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h, ref WINDOWPLACEMENT placement);
        // 052 M6：SetFocus 的 P/Invoke 声明在 V49.7 删掉调用点后已无用，清掉
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc cb, IntPtr param);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder text, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextLength(IntPtr h);
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32.dll", EntryPoint = "GetWindowLong")] static extern int GetWindowLong32(IntPtr h, int index);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr64(IntPtr h, int index);
        delegate bool EnumWindowsProc(IntPtr h, IntPtr param);

        const int GwlExStyle = -20;        // GWL_EXSTYLE
        const int WsExToolWindow = 0x00000080;
        const int GwOwner = 4;

        // 32 位系统上没有 GetWindowLongPtrW，用 GetWindowLong 兜底
        static IntPtr GetWindowLongPtrSafe(IntPtr h, int index)
        {
            try
            {
                if (IntPtr.Size == 8) return GetWindowLongPtr64(h, index);
                return new IntPtr(GetWindowLong32(h, index));
            }
            catch { return IntPtr.Zero; }
        }

        // WS_EX_TOOLWINDOW：托盘气泡、辅助小窗，属性上就不是主窗
        static bool IsToolWindow(IntPtr h)
        {
            IntPtr ex = GetWindowLongPtrSafe(h, GwlExStyle);
            if (ex == IntPtr.Zero) return false;
            return (ex.ToInt64() & WsExToolWindow) != 0;
        }

        struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
        struct POINT { public int X; public int Y; }
        struct WINDOWPLACEMENT
        {
            public int length;
            public int flags;
            public int showCmd;
            public POINT ptMinPosition;
            public POINT ptMaxPosition;
            public RECT rcNormalPosition;
        }

        public class WindowTarget
        {
            public IntPtr Handle;
            public int Pid;
            public string ProcessName = "";
            public string ExePath = "";
            public string Title = "";
            public long Area;
            public int Width;          // V48.5.26-006：要区分「主窗」和「碎片小窗」，光看面积不够
            public int Height;
            public bool Tool;          // WS_EX_TOOLWINDOW
        }

        // 标题回退的来源：只认终端，不认 IDE。
        // IDE 的窗口标题是「正在编辑的文档 / 打开的项目」（"Codex.md - Visual Studio Code"、
        // "Codex - Trae CN"），拿它当身份就是把文档名、项目名当程序名（Codex 复核·阻塞一）。
        // 终端的标题是「正在跑的命令」，还剩一线可能，但也只能当线索，不自动切。
        static readonly HashSet<string> TerminalProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "windowsterminal","wt","openconsole","conhost","cmd","powershell","pwsh","bash","wsl",
            "mintty","alacritty","wezterm","wezterm-gui","tabby","conemu","conemuc","hyper","terminus"
        };

        // IDE：只作「已知开发进程」，不再参与标题识别。
        static readonly HashSet<string> IdeProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "code","code-insiders","codeinsiders","cursor","trae","traecn","qoder","qodercn",
            "windsurf","zed","sublime_text","devenv",
            "idea64","pycharm64","webstorm64","goland64","clion64","rider64","studio64",
            "datagrip64","phpstorm64","rubymine64"
        };

        static readonly HashSet<string> DevProcesses = Union(TerminalProcesses, IdeProcesses);

        static HashSet<string> Union(HashSet<string> a, HashSet<string> b)
        {
            HashSet<string> s = new HashSet<string>(a, StringComparer.OrdinalIgnoreCase);
            foreach (string x in b) s.Add(x);
            return s;
        }

        // 标题里可能出现的短名（Catalog 显示名覆盖不到的）。
        // 只给 BringToFront 用，不参与“在不在运行”的检测。
        // GPT 很宽（GPT-4、GPTs 都会中），将来若用于检测要先收紧
        static readonly Dictionary<string, string[]> TitleAliases =
            new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "doubaowork", new string[] { "豆包" } },
            { "deepseekharness", new string[] { "DeepSeek" } },
            { "chatgpt", new string[] { "GPT" } }
        };

        // 把某个 AI 的窗口顶到最前；找不到返回 false。
        // 只做一次性激活：最小化先还原，不置顶、不抢焦点循环、不自动粘贴、不发消息。
        public static bool BringToFront(string code)
        {
            string reason;
            return BringToFront(code, out reason);
        }

        // reason 给界面用：没窗口 / 多个窗口无法唯一定位 / 只有标题线索 / Windows 拒绝切前台
        public static bool BringToFront(string code, out string reason)
        {
            reason = "";
            string canon = Canonical(code);

            List<WindowTarget> targets = WindowsOfCode(canon);
            if (targets.Count > 0)
            {
                // 只认「正常主窗」：工具窗、附属弹窗、不可见、零面积、碎片小窗都排掉。
                // 排完正好一个才动它；还剩多个就是用户自己开了好几个窗，让用户自己点。
                List<WindowTarget> normal = NormalWindows(targets);
                if (normal.Count == 1)
                {
                    string detail = "";
                    if (ActivateTarget(normal[0], out detail)) return true;
                    reason = detail.Length > 0 ? detail : "Windows 没允许切到前台";
                    return false;
                }
                if (normal.Count == 0)
                {
                    reason = "只找到 " + targets.Count + " 个小窗口（" + DescribeTargets(targets) + "），没法替你选";
                    return false;
                }
                reason = "找到 " + normal.Count + " 个窗口（" + DescribeTargets(normal) + "），没法替你选，手动点开要的那个";
                return false;
            }

            // 终端里跑的 AI，进程名对不上（WindowsTerminal），
            // 窗口标题里可能带着产品名 —— 但那只是线索，不能当身份，更不能自动切。
            // V48.5.26（005）会照着标题自动切过去（Codex 复核·阻塞一）：
            // 「Codex.md - Visual Studio Code」「Codex - Trae CN」都能命中备用规则并自动入选。
            // V48.5.26-006：只把候选列出来让用户自己点，口令照旧留在剪贴板。
            List<WindowTarget> byTitle = WindowsByTitle(canon);
            if (byTitle.Count > 0)
            {
                reason = "只在窗口标题里看到「" + DisplayName(code) + "」（" + DescribeTargets(byTitle) + "），不确定是哪一个，手动点开再粘";
                return false;
            }
            reason = "没找到开着的「" + DisplayName(code) + "」窗口";
            return false;
        }

        // 碎片小窗的判据：两个方向都不到 160 像素、面积不到 25600。
        // 实测依据：Trae CN 的 105x105「Trae CN」窗、005 证据里的 64x64 / 180x64 辅助窗。
        // 真正的主窗两边都在 760 像素以上（ChatGPT 1090x760、WorkBuddy 1665x912、Trae 1583x949）。
        const int FragmentSide = 160;
        const long FragmentArea = 25600;

        static bool IsFragmentWindow(WindowTarget t)
        {
            if (t.Area <= 0) return true;
            if (t.Area >= FragmentArea) return false;
            return Math.Min(t.Width, t.Height) < FragmentSide;
        }

        // 排掉工具窗/附属弹窗/不可见/零面积/碎片小窗后，剩下的才算正常主窗。
        // V48.5.26（005）用「面积大 4 倍就选它」（core:2295-2304 的 DominantTarget），
        // 用户正在看的那一个会被换掉（Codex 复核·阻塞一）：006 不按面积选，多解就提示。
        static List<WindowTarget> NormalWindows(List<WindowTarget> list)
        {
            List<WindowTarget> normal = new List<WindowTarget>();
            foreach (WindowTarget t in list)
            {
                if (t == null) continue;
                if (t.Tool) continue;
                if (t.Area <= 0) continue;
                if (IsFragmentWindow(t)) continue;
                normal.Add(t);
            }
            return normal;
        }

        static void DisposeProcesses(Process[] procs)
        {
            if (procs == null) return;
            foreach (Process p in procs)
            {
                if (p != null) { try { p.Dispose(); } catch { } }
            }
        }

        // 033 BUG1：仅允许具体产品安装目录参与目录级身份推断，排除系统目录与用户/共享根目录
        static bool IsTrustedProductDir(string dir)
        {
            string d = NormalizeDirKey(dir);
            if (d.Length == 0) return false;
            if (d.IndexOf(@"\Windows\", StringComparison.OrdinalIgnoreCase) >= 0 ||
                d.EndsWith(@"\Windows", StringComparison.OrdinalIgnoreCase))
                return false;
            string[] segs = d.Split(new char[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
            if (segs.Length < 3) return false;
            if (segs.Length == 3 && string.Equals(segs[1], "Users", StringComparison.OrdinalIgnoreCase))
                return false;
            string tail = segs[segs.Length - 1].ToLowerInvariant();
            if (tail == "desktop" || tail == "downloads" || tail == "documents" ||
                tail == "temp" || tail == "tmp" || tail == "public" || tail == "programdata" ||
                tail == "appdata" || tail == "local" || tail == "roaming" || tail == "locallow" ||
                tail == "programs" || tail == "program files" || tail == "program files (x86)" ||
                tail == "common files" || tail == "windowsapps" || tail == "start menu" ||
                tail == "startup" || tail == "system32" || tail == "syswow64")
                return false;
            return true;
        }

        // 033 BUG1：排除助手/崩溃上报/更新器/卸载器/运行时等辅助进程，避免目录证据误拉辅助进程
        public static bool IsAutoDiscoveredHelperProcess(string processName, string exePath)
        {
            string pn = (processName ?? "").Trim();
            string fn = "";
            if (!string.IsNullOrEmpty(exePath))
            {
                try { fn = Path.GetFileNameWithoutExtension(exePath) ?? ""; } catch { }
            }
            string[] names = fn.Length > 0 && !string.Equals(fn, pn, StringComparison.OrdinalIgnoreCase)
                ? new string[] { pn, fn }
                : new string[] { pn.Length > 0 ? pn : fn };
            foreach (string raw in names)
            {
                if (string.IsNullOrEmpty(raw)) continue;
                if (IsUtilityExeName(raw)) return true;
                string low = raw.ToLowerInvariant();
                if (Regex.IsMatch(low,
                    @"(?:\A|[-_.\s])(?:helper|updater|update|crashpad|crashhandler|uninstall|uninstaller|setup|elevator|renderer|gpu|utility)\d*\z",
                    RegexOptions.CultureInvariant))
                    return true;
                if (low.Length >= 8 &&
                    (low.EndsWith("helper", StringComparison.Ordinal) ||
                     low.EndsWith("updater", StringComparison.Ordinal) ||
                     low.EndsWith("crashpad", StringComparison.Ordinal) ||
                     low.EndsWith("crashhandler", StringComparison.Ordinal) ||
                     low.EndsWith("uninstaller", StringComparison.Ordinal)))
                    return true;
            }
            return false;
        }

        static string CanonicalCodeOf(string code)
        {
            string ck = Norm(Canonical(code));
            return ck.Length > 0 ? ck : Norm(code);
        }

        static void AddTrustedProductDir(List<string> dirs, string dir)
        {
            string d = NormalizeDirKey(dir);
            if (!IsTrustedProductDir(d)) return;
            foreach (string x in dirs)
                if (string.Equals(x, d, StringComparison.OrdinalIgnoreCase)) return;
            dirs.Add(d);
        }

        static List<string> TrustedProductDirsOf(string installPath, string exePath)
        {
            List<string> dirs = new List<string>();
            if (!string.IsNullOrEmpty(installPath))
                AddTrustedProductDir(dirs, installPath);
            if (!string.IsNullOrEmpty(exePath))
            {
                string exeDir = "";
                try { exeDir = NormalizeDirKey(Path.GetDirectoryName(NormalizeProcessPath(exePath)) ?? ""); } catch { }
                if (exeDir.Length > 0)
                {
                    AddTrustedProductDir(dirs, exeDir);
                    string leaf = Path.GetFileName(exeDir).ToLowerInvariant();
                    if (leaf == "launcher" || leaf == "bin" || leaf == "current" || leaf == "app" ||
                        leaf.StartsWith("app-", StringComparison.Ordinal))
                    {
                        string parent = "";
                        try { parent = NormalizeDirKey(Path.GetDirectoryName(exeDir) ?? ""); } catch { }
                        if (parent.Length > 0) AddTrustedProductDir(dirs, parent);
                    }
                }
            }
            return dirs;
        }

        static bool IsProcInTrustedProductDir(string procDir, string itemDir)
        {
            if (!IsTrustedProductDir(procDir) || !IsTrustedProductDir(itemDir)) return false;
            if (string.Equals(procDir, itemDir, StringComparison.OrdinalIgnoreCase)) return true;
            return procDir.StartsWith(itemDir + "\\", StringComparison.OrdinalIgnoreCase);
        }

        static bool FoundMatchesProcessName(Found item, string np)
        {
            if (item == null || np.Length == 0) return false;
            if (!string.IsNullOrEmpty(item.Process) && Norm(item.Process) == np) return true;
            if (!string.IsNullOrEmpty(item.ExePath))
            {
                string fn = "";
                try { fn = Path.GetFileNameWithoutExtension(item.ExePath); } catch { }
                if (fn.Length > 0 && Norm(fn) == np) return true;
            }
            if (Norm(item.Code) == np) return true;
            return false;
        }

        // 033 BUG1：专供 BringToFront / WindowsOfCode 解析自动发现（Source=registry/process）的进程→code。
        // 规则：排除助手进程；精确 exe 路径优先（唯一命中，冲突返回空）；再看可信产品目录（最长前缀唯一命中，平手返回空）；
        // 最后按进程名兜底：路径未知时仅唯一候选通过（多候选歧义返回空）；路径已知且与候选记录路径冲突时拒绝不抢窗。
        public static string ResolveAutoDiscoveredCode(string processName, string exePath, List<Found> knownFound)
        {
            if (knownFound == null || knownFound.Count == 0) return "";
            if (IsAutoDiscoveredHelperProcess(processName, exePath)) return "";

            string np = Norm(processName);
            string normExe = NormalizeProcessPath(exePath);
            string procDir = "";
            if (normExe.Length > 0)
            {
                try { procDir = NormalizeDirKey(Path.GetDirectoryName(normExe) ?? ""); } catch { }
            }

            // 1) 精确 exe 路径命中（唯一才通过；多个不同 code 指向同一 exe 判冲突返回空）
            if (normExe.Length > 0)
            {
                List<string> exactCodes = new List<string>();
                foreach (Found item in knownFound)
                {
                    if (item == null || string.IsNullOrEmpty(item.Code) || Adapted(item.Code)) continue;
                    string itemExe = NormalizeProcessPath(item.ExePath);
                    if (itemExe.Length > 0 && string.Equals(itemExe, normExe, StringComparison.OrdinalIgnoreCase))
                    {
                        string ck = CanonicalCodeOf(item.Code);
                        if (ck.Length > 0 && !exactCodes.Contains(ck)) exactCodes.Add(ck);
                    }
                }
                if (exactCodes.Count == 1) return exactCodes[0];
                if (exactCodes.Count > 1) return "";
            }

            // 2) 可信产品目录命中（覆盖异名主程序与版本子目录如 app-x.y.z；按最长目录前缀消歧，平手判歧义返回空）
            if (procDir.Length > 0 && IsTrustedProductDir(procDir))
            {
                int bestLen = -1;
                List<string> dirCodes = new List<string>();
                foreach (Found item in knownFound)
                {
                    if (item == null || string.IsNullOrEmpty(item.Code) || Adapted(item.Code)) continue;
                    string ck = CanonicalCodeOf(item.Code);
                    if (ck.Length == 0) continue;
                    foreach (string itemDir in TrustedProductDirsOf(item.InstallPath, item.ExePath))
                    {
                        if (!IsProcInTrustedProductDir(procDir, itemDir)) continue;
                        if (itemDir.Length > bestLen)
                        {
                            bestLen = itemDir.Length;
                            dirCodes.Clear();
                            dirCodes.Add(ck);
                        }
                        else if (itemDir.Length == bestLen && !dirCodes.Contains(ck))
                        {
                            dirCodes.Add(ck);
                        }
                    }
                }
                if (dirCodes.Count == 1) return dirCodes[0];
                if (dirCodes.Count > 1) return "";
            }

            // 3) 进程名兜底：严格防路径冲突与同名歧义
            if (np.Length > 0)
            {
                List<string> nameCodes = new List<string>();
                bool anyHasRecordedLocation = false;
                foreach (Found item in knownFound)
                {
                    if (item == null || string.IsNullOrEmpty(item.Code) || Adapted(item.Code)) continue;
                    if (!FoundMatchesProcessName(item, np)) continue;
                    string ck = CanonicalCodeOf(item.Code);
                    if (ck.Length == 0) continue;
                    if (!nameCodes.Contains(ck)) nameCodes.Add(ck);
                    if (!string.IsNullOrEmpty(item.ExePath) || !string.IsNullOrEmpty(item.InstallPath))
                        anyHasRecordedLocation = true;
                }
                if (nameCodes.Count != 1) return "";
                if (normExe.Length > 0 && anyHasRecordedLocation) return "";
                return nameCodes[0];
            }

            return "";
        }

        // 033 BUG1：自定义 AI 路径保真解析（精确路径 > 可信产品目录 > 无冲突唯一进程名）
        static string ResolveCustomAgentCode(string processName, string exePath)
        {
            List<Cfg.CustomAgent> customs = Cfg.CustomAgents();
            if (customs == null || customs.Count == 0) return "";
            string np = Norm(processName);
            string normExe = NormalizeProcessPath(exePath);
            string procDir = "";
            if (normExe.Length > 0)
            {
                try { procDir = NormalizeDirKey(Path.GetDirectoryName(normExe) ?? ""); } catch { }
            }

            if (normExe.Length > 0)
            {
                List<string> exactCodes = new List<string>();
                foreach (Cfg.CustomAgent ca in customs)
                {
                    if (ca == null || string.IsNullOrEmpty(ca.Code) || Adapted(ca.Code)) continue;
                    string itemExe = NormalizeProcessPath(ca.ExePath);
                    if (itemExe.Length > 0 && string.Equals(itemExe, normExe, StringComparison.OrdinalIgnoreCase))
                    {
                        string ck = CanonicalCodeOf(ca.Code);
                        if (ck.Length > 0 && !exactCodes.Contains(ck)) exactCodes.Add(ck);
                    }
                }
                if (exactCodes.Count == 1) return exactCodes[0];
                if (exactCodes.Count > 1) return "";
            }

            if (procDir.Length > 0 && IsTrustedProductDir(procDir) && !IsAutoDiscoveredHelperProcess(processName, exePath))
            {
                int bestLen = -1;
                List<string> dirCodes = new List<string>();
                foreach (Cfg.CustomAgent ca in customs)
                {
                    if (ca == null || string.IsNullOrEmpty(ca.Code) || Adapted(ca.Code)) continue;
                    string ck = CanonicalCodeOf(ca.Code);
                    if (ck.Length == 0) continue;
                    foreach (string itemDir in TrustedProductDirsOf("", ca.ExePath))
                    {
                        if (!IsProcInTrustedProductDir(procDir, itemDir)) continue;
                        if (itemDir.Length > bestLen)
                        {
                            bestLen = itemDir.Length;
                            dirCodes.Clear();
                            dirCodes.Add(ck);
                        }
                        else if (itemDir.Length == bestLen && !dirCodes.Contains(ck))
                        {
                            dirCodes.Add(ck);
                        }
                    }
                }
                if (dirCodes.Count == 1) return dirCodes[0];
                if (dirCodes.Count > 1) return "";
            }

            if (np.Length > 0 && !IsAutoDiscoveredHelperProcess(processName, exePath))
            {
                List<string> nameCodes = new List<string>();
                bool anyHasExe = false;
                foreach (Cfg.CustomAgent ca in customs)
                {
                    if (ca == null || string.IsNullOrEmpty(ca.Code) || Adapted(ca.Code)) continue;
                    bool matched = (ca.ProcessName.Length > 0 && Norm(ca.ProcessName) == np) || Norm(ca.Code) == np;
                    if (!matched && !string.IsNullOrEmpty(ca.ExePath))
                    {
                        string fn = "";
                        try { fn = Path.GetFileNameWithoutExtension(ca.ExePath); } catch { }
                        if (fn.Length > 0 && Norm(fn) == np) matched = true;
                    }
                    if (!matched) continue;
                    string ck = CanonicalCodeOf(ca.Code);
                    if (ck.Length == 0) continue;
                    if (!nameCodes.Contains(ck)) nameCodes.Add(ck);
                    if (!string.IsNullOrEmpty(ca.ExePath)) anyHasExe = true;
                }
                if (nameCodes.Count != 1) return "";
                if (normExe.Length > 0 && anyHasExe) return "";
                return nameCodes[0];
            }

            return "";
        }

        // 033 BUG1：窗口激活真实调用链的统一解析入口（Catalog + OpenAI 安装规则 > custom_agents 路径保真 > 自动发现）
        public static string ResolveWindowProcessCode(string processName, string exePath, List<Found> knownFound)
        {
            string n = Norm(processName);
            string path = NormalizeProcessPath(exePath);
            if (path.Length > 0)
            {
                string byRule = CodeByInstallRule(path);
                if (byRule.Length > 0) return byRule;
            }
            if (n == "chatgpt" || n == "openai") return "";
            if (path.Length > 0 && path.IndexOf("openai.codex", StringComparison.OrdinalIgnoreCase) >= 0) return "";
            if (n == "codex" || n == "openaicodex")
            {
                if (path.Length == 0) return "codex";   // 路径读不到：006 保留的边界
                return "";                              // 路径已知但没命中精确安装规则：不认（048 F3）
            }

            string byCatalog = CodeOfCatalogProcessOnly(processName);
            if (byCatalog.Length > 0) return byCatalog;

            string byCustom = ResolveCustomAgentCode(processName, exePath);
            if (byCustom.Length > 0) return byCustom;

            return ResolveAutoDiscoveredCode(processName, exePath, knownFound);
        }

        // 按进程路径/进程名锁定目标，收集它所有可见的顶层窗口（排除 owned 弹窗）
        static List<WindowTarget> WindowsOfCode(string code)
        {
            List<WindowTarget> found = new List<WindowTarget>();
            string targetCode = CanonicalCodeOf(code);
            if (targetCode.Length == 0) return found;

            List<Found> cachedFound = Adapted(targetCode) ? null : ScanCached();

            Process[] procs;
            try { procs = Process.GetProcesses(); }
            catch { procs = new Process[0]; }

            try
            {
            foreach (Process p in procs)
            {
                string pname = "";
                try { pname = p.ProcessName; } catch { continue; }
                if (pname.Length == 0) continue;
                string nameCode = CodeOfProcess(pname);
                string ppath = "";
                string resolved = "";
                if (nameCode.Length > 0 && Adapted(nameCode))
                {
                    resolved = ResolveLiveProcessCode(p, pname, out ppath);
                }
                else if (nameCode.Length > 0 || cachedFound != null)
                {
                    if (nameCode.Length == 0 && IsAutoDiscoveredHelperProcess(pname, ""))
                        continue;
                    ppath = TryProcessPath(p);
                    resolved = ResolveWindowProcessCode(pname, ppath, cachedFound);
                }
                else
                {
                    continue;
                }
                string normResolved = CanonicalCodeOf(resolved);
                if (!string.Equals(normResolved, targetCode, StringComparison.OrdinalIgnoreCase)) continue;

                int pid = 0;
                IntPtr main = IntPtr.Zero;
                try { pid = p.Id; main = p.MainWindowHandle; }
                catch { continue; }

                List<WindowTarget> mine = new List<WindowTarget>();
                try
                {
                    // 委托必须留住：临时委托可能在调用期间被 GC 回收，
                    // 回调就一个都不触发，EnumWindows 直接返回“一个窗口都没有”（实测踩到过）。
                    EnumWindowsProc cb = delegate (IntPtr h, IntPtr l)
                    {
                        int wpid;
                        GetWindowThreadProcessId(h, out wpid);
                        if (wpid != pid) return true;
                        if (!IsWindowVisible(h)) return true;
                        if (GetWindow(h, GwOwner) != IntPtr.Zero) return true;   // GW_OWNER：跳过附属弹窗
                        if (IsToolWindow(h)) return true;                        // WS_EX_TOOLWINDOW：托盘/辅助窗
                        string title = WindowTitleOf(h);
                        if (title.Length == 0) return true;
                        WindowTarget t = new WindowTarget();
                        t.Handle = h;
                        t.Pid = pid;
                        t.ProcessName = pname;
                        t.ExePath = ppath;
                        t.Title = title;
                        t.Tool = IsToolWindow(h);
                        RECT r = new RECT();
                        bool got = false;
                        if (IsIconic(h))
                        {
                            // 最小化窗口的 GetWindowRect 只有 160x28，按还原后的位置算面积，
                            // 否则多窗口主窗会被托盘小窗比下去（Trae CN 三个窗口）
                            WINDOWPLACEMENT wp = new WINDOWPLACEMENT();
                            wp.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
                            if (GetWindowPlacement(h, ref wp)) { r = wp.rcNormalPosition; got = true; }
                        }
                        if (!got) got = GetWindowRect(h, out r);
                        if (got)
                        {
                            long w = Math.Max(0, r.Right - r.Left);
                            long hh = Math.Max(0, r.Bottom - r.Top);
                            t.Area = w * hh;
                            t.Width = (int)w;
                            t.Height = (int)hh;
                        }
                        mine.Add(t);
                        return true;
                    };
                    EnumWindows(cb, IntPtr.Zero);
                    GC.KeepAlive(cb);
                }
                catch { }

                if (mine.Count == 0 && main != IntPtr.Zero)
                {
                    // 048 F2：兜底（MainWindowHandle）也要像枚举分支一样取面积/过同样的过滤，
                    // 否则 Area=0 会被 NormalWindows 丢掉（报「0x0 小窗口」）。
                    bool fbOk = false;
                    try { fbOk = IsWindowVisible(main) && GetWindow(main, GwOwner) == IntPtr.Zero && !IsToolWindow(main); } catch { fbOk = false; }
                    if (fbOk)
                    {
                        WindowTarget t = new WindowTarget();
                        t.Handle = main;
                        t.Pid = pid;
                        t.ProcessName = pname;
                        t.ExePath = ppath;
                        t.Title = WindowTitleOf(main);
                        t.Tool = false;
                        RECT r = new RECT();
                        bool got = false;
                        if (IsIconic(main))
                        {
                            WINDOWPLACEMENT wp = new WINDOWPLACEMENT();
                            wp.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
                            if (GetWindowPlacement(main, ref wp)) { r = wp.rcNormalPosition; got = true; }
                        }
                        if (!got) got = GetWindowRect(main, out r);
                        if (got)
                        {
                            long w = Math.Max(0, r.Right - r.Left);
                            long hh = Math.Max(0, r.Bottom - r.Top);
                            t.Area = w * hh;
                            t.Width = (int)w;
                            t.Height = (int)hh;
                            if (t.Area > 0) mine.Add(t);
                        }
                    }
                }

                foreach (WindowTarget t in mine)
                {
                    bool dup = false;
                    foreach (WindowTarget x in found) if (x.Handle == t.Handle) { dup = true; break; }
                    if (!dup) found.Add(t);
                }
            }
            }
            finally { DisposeProcesses(procs); }
            return found;
        }

        // 标题回退：只在终端里找，且必须标题命中，避免把浏览器标签顶上来。
        // V48.5.26-006：IDE 不再参与（IDE 标题是文档名/项目名），且命中也只是线索，不自动切。
        static List<WindowTarget> WindowsByTitle(string code)
        {
            int myPid = 0;
            try { myPid = Process.GetCurrentProcess().Id; } catch { }
            List<WindowTarget> found = new List<WindowTarget>();
            try
            {
                EnumWindowsProc cb = delegate (IntPtr h, IntPtr l)
                {
                    if (!IsWindowVisible(h)) return true;
                    string title = WindowTitleOf(h);
                    if (title.Length == 0) return true;
                    int pid = 0;
                    GetWindowThreadProcessId(h, out pid);
                    if (myPid != 0 && pid == myPid) return true;
                    if (!IsTerminalProcess(pid)) return true;
                    if (!TitleMatches(title, code)) return true;

                    WindowTarget t = new WindowTarget();
                    t.Handle = h;
                    t.Pid = pid;
                    t.Title = title;
                    t.Tool = IsToolWindow(h);
                    RECT r = new RECT();
                    if (GetWindowRect(h, out r))
                    {
                        long w = Math.Max(0, r.Right - r.Left);
                        long hh = Math.Max(0, r.Bottom - r.Top);
                        t.Area = w * hh;
                        t.Width = (int)w;
                        t.Height = (int)hh;
                    }
                    try
                    {
                        using (Process p = Process.GetProcessById(pid))
                        {
                            t.ProcessName = p.ProcessName;
                            t.ExePath = TryProcessPath(p);
                        }
                    }
                    catch { }
                    found.Add(t);
                    return true;
                };
                EnumWindows(cb, IntPtr.Zero);
                GC.KeepAlive(cb);
            }
            catch { }
            return found;
        }

        static string WindowTitleOf(IntPtr h)
        {
            try
            {
                int len = GetWindowTextLength(h);
                if (len <= 0) return "";
                StringBuilder sb = new StringBuilder(Math.Min(len + 2, 514));
                if (GetWindowText(h, sb, sb.Capacity) <= 0) return "";
                return sb.ToString().Trim();
            }
            catch { return ""; }
        }

        static string DescribeTargets(List<WindowTarget> list)
        {
            StringBuilder sb = new StringBuilder();
            int show = Math.Min(3, list.Count);
            for (int i = 0; i < show; i++)
            {
                if (i > 0) sb.Append("；");
                string title = list[i].Title ?? "";
                if (title.Length > 28) title = title.Substring(0, 28) + "…";
                sb.Append(list[i].ProcessName + "(" + list[i].Pid + ") " + title + " " + list[i].Width + "x" + list[i].Height);
            }
            if (list.Count > show) sb.Append(" 等");
            return sb.ToString();
        }

        // 一次性激活并核实：前台 HWND 必须是目标窗口本身。
        // V48.5.26（005）只要「前台窗口属于同一进程」就算成功（core:2490-2493），
        // 同 PID 的另一个窗口在前台时也会被当成叫对了（Codex 复核·阻塞一）。
        // V48.5.26-006：只认前台 HWND == 目标 HWND；前台是同 PID 的另一个窗口时明说，不算成功。
        static bool ActivateTarget(WindowTarget t, out string detail)
        {
            detail = "";
            try
            {
                if (IsIconic(t.Handle)) ShowWindow(t.Handle, 9);   // SW_RESTORE
                else ShowWindow(t.Handle, 5);                       // SW_SHOW，不改最大化/普通状态

                IntPtr fg = GetForegroundWindow();
                int fgPid = 0;
                uint fgThread = 0;
                if (fg != IntPtr.Zero) fgThread = (uint)GetWindowThreadProcessId(fg, out fgPid);
                int targetPid = 0;
                uint targetThread = (uint)GetWindowThreadProcessId(t.Handle, out targetPid);

                // 048 S2：当前线程也要进输入组（原来只把 fg 和 target 两个外部线程并在一起，自己没进组）
                uint curThread = GetCurrentThreadId();
                bool attachedFg = false, attachedTarget = false;
                try
                {
                    if (fgThread != 0 && fgThread != curThread)
                        attachedFg = AttachThreadInput(curThread, fgThread, true);
                    if (targetThread != 0 && targetThread != curThread)
                        attachedTarget = AttachThreadInput(curThread, targetThread, true);
                    BringWindowToTop(t.Handle);
                    SetForegroundWindow(t.Handle);
                    // 048 N7 / 052 M6：S2 后本线程进了输入组，SetFocus 跨进程会真生效；SetForegroundWindow 被拒时它会把键盘焦点留给后台窗，所以删掉。这是有意的行为变更（失败就干净失败），不是 no-op。
                }
                finally
                {
                    if (attachedFg) AttachThreadInput(curThread, fgThread, false);
                    if (attachedTarget) AttachThreadInput(curThread, targetThread, false);
                }

                // 前台切换有几十毫秒延迟，核实前给一点时间
                for (int i = 0; i < 8; i++)
                {
                    IntPtr now = GetForegroundWindow();
                    string why = "";
                    if (IsActivationConfirmed(now, t, out why)) return true;
                    if (i < 7) System.Threading.Thread.Sleep(40);
                }

                IntPtr fgNow = GetForegroundWindow();
                string detail2 = "";
                IsActivationConfirmed(fgNow, t, out detail2);
                detail = detail2;
                return false;
            }
            catch { detail = "Windows 没允许切到前台"; return false; }
        }

        // 激活成功的唯一判据：前台 HWND 就是目标窗口本身。
        // 同一个进程的另一个窗口在前台不算成功（Codex 复核·阻塞一）。
        static bool IsActivationConfirmed(IntPtr fg, WindowTarget t, out string detail)
        {
            detail = "";
            if (t == null) return false;
            if (fg != IntPtr.Zero && fg == t.Handle) return true;
            int fgPid = 0;
            if (fg != IntPtr.Zero) GetWindowThreadProcessId(fg, out fgPid);
            if (fgPid != 0 && fgPid == t.Pid)
            {
                detail = "前台是同一个程序的另一个窗口，没法确认叫对了哪个";
                return false;
            }
            detail = "Windows 没允许切到前台";
            return false;
        }

        static bool IsDevProcess(int pid)
        {
            try
            {
                using (Process p = Process.GetProcessById(pid)) return IsDevProcessName(p.ProcessName);
            }
            catch { return false; }
        }

        // 标题回退只认终端：IDE 的标题是文档名/项目名，不能当身份
        static bool IsTerminalProcess(int pid)
        {
            try
            {
                using (Process p = Process.GetProcessById(pid)) return IsTerminalProcessName(p.ProcessName);
            }
            catch { return false; }
        }

        static bool IsTerminalProcessName(string name)
        {
            string n = Norm(name);
            if (n.Length == 0) return false;
            return TerminalProcesses.Contains(n);
        }

        // config.ini 的 dev_processes=xxx;yyy 可以补终端/IDE 进程名，不用改程序
        static readonly HashSet<string> DevProcessesExtra = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static DateTime devExtraAt = DateTime.MinValue;
        static readonly object DevExtraLock = new object();

        static bool IsDevProcessName(string name)
        {
            string n = Norm(name);
            if (n.Length == 0) return false;
            if (DevProcesses.Contains(n)) return true;
            lock (DevExtraLock)
            {
                if ((DateTime.UtcNow - devExtraAt).TotalSeconds > 5)
                {
                    devExtraAt = DateTime.UtcNow;
                    DevProcessesExtra.Clear();
                    foreach (string s in Cfg.Get("dev_processes", "").Split(';'))
                    {
                        string x = Norm(s);
                        if (x.Length > 0) DevProcessesExtra.Add(x);
                    }
                }
                return DevProcessesExtra.Contains(n);
            }
        }

        // 窗口标题里是否带着这个 AI 的名字：原始标题 + 分隔符词边界，不先删空格
        // V48.5.26-006：文档名、项目名不算身份（Codex 复核·阻塞一），
        // "Codex.md - Visual Studio Code"、"Codex - Trae CN" 这类标题不再命中。
        static bool TitleMatches(string rawTitle, string code)
        {
            string k = Norm(Canonical(code));
            if (k.Length == 0 || string.IsNullOrEmpty(rawTitle)) return false;
            if (LooksLikeDocumentTitle(rawTitle)) return false;
            if (LooksLikeIdeWindowTitle(rawTitle)) return false;

            List<string> words = new List<string>();
            words.Add(k);
            words.Add(DisplayName(code));
            foreach (string[] row in Catalog)
            {
                if (Norm(row[0]) != k) continue;
                words.Add(row[1]);
                break;
            }
            string[] extra;
            if (TitleAliases.TryGetValue(k, out extra))
                foreach (string a in extra) words.Add(a);

            foreach (string w in words)
            {
                string word = (w ?? "").Trim();
                if (word.Length < 2) continue;
                if (word.Length < 3 && !HasCjk(word)) continue;
                if (ContainsWord(rawTitle, word)) return true;
            }
            return false;
        }

        static bool ContainsWord(string text, string word)
        {
            int start = 0;
            while ((start = text.IndexOf(word, start, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                bool leftOk = start == 0 || !IsWordChar(text[start - 1]) || HasCjk(word);
                int end = start + word.Length;
                bool rightOk = end >= text.Length || !IsWordChar(text[end]) || HasCjk(word);
                if (leftOk && rightOk) return true;
                start++;
            }
            return false;
        }

        static bool IsWordChar(char c)
        {
            return char.IsLetterOrDigit(c) || c == '_';
        }

        static bool HasCjk(string s)
        {
            foreach (char c in s) if (c >= 0x2E80) return true;
            return false;
        }

        // 标题里带文件名的，多半是「正在编辑这个文档」，不是「这个程序就是它」：
        // "Codex.md - Visual Studio Code"、"严父供.py - vim" 都属于这一类。
        static readonly string[] DocExtensions = new string[]
        {
            ".md", ".txt", ".cs", ".py", ".js", ".ts", ".tsx", ".jsx", ".json", ".yml", ".yaml",
            ".toml", ".ini", ".log", ".cpp", ".h", ".hpp", ".java", ".go", ".rs", ".html", ".css",
            ".vue", ".sh", ".ps1", ".bat", ".cmd", ".sql", ".xml"
        };

        static bool LooksLikeDocumentTitle(string title)
        {
            if (string.IsNullOrEmpty(title)) return false;
            for (int i = 0; i < DocExtensions.Length; i++)
            {
                string e = DocExtensions[i];
                int at = title.IndexOf(e, StringComparison.OrdinalIgnoreCase);
                if (at < 0) continue;
                int after = at + e.Length;
                if (after >= title.Length) return true;                 // 扩展名结尾
                char c = title[after];
                if (c == ' ' || c == '-' || c == '\u00b7' || c == '|' || c == ',' || c == ':' ||
                    c == '\uff1a' || c == '(' || c == '\uff08' || c == '_') return true;
            }
            return false;
        }

        // IDE 的窗口标题是「<文档或项目> - <IDE 名字>」，那是项目标题，不是程序身份。
        static readonly string[] IdeWindowTitles = new string[]
        {
            "visual studio code", "trae cn", "cursor", "windsurf", "zed", "qoder", "qoder cn",
            "sublime text", "visual studio", "intellij idea", "pycharm", "webstorm", "goland",
            "clion", "rider", "datagrip", "phpstorm", "rubymine"
        };

        static bool LooksLikeIdeWindowTitle(string title)
        {
            if (string.IsNullOrEmpty(title)) return false;
            string low = title.ToLowerInvariant();
            for (int i = 0; i < IdeWindowTitles.Length; i++)
            {
                string suffix = " - " + IdeWindowTitles[i];
                if (low.EndsWith(suffix, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        // 进程/注册表扫描很重：缓存 30 秒；「重新检测」走 Scan() 强制全扫
        static readonly object CacheLock = new object();
        static readonly object ScanWorkLock = new object();
        static List<Found> cached;
        static List<Found> cachedPending;
        static DateTime cachedAt = DateTime.MinValue;
        public const int CacheSeconds = 30;

        static bool CacheValid()
        {
            return cached != null && (DateTime.UtcNow - cachedAt).TotalSeconds < CacheSeconds;
        }

        public static List<Found> ScanCached()
        {
            lock (CacheLock) { if (CacheValid()) return cached; }
            lock (ScanWorkLock)
            {
                lock (CacheLock) { if (CacheValid()) return cached; }
                List<Found> fresh = ScanCore();
                lock (CacheLock) { cached = fresh; cachedAt = DateTime.UtcNow; }
                return fresh;
            }
        }

        // 「疑似 AI（待你确认）」列表：只来自模糊目录扫描和非 OpenAI 商店包，不直接进主看板
        public static List<Found> ScanPending()
        {
            lock (CacheLock)
            {
                // 048 S1：UI 线程会调这里；有缓存（哪怕过期）就直接用，不在 UI 线程同步跑全量 ScanCore。
                // 首次完全没有缓存时才扫描一次；之后的刷新由后台轮询的 ScanCached 负责。
                if (cachedPending != null)
                    return new List<Found>(cachedPending);
            }
            ScanCached();
            lock (CacheLock)
            {
                return cachedPending != null ? new List<Found>(cachedPending) : new List<Found>();
            }
        }

        public static void InvalidateScanCache()
        {
            lock (CacheLock) { cached = null; cachedPending = null; cachedAt = DateTime.MinValue; }
        }

        public static List<Found> Scan()
        {
            lock (ScanWorkLock) { return ScanCore(); }
        }

        // 强制重扫并写回缓存：用户点「重新检测」时用，保证 AI 行立即拿到新结果
        public static List<Found> ScanNow()
        {
            List<Found> fresh = Scan();
            lock (CacheLock) { cached = fresh; cachedAt = DateTime.UtcNow; }
            return fresh;
        }

        static readonly string[] IgnoredExeTokens = new string[]
        {
            "unins","uninst","uninstall","update","updater","squirrel","crash","crashpad",
            "helper","elevat","elevator","setup","vcredist","createdump",
            "node","python","pythonw","git","cmd","powershell","pwsh","conhost","rg","fd","jq"
        };

        // 工具/卸载/运行时 exe 过滤：采用精确或词边界/纯数字后缀匹配，避免误杀 GitMind、nodefox 等正常应用
        public static bool IsUtilityExeName(string fileNameNoExt)
        {
            string raw = (fileNameNoExt ?? "").Trim();
            if (raw.Length == 0) return true;
            if (IsNonAiUtilityOrProbe(raw)) return true;
            string low = raw.ToLowerInvariant();
            if (Regex.IsMatch(low, @"\Aunins(?:t(?:all)?)?\d*(?:[-_. ]|\z)", RegexOptions.CultureInvariant))
                return true;
            foreach (string tok in IgnoredExeTokens)
            {
                if (low == tok) return true;
                if (low.StartsWith(tok + "-", StringComparison.Ordinal) ||
                    low.StartsWith(tok + "_", StringComparison.Ordinal) ||
                    low.StartsWith(tok + ".", StringComparison.Ordinal) ||
                    low.StartsWith(tok + " ", StringComparison.Ordinal))
                    return true;
                if (low.Length > tok.Length && low.StartsWith(tok, StringComparison.Ordinal))
                {
                    bool allDigits = true;
                    for (int i = tok.Length; i < low.Length; i++)
                    {
                        if (low[i] < '0' || low[i] > '9') { allDigits = false; break; }
                    }
                    if (allDigits) return true;
                }
            }
            return false;
        }

        static string CompactAlphaNum(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            StringBuilder sb = new StringBuilder(s.Length);
            foreach (char c in s.ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(c) || c > 127) sb.Append(c);
            }
            return sb.ToString();
        }

        // 只读、有界地在安装目录（含 1 层常见子目录 app/bin/current/launcher/app-*）里找主程序 .exe；
        // 必须达到可信匹配门槛（MinPrimaryExeScore），不匹配则返回 "" 交由确认流提示手选
        public static string FindPrimaryExeInDir(string dir, string hintName)
        {
            const int MinPrimaryExeScore = 70;
            if (string.IsNullOrEmpty(dir)) return "";
            try { if (!Directory.Exists(dir)) return ""; } catch { return ""; }

            List<string> searchDirs = new List<string>();
            searchDirs.Add(dir);
            try
            {
                foreach (string sub in Directory.GetDirectories(dir))
                {
                    string sn = Path.GetFileName(sub) ?? "";
                    string low = sn.ToLowerInvariant();
                    if (low == "app" || low == "bin" || low == "current" || low == "launcher" ||
                        low.StartsWith("app-", StringComparison.Ordinal))
                    {
                        searchDirs.Add(sub);
                        if (searchDirs.Count >= 8) break;
                    }
                }
            }
            catch { }

            string normHint = Norm(hintName);
            string compactHint = CompactAlphaNum(hintName);
            string canHint = normHint.Length > 0 ? Norm(Canonical(hintName)) : "";
            string stemHint = normHint.Length > 0 ? StripTrivialSuffix(normHint) : "";
            string dirStem = Norm(Path.GetFileName(dir.TrimEnd('\\', '/')));
            string compactDirStem = CompactAlphaNum(dirStem);

            string bestExe = "";
            int bestScore = -1;
            bool bestHasHint = false;
            int checkedCount = 0;

            for (int d = 0; d < searchDirs.Count; d++)
            {
                string[] files;
                try { files = Directory.GetFiles(searchDirs[d], "*.exe"); }
                catch { continue; }
                foreach (string f in files)
                {
                    checkedCount++;
                    if (checkedCount > 40) break;
                    string fn = "";
                    try { fn = Path.GetFileNameWithoutExtension(f); } catch { continue; }
                    if (IsUtilityExeName(fn)) continue;
                    string nfn = Norm(fn);
                    string cfn = CompactAlphaNum(fn);
                    int score = (d == 0) ? 20 : 10;
                    bool hasHintMatch = false;
                    int minRevNfn = HasNonAscii(nfn) ? 2 : 4;
                    int minRevCfn = HasNonAscii(cfn) ? 2 : 4;
                    if (normHint.Length > 0 && (nfn == normHint || nfn == canHint || (compactHint.Length > 0 && cfn == compactHint)))
                    {
                        score += 100;
                        hasHintMatch = true;
                    }
                    else if (stemHint.Length >= 3 && (nfn == stemHint || StripTrivialSuffix(nfn) == stemHint))
                    {
                        score += 80;
                        hasHintMatch = true;
                    }
                    else if (normHint.Length >= 3 && (nfn.IndexOf(normHint, StringComparison.OrdinalIgnoreCase) >= 0 || (nfn.Length >= minRevNfn && normHint.IndexOf(nfn, StringComparison.OrdinalIgnoreCase) >= 0)))
                    {
                        score += 60;
                        hasHintMatch = true;
                    }
                    else if (compactHint.Length >= 3 && (cfn.IndexOf(compactHint, StringComparison.OrdinalIgnoreCase) >= 0 || (cfn.Length >= minRevCfn && compactHint.IndexOf(cfn, StringComparison.OrdinalIgnoreCase) >= 0)))
                    {
                        score += 60;
                        hasHintMatch = true;
                    }
                    else if (dirStem.Length >= 4 && (nfn == dirStem || nfn.IndexOf(dirStem, StringComparison.OrdinalIgnoreCase) >= 0 || (compactDirStem.Length >= 4 && cfn.IndexOf(compactDirStem, StringComparison.OrdinalIgnoreCase) >= 0)))
                    {
                        score += 40;
                    }

                    if (hasHintMatch && (!bestHasHint || score > bestScore))
                    {
                        bestScore = score;
                        bestExe = f;
                        bestHasHint = true;
                    }
                }
                if (checkedCount > 40) break;
            }
            return (bestHasHint && bestScore >= MinPrimaryExeScore) ? bestExe : "";
        }

        // 统一解析注册表 InstallLocation 与 DisplayIcon：去引号、去 ,0、校验路径存在性，同时回收 exe 与安装目录（.ico 时从目录补找主 exe）
        public static void ResolveInstallPathAndExe(string installLoc, string displayIcon, out string dir, out string exePath)
        {
            dir = "";
            exePath = "";
            string loc = (installLoc ?? "").Trim().Trim('"');
            if (loc.Length > 0)
            {
                try { if (Directory.Exists(loc)) dir = loc; } catch { }
            }
            string rawIcon = (displayIcon ?? "").Trim();
            if (rawIcon.Length > 0)
            {
                string ic = rawIcon.Replace("\"", "");
                int comma = ic.IndexOf(',');
                if (comma >= 0) ic = ic.Substring(0, comma);
                ic = ic.Trim();
                if (ic.Length > 0)
                {
                    try
                    {
                        if (ic.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(ic))
                        {
                            exePath = ic;
                            if (dir.Length == 0)
                            {
                                string parent = Path.GetDirectoryName(ic);
                                if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent)) dir = parent;
                            }
                        }
                        else if (File.Exists(ic))
                        {
                            if (dir.Length == 0)
                            {
                                string parent = Path.GetDirectoryName(ic);
                                if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent)) dir = parent;
                            }
                        }
                        else if (Directory.Exists(ic))
                        {
                            if (dir.Length == 0) dir = ic;
                        }
                        else if (dir.Length == 0)
                        {
                            string parent = Path.GetDirectoryName(ic);
                            if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent)) dir = parent;
                        }
                    }
                    catch { }
                }
            }
            if (dir.Length > 0 && exePath.Length == 0)
            {
                exePath = FindPrimaryExeInDir(dir, Path.GetFileName(dir.TrimEnd('\\', '/')));
            }
        }

        static string StripTrivialSuffix(string code)
        {
            string s = Norm(code);
            string[] suffixes = new string[] { "desktop", "client", "app", "cn", "code", "bot" };
            foreach (string suf in suffixes)
            {
                if (s.EndsWith(suf, StringComparison.OrdinalIgnoreCase) && s.Length - suf.Length >= 4)
                    return s.Substring(0, s.Length - suf.Length);
            }
            return s;
        }

        // 判重逻辑：先做精确与 Canonical 匹配（保留豆包工作->doubaowork / workbuddy-app->workbuddy 去重）；
        // 后缀剥离启发（StripTrivialSuffix）仅用于双方均非 Catalog 产品的陌生条目，绝不把不同 Catalog 产品因后缀判重
        public static bool IsDuplicateCode(string code, HashSet<string> seen)
        {
            if (seen == null || string.IsNullOrEmpty(code)) return false;
            if (seen.Contains(code)) return true;
            string can = Norm(Canonical(code));
            if (can.Length > 0 && seen.Contains(can)) return true;
            bool codeIsCat = Adapted(code);
            string stem = StripTrivialSuffix(code);
            foreach (string k in seen)
            {
                if (string.Equals(k, code, StringComparison.OrdinalIgnoreCase)) return true;
                string kCan = Norm(Canonical(k));
                if (can.Length > 0 && string.Equals(kCan, can, StringComparison.OrdinalIgnoreCase)) return true;
                bool kIsCat = Adapted(k);
                if (codeIsCat || kIsCat) continue;
                if (stem.Length >= 4 && string.Equals(StripTrivialSuffix(k), stem, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        static int SourceRank(string src)
        {
            string s = Norm(src);
            if (s == "catalog") return 5;
            if (s == "custom") return 4;
            if (s == "registry") return 3;
            if (s == "process") return 2;
            if (s == "appx_pending" || s == "fuzzy_dir") return 1;
            return 0;
        }

        // B1 防御性出口合并：按 Canonical 归一化合并，保留全字段不丢失：
        // - Code：命中 Catalog 时优先采用 Catalog 规范代号
        // - Source：按可信度 catalog > custom > registry > process > pending 取高（同级保留先到非空）
        // - Running / Installed / AutoDiscovered / PendingConfirm：取逻辑 OR（主列表项 PendingConfirm 恒为 false）
        // - Process / ExePath / InstallPath：优先非空，运行中条目的实测 exe 优先于未运行条目；DataPaths 取并集
        public static List<Found> MergeByCanonical(List<Found> raw)
        {
            List<Found> merged = new List<Found>();
            if (raw == null) return merged;
            Dictionary<string, Found> byCan = new Dictionary<string, Found>(StringComparer.OrdinalIgnoreCase);
            foreach (Found f in raw)
            {
                if (f == null) continue;
                string can = Norm(Canonical(f.Code));
                if (can.Length == 0) can = Norm(f.Code);
                if (can.Length == 0) continue;

                Found cur;
                if (!byCan.TryGetValue(can, out cur))
                {
                    if (Adapted(can)) f.Code = can;
                    byCan[can] = f;
                    merged.Add(f);
                    continue;
                }
                if (Adapted(can)) cur.Code = can;
                if (SourceRank(f.Source) > SourceRank(cur.Source))
                    cur.Source = f.Source;
                else if (string.IsNullOrEmpty(cur.Source) && !string.IsNullOrEmpty(f.Source))
                    cur.Source = f.Source;

                bool incomingWinsLive = !cur.Running && f.Running;
                cur.Running = cur.Running || f.Running;
                cur.Installed = cur.Installed || f.Installed;
                cur.AutoDiscovered = cur.AutoDiscovered || f.AutoDiscovered;
                cur.PendingConfirm = cur.PendingConfirm || f.PendingConfirm;

                if ((cur.Process.Length == 0 || incomingWinsLive) && f.Process.Length > 0) cur.Process = f.Process;
                if ((cur.ExePath.Length == 0 || incomingWinsLive) && f.ExePath.Length > 0) cur.ExePath = f.ExePath;
                if (cur.InstallPath.Length == 0 && f.InstallPath.Length > 0) cur.InstallPath = f.InstallPath;
                if (f.DataPaths != null)
                {
                    foreach (string dp in f.DataPaths) AddDataPath(cur, dp);
                }
            }
            return merged;
        }

        static string NormalizeDirKey(string dir)
        {
            string p = NormalizeProcessPath(dir).TrimEnd('\\', '/');
            return p;
        }

        static int PathDepth(string dir)
        {
            string p = NormalizeDirKey(dir);
            if (p.Length == 0) return 0;
            string[] segs = p.Split(new char[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
            return segs.Length;
        }

        // 仅在具体产品安装目录深度（>=3 段，避免 C:\Program Files 或 C:\Users\X\AppData 等共享根）下判断同目录/父子目录关系
        static bool IsSameOrNestedProductDir(string a, string b)
        {
            string da = NormalizeDirKey(a);
            string db = NormalizeDirKey(b);
            if (da.Length == 0 || db.Length == 0) return false;
            if (string.Equals(da, db, StringComparison.OrdinalIgnoreCase))
                return PathDepth(da) >= 3;
            string shorter = da.Length < db.Length ? da : db;
            string longer = da.Length < db.Length ? db : da;
            if (PathDepth(shorter) < 3) return false;
            // 排除常见共享安装根（Programs / Local / Roaming / Program Files）
            string tail = Path.GetFileName(shorter).ToLowerInvariant();
            if (tail == "programs" || tail == "local" || tail == "roaming" || tail == "appdata" ||
                tail == "program files" || tail == "program files (x86)")
                return false;
            return longer.StartsWith(shorter + "\\", StringComparison.OrdinalIgnoreCase);
        }

        static string CodeOfCatalogProcessOnly(string processName)
        {
            string n = Norm(processName);
            if (n.Length == 0) return "";
            foreach (string[] row in Catalog)
            {
                foreach (string p in row[2].Split(';'))
                    if (Norm(p) == n) return row[0];
            }
            return "";
        }

        static bool PathHasCatalogAliasSegment(string path, string catalogCode)
        {
            string normPath = NormalizeProcessPath(path);
            if (normPath.Length == 0 || string.IsNullOrEmpty(catalogCode)) return false;
            string[] segs = normPath.Split(new char[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string[] row in Catalog)
            {
                if (!string.Equals(Norm(row[0]), Norm(catalogCode), StringComparison.OrdinalIgnoreCase)) continue;
                List<string> aliases = new List<string>();
                aliases.Add(Norm(row[0]));
                aliases.Add(Norm(row[1]));
                foreach (string a in row[2].Split(';'))
                {
                    string na = Norm(a);
                    if (na.Length >= 3) aliases.Add(na);
                }
                for (int i = 0; i < segs.Length; i++)
                {
                    string seg = Norm(segs[i]);
                    if (seg.Length < 3) continue;
                    foreach (string al in aliases)
                    {
                        if (seg == al) return true;
                    }
                }
                break;
            }
            return false;
        }

        // B3 通用产品身份核对：综合核对 Canonical、已知安装规则、精确 exe、同/父子产品目录、以及 Catalog 进程别名+目录段证据。
        // 不硬编码单个包，也不按同名进程全局合并不同目录的独立产品。
        public static bool ResolveExistingProductIdentity(
            string candidateCode,
            string exePath,
            string dirPath,
            string procName,
            List<Found> existingMain,
            out string existingCode,
            out string reason)
        {
            existingCode = "";
            reason = "";

            string normCand = Norm(candidateCode);
            string canCand = normCand.Length > 0 ? Norm(Canonical(candidateCode)) : "";
            if (canCand.Length > 0 && Adapted(canCand) && !string.Equals(canCand, normCand, StringComparison.OrdinalIgnoreCase))
            {
                existingCode = canCand;
                reason = "canonical_catalog";
                return true;
            }

            string normExe = NormalizeProcessPath(exePath);
            string normDir = NormalizeDirKey(dirPath);
            if (normDir.Length == 0 && normExe.Length > 0)
            {
                try { normDir = NormalizeDirKey(Path.GetDirectoryName(normExe) ?? ""); } catch { }
            }
            string effectiveProc = (procName ?? "").Trim();
            if (effectiveProc.Length == 0 && normExe.Length > 0)
            {
                try { effectiveProc = Path.GetFileNameWithoutExtension(normExe); } catch { }
            }

            // 1) 精确安装规则（如 OpenAI Codex / ChatGPT MSIX 目录规则）
            if (normExe.Length > 0)
            {
                string byRule = CodeByInstallRule(normExe);
                if (byRule.Length > 0)
                {
                    existingCode = byRule;
                    reason = "install_rule";
                    return true;
                }
            }

            // 2) 核对当前主列表已有条目：精确同 exe 或 同/父子产品目录
            if (existingMain != null)
            {
                foreach (Found item in existingMain)
                {
                    if (item == null || string.IsNullOrEmpty(item.Code)) continue;
                    string itemCode = Norm(Canonical(item.Code));
                    if (itemCode.Length == 0) itemCode = Norm(item.Code);
                    if (string.Equals(itemCode, normCand, StringComparison.OrdinalIgnoreCase)) continue;

                    string itemExe = NormalizeProcessPath(item.ExePath);
                    if (normExe.Length > 0 && itemExe.Length > 0 &&
                        string.Equals(normExe, itemExe, StringComparison.OrdinalIgnoreCase))
                    {
                        existingCode = itemCode;
                        reason = "same_exe";
                        return true;
                    }

                    string itemDir = NormalizeDirKey(item.InstallPath);
                    if (itemDir.Length == 0 && itemExe.Length > 0)
                    {
                        try { itemDir = NormalizeDirKey(Path.GetDirectoryName(itemExe) ?? ""); } catch { }
                    }
                    if (normDir.Length > 0 && itemDir.Length > 0 && IsSameOrNestedProductDir(normDir, itemDir))
                    {
                        existingCode = itemCode;
                        reason = "same_product_dir";
                        return true;
                    }
                }
            }

            // 3) 核对 Catalog 已知启动器/进程别名 + 路径归属证据（排除 chatgpt/openai 共享歧义名）
            if (effectiveProc.Length > 0)
            {
                string np = Norm(effectiveProc);
                if (np != "chatgpt" && np != "openai")
                {
                    string catCode = CodeOfCatalogProcessOnly(effectiveProc);
                    if (catCode.Length > 0 && !string.Equals(catCode, normCand, StringComparison.OrdinalIgnoreCase))
                    {
                        bool pathEvidence = PathHasCatalogAliasSegment(normExe, catCode) || PathHasCatalogAliasSegment(normDir, catCode);
                        if (pathEvidence)
                        {
                            existingCode = catCode;
                            reason = "catalog_launcher_and_dir";
                            return true;
                        }
                    }
                }
            }

            // 4) 核对已保存的 custom_agents（同 exe 或同/父子产品目录，不按同名进程全局合并不同目录产品）
            foreach (Cfg.CustomAgent ca in Cfg.CustomAgents())
            {
                if (ca == null || string.IsNullOrEmpty(ca.Code)) continue;
                if (string.Equals(ca.Code, normCand, StringComparison.OrdinalIgnoreCase)) continue;
                string caExe = NormalizeProcessPath(ca.ExePath);
                if (normExe.Length > 0 && caExe.Length > 0 &&
                    string.Equals(normExe, caExe, StringComparison.OrdinalIgnoreCase))
                {
                    existingCode = ca.Code;
                    reason = "custom_same_exe";
                    return true;
                }
                string caDir = "";
                if (caExe.Length > 0) { try { caDir = NormalizeDirKey(Path.GetDirectoryName(caExe) ?? ""); } catch { } }
                if (normDir.Length > 0 && caDir.Length > 0 && IsSameOrNestedProductDir(normDir, caDir))
                {
                    existingCode = ca.Code;
                    reason = "custom_same_dir";
                    return true;
                }
            }

            return false;
        }

        // B2 + B3 + P2-5 疑似 AI 确认入库统一入口：自动补找 exe，找不到则拒绝静默存空；找到则委托 TryConfirmPendingWithExe
        public static bool TryConfirmPending(Found fp, out string err)
        {
            err = "";
            if (fp == null || string.IsNullOrEmpty(fp.Code))
            {
                err = "未选中有效的疑似 AI 条目。";
                return false;
            }

            string disp = DisplayName(fp.Code);
            string exe = (fp.ExePath ?? "").Trim();
            if (exe.Length > 0 && !File.Exists(exe)) exe = "";

            if (exe.Length == 0 && !string.IsNullOrEmpty(fp.InstallPath))
                exe = FindPrimaryExeInDir(fp.InstallPath, fp.Code);

            if (exe.Length == 0 && fp.DataPaths != null)
            {
                foreach (string dp in fp.DataPaths)
                {
                    exe = FindPrimaryExeInDir(dp, fp.Code);
                    if (exe.Length > 0) break;
                }
            }

            if (exe.Length == 0 || !File.Exists(exe))
            {
                err = "未找到「" + disp + "」的可执行文件（.exe），不能直接加入看板。请使用主界面「添加一个 AI Agent…」手动选择 .exe。";
                return false;
            }

            return TryConfirmPendingWithExe(fp, exe, out err);
        }

        // P2-5 可测入口：使用用户显式选择（或自动解析）的 exe 确认 pending，统一执行身份核对、冲突拦截与持久化回滚
        public static bool TryConfirmPendingWithExe(Found fp, string chosenExePath, out string err)
        {
            err = "";
            if (fp == null || string.IsNullOrEmpty(fp.Code))
            {
                err = "未选中有效的疑似 AI 条目。";
                return false;
            }

            string disp = DisplayName(fp.Code);
            string exe = (chosenExePath ?? "").Trim().Trim('"');
            if (exe.Length == 0 || !File.Exists(exe) ||
                !string.Equals(Path.GetExtension(exe), ".exe", StringComparison.OrdinalIgnoreCase))
            {
                err = "未选择有效的可执行文件（.exe）。";
                return false;
            }

            string proc = "";
            try { proc = Path.GetFileNameWithoutExtension(exe); } catch { }
            if (proc.Length == 0) proc = (fp.Process ?? "").Trim();
            if (proc.Length == 0) proc = fp.Code;

            // 身份不明确拦截：工具 exe 或共享歧义进程名（ChatGPT/OpenAI 无有效安装规则）禁止直接确认
            if (IsUtilityExeName(proc))
            {
                err = "「" + disp + "」对应的程序身份不明确（" + proc + "），禁止直接确认。请使用主界面「添加一个 AI Agent…」手动选择 .exe。";
                return false;
            }
            string normProc = Norm(proc);
            if ((normProc == "chatgpt" || normProc == "openai") && CodeByInstallRule(exe).Length == 0)
            {
                err = "「" + disp + "」对应的程序身份不明确，无法区分所属产品，禁止直接确认。请使用主界面「添加一个 AI Agent…」手动核对后添加。";
                return false;
            }

            // B3 核对是否已属于现有产品（Catalog / 主列表 / 已保存 custom）
            string exeDir = "";
            try { exeDir = Path.GetDirectoryName(exe) ?? ""; } catch { }
            List<Found> cachedMain = ScanCached();
            string existingCode;
            string conflictReason;
            if (ResolveExistingProductIdentity(fp.Code, exe, exeDir, proc, cachedMain, out existingCode, out conflictReason))
            {
                err = "已存在「" + DisplayName(existingCode) + "」（" + existingCode + "），无需重复加入。";
                return false;
            }
            if (!string.IsNullOrEmpty(fp.InstallPath) &&
                !string.Equals(NormalizeDirKey(fp.InstallPath), NormalizeDirKey(exeDir), StringComparison.OrdinalIgnoreCase) &&
                ResolveExistingProductIdentity(fp.Code, exe, fp.InstallPath, proc, cachedMain, out existingCode, out conflictReason))
            {
                err = "已存在「" + DisplayName(existingCode) + "」（" + existingCode + "），无需重复加入。";
                return false;
            }

            string saveErr;
            if (!Cfg.TrySaveCustomAgentAndUnhide(fp.Code, disp, exe, proc, out saveErr))
            {
                err = saveErr;
                return false;
            }

            fp.ExePath = exe;
            fp.Process = proc;
            return true;
        }

        static void AddDataPath(Found f, string path)
        {
            if (f == null || string.IsNullOrEmpty(path)) return;
            foreach (string p in f.DataPaths)
                if (string.Equals(p, path, StringComparison.OrdinalIgnoreCase)) return;
            f.DataPaths.Add(path);
        }

        static List<Found> ScanCore()
        {
            List<Found> list = new List<Found>();
            Dictionary<string, Found> byCode = new Dictionary<string, Found>(StringComparer.OrdinalIgnoreCase);

            // 读取用户自定义 AI（优先级：Catalog > custom_agents > 自动发现）
            List<Cfg.CustomAgent> customs = Cfg.CustomAgents();
            Dictionary<string, Cfg.CustomAgent> customByCode = new Dictionary<string, Cfg.CustomAgent>(StringComparer.OrdinalIgnoreCase);
            foreach (Cfg.CustomAgent ca in customs)
            {
                if (Adapted(ca.Code)) continue; // Catalog 优先于 custom_agents
                customByCode[ca.Code] = ca;
                Remember(ca.Code, ca.Display);
            }

            Process[] procs;
            try { procs = Process.GetProcesses(); }
            catch { procs = new Process[0]; }

            try
            {
            foreach (Process p in procs)
            {
                string pname = "";
                try { pname = p.ProcessName; } catch { continue; }
                if (pname.Length == 0) continue;

                // 先按进程名粗判，避免对每个进程都读 MainModule（几十个 DoubaoWork 子进程会拖慢扫描）
                string nameCode = CodeOfProcess(pname);
                if (nameCode.Length == 0) continue;
                string ppath = "";
                string code;
                if (nameCode == "chatgpt" || nameCode == "codex")
                {
                    code = ResolveLiveProcessCode(p, pname, out ppath);
                }
                else
                {
                    Found known;
                    if (!byCode.TryGetValue(nameCode, out known) || known.ExePath.Length == 0) ppath = TryProcessPath(p);
                    code = CodeOfProcessPath(pname, ppath);
                }
                if (code.Length == 0) continue;

                Found f;
                if (!byCode.TryGetValue(code, out f))
                {
                    f = new Found();
                    f.Code = code;
                    f.Source = Adapted(code) ? "catalog" : "custom";
                    byCode[code] = f;
                    list.Add(f);
                }
                f.Running = true;
                if (f.Process.Length == 0) f.Process = pname;
                if (f.ExePath.Length == 0) f.ExePath = ppath;
                Cfg.CustomAgent caMatch;
                if (f.ExePath.Length == 0 && customByCode.TryGetValue(code, out caMatch) && caMatch.ExePath.Length > 0)
                    f.ExePath = caMatch.ExePath;
            }

            foreach (Found f in list)
            {
                if (f.ExePath.Length > 0)
                {
                    try { f.InstallPath = Path.GetDirectoryName(f.ExePath); }
                    catch { }
                }
                if (f.InstallPath.Length == 0) f.InstallPath = GuessInstall(f.Code);
                f.Installed = f.InstallPath.Length > 0;
            }

            // 装了但没开着的也要列出来：先看注册表（Copilot 这种），再看目录和 MSIX
            List<string[]> regs = ReadInstalled();
            // 仅当 codex 与 chatgpt 均已运行才跳过 OpenAI MSIX 包仓库（去掉只看 codex 的短路，防止漏扫 ChatGPT-Desktop）
            Dictionary<string, string> appx = (byCode.ContainsKey("codex") && byCode.ContainsKey("chatgpt"))
                ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                : ReadAppxInstalled();
            foreach (string code in Known())
            {
                if (byCode.ContainsKey(code)) continue;

                string dir = "";
                string exe = "";
                foreach (string[] row in Catalog)
                {
                    if (Norm(row[0]) != Norm(code)) continue;
                    string[] aliases = row[2].Split(';');
                    foreach (string[] reg in regs)
                    {
                        if (!NameMatchReg(reg[0], aliases)) continue;
                        ResolveInstallPathAndExe(reg[1], reg[2], out dir, out exe);
                        if (dir.Length > 0 || exe.Length > 0) break;
                    }
                    break;
                }
                if (dir.Length == 0) dir = GuessInstall(code);
                string appxDir;
                bool appxFound = appx.TryGetValue(code, out appxDir);
                if (dir.Length == 0 && appxFound) dir = appxDir;
                if (dir.Length == 0 && !appxFound) continue;
                Found f2 = new Found();
                f2.Code = code;
                f2.Running = false;
                f2.Installed = true;
                f2.InstallPath = dir;
                f2.ExePath = exe;
                f2.Source = "catalog";
                byCode[code] = f2;
                list.Add(f2);
            }

            // 未运行的用户自定义 AI：跨重启持久化保留在主看板（优先级高于自动发现）
            foreach (Cfg.CustomAgent ca in customs)
            {
                if (byCode.ContainsKey(ca.Code)) continue;
                string cdir = "";
                if (ca.ExePath.Length > 0)
                {
                    try
                    {
                        if (File.Exists(ca.ExePath)) cdir = Path.GetDirectoryName(ca.ExePath);
                        else if (Directory.Exists(ca.ExePath)) cdir = ca.ExePath;
                    }
                    catch { }
                }
                Found fc = new Found();
                fc.Code = ca.Code;
                fc.Process = ca.ProcessName;
                fc.ExePath = ca.ExePath;
                fc.Running = false;
                fc.Installed = (ca.ExePath.Length > 0 && File.Exists(ca.ExePath)) || cdir.Length > 0;
                fc.InstallPath = cdir;
                fc.Source = "custom";
                byCode[ca.Code] = fc;
                list.Add(fc);
            }

            // 名单外的新 agent：从注册表发现高置信项（带 DisplayIcon 兜底）
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Found f in list) seen.Add(Norm(f.Code));

            foreach (string[] reg in regs)
            {
                string display = CleanName(reg[0]);
                if (!LooksLikeAi(display)) continue;
                string code = Norm(display);
                if (code.Length == 0 || seen.Contains(code)) continue;
                // 已经在已知名单里的，别重复
                bool known = false;
                foreach (string k in Known()) if (Norm(k) == code) { known = true; break; }
                if (known) continue;
                if (IsDuplicateCode(code, seen)) continue;

                string regDir;
                string regExe;
                ResolveInstallPathAndExe(reg[1], reg[2], out regDir, out regExe);

                Found f3 = new Found();
                f3.Code = code;
                f3.Running = false;
                f3.Installed = true;
                f3.InstallPath = regDir;
                f3.ExePath = regExe;
                f3.AutoDiscovered = true;
                f3.Source = "registry";
                lock (discoveredLock) discovered[code] = display;
                byCode[code] = f3;
                list.Add(f3);
                seen.Add(code);
            }

            // 名单外正在运行的可见窗口进程：若已在注册表发现列表中，原地合并 Running=true + Process/ExePath，不再直接跳过
            try
            {
                foreach (Process p in procs)
                {
                    string pn = "";
                    IntPtr mw = IntPtr.Zero;
                    try { pn = p.ProcessName; mw = p.MainWindowHandle; } catch { continue; }
                    if (mw == IntPtr.Zero) continue;
                    string cleaned = CleanName(pn);
                    if (cleaned.Length < 2 || !LooksLikeAi(cleaned)) continue;
                    string code = Norm(cleaned);
                    if (code.Length == 0) continue;

                    string procExe = TryProcessPath(p);

                    // 先查是否命中已有非 Catalog 条目（按 code、stem 或 ExePath 合并运行态）
                    Found existing = null;
                    if (byCode.TryGetValue(code, out existing))
                    {
                        if (!Adapted(existing.Code))
                        {
                            existing.Running = true;
                            if (existing.Process.Length == 0) existing.Process = pn;
                            if (existing.ExePath.Length == 0 && procExe.Length > 0) existing.ExePath = procExe;
                            if (existing.InstallPath.Length == 0 && existing.ExePath.Length > 0)
                            {
                                try { existing.InstallPath = Path.GetDirectoryName(existing.ExePath); } catch { }
                            }
                        }
                        continue;
                    }

                    // 按 ExePath 或词干匹配已从注册表扫到的非 Catalog 条目
                    string stem = StripTrivialSuffix(code);
                    foreach (Found item in list)
                    {
                        if (Adapted(item.Code)) continue;
                        bool pathHit = procExe.Length > 0 && item.ExePath.Length > 0 &&
                            string.Equals(procExe, item.ExePath, StringComparison.OrdinalIgnoreCase);
                        bool stemHit = stem.Length >= 4 &&
                            string.Equals(StripTrivialSuffix(item.Code), stem, StringComparison.OrdinalIgnoreCase);
                        if (pathHit || stemHit) { existing = item; break; }
                    }
                    if (existing != null)
                    {
                        existing.Running = true;
                        if (existing.Process.Length == 0) existing.Process = pn;
                        if (existing.ExePath.Length == 0 && procExe.Length > 0) existing.ExePath = procExe;
                        if (existing.InstallPath.Length == 0 && existing.ExePath.Length > 0)
                        {
                            try { existing.InstallPath = Path.GetDirectoryName(existing.ExePath); } catch { }
                        }
                        continue;
                    }

                    bool known = false;
                    foreach (string k in Known()) if (Norm(k) == code) { known = true; break; }
                    if (known) continue;
                    if (IsDuplicateCode(code, seen)) continue;

                    Found f4 = new Found();
                    f4.Code = code;
                    f4.Process = pn;
                    f4.Running = true;
                    f4.Installed = true;
                    f4.ExePath = procExe;
                    if (procExe.Length > 0)
                    {
                        try { f4.InstallPath = Path.GetDirectoryName(procExe); } catch { }
                    }
                    f4.AutoDiscovered = true;
                    f4.Source = "process";
                    lock (discoveredLock) discovered[code] = cleaned;
                    byCode[code] = f4;
                    list.Add(f4);
                    seen.Add(code);
                }
            }
            catch { }

            // 一级目录模糊扫描 + 非 OpenAI 商店包扫描：
            // 1) 命中已在主列表的 AI -> 追加到其 DataPaths（不重复建卡）
            // 2) 未命中主列表的疑似项 -> 仅进入「疑似 AI（待你确认）」队列，不直接污染主看板
            List<Found> pending = new List<Found>();
            HashSet<string> pendingSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            list = MergeByCanonical(list);
            byCode.Clear();
            seen.Clear();
            foreach (Found item in list)
            {
                string ck = Norm(Canonical(item.Code));
                if (ck.Length > 0) { byCode[ck] = item; seen.Add(ck); }
                seen.Add(Norm(item.Code));
            }

            ScanFuzzyDirectories(list, byCode, seen, pending, pendingSeen);
            ReadOtherAppxPending(list, byCode, seen, pending, pendingSeen);
            lock (CacheLock) { cachedPending = pending; }

            return list;
            }
            finally { DisposeProcesses(procs); }
        }

        static void ScanFuzzyDirectories(
            List<Found> mainList,
            Dictionary<string, Found> byCode,
            HashSet<string> seen,
            List<Found> pending,
            HashSet<string> pendingSeen)
        {
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string localPrograms = string.IsNullOrEmpty(localAppData) ? "" : Path.Combine(localAppData, "Programs");
            string progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string progFiles86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

            // (rootPath, dotOnly, isInstallRoot)
            string[] roots = new string[] { userProfile, appData, localAppData, localPrograms, progFiles, progFiles86 };
            bool[] dotOnly = new bool[] { true, false, false, false, false, false };
            bool[] isInstallRoot = new bool[] { false, false, false, true, true, true };

            for (int r = 0; r < roots.Length; r++)
            {
                string root = roots[r];
                if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                string[] subdirs;
                try { subdirs = Directory.GetDirectories(root); }
                catch { continue; }

                foreach (string fullDir in subdirs)
                {
                    string dirName = "";
                    try { dirName = Path.GetFileName(fullDir); } catch { continue; }
                    if (string.IsNullOrEmpty(dirName)) continue;
                    if (dotOnly[r] && !dirName.StartsWith(".", StringComparison.Ordinal)) continue;

                    string cleanDir = dirName.TrimStart('.');
                    if (cleanDir.Length < 2) continue;
                    // 跳过系统/开始菜单/缓存通用目录
                    string lowDir = cleanDir.ToLowerInvariant();
                    if (lowDir == "microsoft" || lowDir == "windows" || lowDir == "start menu" ||
                        lowDir == "package cache" || lowDir == "packages" || lowDir == "temp" ||
                        lowDir == "cache" || lowDir == "common files") continue;

                    // 先检查是否对应主列表里已存在的 AI（挂到 DataPaths，不重复建卡）
                    string can = Canonical(cleanDir);
                    string normClean = Norm(cleanDir);
                    Found owner = null;
                    if (can.Length > 0 && byCode.TryGetValue(can, out owner))
                    {
                        AddDataPath(owner, fullDir);
                        continue;
                    }
                    if (normClean.Length > 0 && byCode.TryGetValue(normClean, out owner))
                    {
                        AddDataPath(owner, fullDir);
                        continue;
                    }
                    // 对带连字符的目录（如 .trae-cn / .deepseek-harness）去掉连字符再对照一次
                    string noDash = Norm(cleanDir.Replace("-", "").Replace("_", ""));
                    string canNoDash = Canonical(noDash);
                    if (canNoDash.Length > 0 && byCode.TryGetValue(canNoDash, out owner))
                    {
                        AddDataPath(owner, fullDir);
                        continue;
                    }
                    if (noDash.Length > 0 && byCode.TryGetValue(noDash, out owner))
                    {
                        AddDataPath(owner, fullDir);
                        continue;
                    }

                    // 未在主列表 -> 只有高置信 AI 词才进入「疑似 AI（待你确认）」
                    if (!LooksLikeAi(cleanDir)) continue;
                    string pcode = noDash.Length > 0 ? noDash : normClean;
                    if (pcode.Length == 0) continue;
                    if (IsDuplicateCode(pcode, seen)) continue;
                    if (IsDuplicateCode(pcode, pendingSeen)) continue;

                    Found fp = new Found();
                    fp.Code = pcode;
                    fp.Running = false;
                    fp.Installed = true;
                    fp.AutoDiscovered = true;
                    fp.PendingConfirm = true;
                    fp.Source = "fuzzy_dir";
                    if (isInstallRoot[r]) fp.InstallPath = fullDir;
                    else AddDataPath(fp, fullDir);
                    string fExe = FindPrimaryExeInDir(fullDir, cleanDir);
                    if (fExe.Length > 0)
                    {
                        fp.ExePath = fExe;
                        try
                        {
                            fp.Process = Path.GetFileNameWithoutExtension(fExe);
                            if (fp.InstallPath.Length == 0) fp.InstallPath = Path.GetDirectoryName(fExe);
                        }
                        catch { }
                    }
                    string existingCode;
                    string conflictReason;
                    if (ResolveExistingProductIdentity(pcode, fp.ExePath, fullDir, fp.Process, mainList, out existingCode, out conflictReason))
                    {
                        Found existingOwner;
                        if (byCode.TryGetValue(existingCode, out existingOwner)) AddDataPath(existingOwner, fullDir);
                        continue;
                    }
                    lock (discoveredLock)
                    {
                        if (!discovered.ContainsKey(pcode)) discovered[pcode] = cleanDir;
                    }
                    pending.Add(fp);
                    pendingSeen.Add(pcode);
                }
            }
        }

        static void ReadOtherAppxPending(List<Found> mainList, Dictionary<string, Found> byCode, HashSet<string> seen, List<Found> pending, HashSet<string> pendingSeen)
        {
            string sub = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(sub))
                {
                    if (k == null) return;
                    foreach (string name in k.GetSubKeyNames())
                    {
                        string officialCode;
                        if (IsOfficialOpenAiPackageFullName(name, out officialCode)) continue;
                        string low = name.ToLowerInvariant();
                        if (low.StartsWith("microsoft.", StringComparison.Ordinal) ||
                            low.StartsWith("windows.", StringComparison.Ordinal) ||
                            low.StartsWith("nvidia", StringComparison.Ordinal) ||
                            low.StartsWith("intel", StringComparison.Ordinal) ||
                            low.StartsWith("realtek", StringComparison.Ordinal) ||
                            low.StartsWith("adobe", StringComparison.Ordinal)) continue;

                        int us = name.IndexOf('_');
                        string family = us > 0 ? name.Substring(0, us) : name;
                        int dot = family.LastIndexOf('.');
                        string shortName = (dot >= 0 && dot + 1 < family.Length) ? family.Substring(dot + 1) : family;
                        if (!LooksLikeAi(shortName) && !LooksLikeAi(family)) continue;

                        string pcode = Norm(shortName);
                        if (pcode.Length == 0 || IsDuplicateCode(pcode, seen) || IsDuplicateCode(pcode, pendingSeen)) continue;

                        string dir = "";
                        try
                        {
                            using (RegistryKey one = k.OpenSubKey(name))
                            {
                                if (one != null)
                                {
                                    object v = one.GetValue("PackageRootFolder");
                                    if (v != null) dir = v.ToString();
                                }
                            }
                        }
                        catch { }

                        Found fp = new Found();
                        fp.Code = pcode;
                        fp.Running = false;
                        fp.Installed = true;
                        fp.InstallPath = dir;
                        fp.AutoDiscovered = true;
                        fp.PendingConfirm = true;
                        fp.Source = "appx_pending";
                        if (dir.Length > 0)
                        {
                            string aExe = FindPrimaryExeInDir(dir, shortName);
                            if (aExe.Length > 0)
                            {
                                fp.ExePath = aExe;
                                try { fp.Process = Path.GetFileNameWithoutExtension(aExe); } catch { }
                            }
                        }
                        string existingCode;
                        string conflictReason;
                        if (ResolveExistingProductIdentity(pcode, fp.ExePath, dir, fp.Process, mainList, out existingCode, out conflictReason))
                        {
                            Found existingOwner;
                            if (dir.Length > 0 && byCode.TryGetValue(existingCode, out existingOwner)) AddDataPath(existingOwner, dir);
                            continue;
                        }
                        lock (discoveredLock)
                        {
                            if (!discovered.ContainsKey(pcode)) discovered[pcode] = shortName;
                        }
                        pending.Add(fp);
                        pendingSeen.Add(pcode);
                    }
                }
            }
            catch { }
        }

        static string GuessInstall(string code)
        {
            foreach (string[] row in Catalog)
            {
                if (Norm(row[0]) != Norm(code)) continue;
                foreach (string alias in row[2].Split(';'))
                {
                    string dir = SearchInstalled(alias);
                    if (dir.Length > 0) return dir;
                }
            }
            return "";
        }

        static bool SameName(string a, string b) { return Norm(a) == Norm(b); }

        // 注册表里的显示名匹配：包含即算（"Microsoft Copilot" 里有 "Copilot"），两字中文（如「文心」）放行
        static bool NameMatchReg(string display, string[] aliases)
        {
            string d = Norm(display);
            if (d.Length == 0) return false;
            foreach (string a in aliases)
            {
                string k = Norm(a);
                if (k.Length < MinKeywordLen(k)) continue;
                if (d == k) return true;
                // 短名字（Zed、Kimi、文心 这种）只认精确或开头，防止误匹配
                if (k.Length <= 5) { if (d.StartsWith(k, StringComparison.OrdinalIgnoreCase)) return true; continue; }
                if (d.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        // 真去找：目录名对得上、而且里面确实有 exe，才算「装了」
        static string SearchInstalled(string name)
        {
            string[] keys = new string[] { name, name.Replace(" ", ""), name + " CN", name.Replace(" ", "") + "CN" };
            List<string> roots = new List<string>();
            string[] special = new string[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
            };
            foreach (string s in special) if (!string.IsNullOrEmpty(s) && Directory.Exists(s)) roots.Add(s);
            try
            {
                foreach (DriveInfo d in DriveInfo.GetDrives())
                {
                    if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
                    roots.Add(d.RootDirectory.FullName);
                }
            }
            catch { }

            foreach (string root in roots)
            {
                foreach (string key in keys)
                {
                    try
                    {
                        foreach (string dir in Directory.GetDirectories(root, "*", SearchOption.TopDirectoryOnly))
                        {
                            if (!SameName(Path.GetFileName(dir), key)) continue;
                            if (HasExe(dir)) return dir;
                        }
                    }
                    catch { }
                }
                try
                {
                    string programs = Path.Combine(root, "Programs");
                    if (Directory.Exists(programs))
                    {
                        foreach (string key in keys)
                        {
                            foreach (string dir in Directory.GetDirectories(programs, "*", SearchOption.TopDirectoryOnly))
                            {
                                if (!SameName(Path.GetFileName(dir), key)) continue;
                                if (HasExe(dir)) return dir;
                            }
                        }
                    }
                }
                catch { }
            }
            return "";
        }

        static bool HasExe(string dir)
        {
            try
            {
                foreach (string f in Directory.GetFiles(dir, "*.exe", SearchOption.TopDirectoryOnly)) return true;
                foreach (string sub in Directory.GetDirectories(dir))
                {
                    try
                    {
                        foreach (string f in Directory.GetFiles(sub, "*.exe", SearchOption.TopDirectoryOnly)) return true;
                    }
                    catch { }
                }
            }
            catch { }
            return false;
        }
    }

    // ---------------- 一张条 ----------------

    // 产物路径的存在状态：0 字节文件不算交付，读失败也不当成“没有”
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

        // 只有带严父抬头、且不是用户自己写的 index.md，才允许程序维护（Codex 007 P0-A）
        public static bool IsOwnIndexText(string text)
        {
            if (text == null) return false;
            string t = text.TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
            // 048 F8：首行必须整行等于抬头，不能 StartsWith（# 严父工作区-backup 不是我们的）
            int nl = t.IndexOfAny(new char[] { '\r', '\n' });
            string firstLine = (nl >= 0 ? t.Substring(0, nl) : t).TrimEnd();   // 048 N8：尾随空格不该把自家工作区锁死
            return string.Equals(firstLine, "# 严父工作区", StringComparison.Ordinal);
        }

        public static bool IsWorkspace(string path)
        {
            if (!Fs.DirExists(path)) return false;
            string idx = Path.Combine(path, IndexName);
            if (!Fs.FileExists(idx)) return false;
            bool readFailed;
            string idxText = Fs.ReadOr(idx, "", out readFailed);
            if (readFailed) return true;   // 048 F4：读不到（占用/权限）≠ 不是严父的工作区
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
            // 090 P3-1（Grok 20261226 AUD-01）：这条路径绕过 Fs.Write 自己写盘 → 也要登记自写标记，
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
                        // 090 P3-1：受限环境（沙箱/网络盘/非 NTFS）File.Replace 可能失败 → 先把旧文件挪成 backup，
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

            // 老版本留下的边车也补一次隐藏，升级后不用重建任务（DeepSeek 116 的 P4）
            string statusFile = Path.Combine(taskPath, UserStatusName);
            if (File.Exists(statusFile)) Fs.MarkHidden(statusFile);
            string claimFile = Path.Combine(taskPath, ClaimTimeName);
            if (File.Exists(claimFile)) Fs.MarkHidden(claimFile);
        }

        // 必要文件写不进去就明确失败并带上路径，不要让上层显示“建好了”（Codex 007 P1-D）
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
        // 以前这里用 Fs.DirExists 提前返回，把“读不到”吞成“没有”，单会静默消失（MiniMax V48.5.12 P3）。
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
            // 旧结构的“根目录任务”不能归档：那会把整个工作区搬进 _归档（Codex 007 P0-B）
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
        // V38e 计划挪到 %APPDATA%\DRAF\status\ 并做一次迁移，到时“AI 改不到”才在构造上成立。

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

        // 用户确认只可能是这两种；文件里出现别的值一律不认（外部复评 127 的 P1）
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
        // 同长度改写在同一时间戳粒度内也能认出来；旧版只有前两段，仍兼容（外部复评 127 的 P3）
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
                    // 一个任务的坏回执不能拖垮整轮：这一格记空，其它任务照常显示（V48.5.11 P1）。
                    // 目录读不到但没抛异常时，Scan 的 incomplete 也要标出来（V48.5.13 P3）。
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
                    // 异常单也算“有活”，侧栏角标和气泡不能当没看见（外部复评 127 的 P3）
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
                    seenOut, dupOut, seenIn, dupIn, false, ref incomplete);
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
                        // 失效时“产物位置”显示失效那条，不能显示好路径（外部复评 127 的 P2）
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
            // 否则 ACL/占用恢复后 24h「疑卡」计时会被重置（Antigravity V48.5.13 P3-1）。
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
                    // 文件名不合规也要显示，不能整行静默消失（外部复评 127 的 P1）
                    id = Path.GetFileNameWithoutExtension(file).Trim();
                    if (id.Length == 0) id = "未命名";
                    string stamp = "";
                    try { stamp = File.GetLastWriteTimeUtc(file).Ticks.ToString(); } catch { }
                    Program.LogOncePerStamp("文件名不合规|" + file, stamp,
                        "文件名不合规，已按异常显示：" + file);
                }

                // 回执放错到 inbox 也认：先看文件名后缀，再看内容特征（外部复评 127 的 P1）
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
                // 让撞号逻辑把冲突显示出来，绝不静默删掉一张真实派单（Codex 复核 2026-12-17）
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
                // 不能只看 GetAttributes/Length，否则“地址读不到”是死分支（工单 138 问题 2）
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
            // 以前会顺着 Parallel.For 把整轮扫描打成失败、看板一张单都不显示（V48.5.11 P1）。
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
        // 普通项目里恰好有 产出\ 的目录，扫描可以显示，但绝不落盘（Codex 007 P1-C）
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

        static string Cell(string s)
        {
            if (s == null) return "";
            return s.Replace("\r", " ").Replace("\n", " ").Replace("|", "\\|").Trim();
        }

        // 空字段统一显示 —，避免“没有”和“没读到”在表格里分不清
        public static string CellOr(string s)
        {
            string v = Cell(s);
            return v.Length > 0 ? v : "—";
        }

        // 扫盘日志：同一路径同一异常每分钟只写一条，持久故障不刷屏（DeepSeek 118 的 P6）
        static void LogScan(string what, string path, Exception ex)
        {
            Program.LogEvery(what + "|" + path + "|" + ex.Message, what + "：" + path + " · " + ex.Message, 60);
        }

        // 接单人一列：没写 → —；接单人是从格子代号兜底来的、名单里又没这个代号 → 代号（未识别）。
        // 只动显示，不改任何判定（DeepSeek 117 的 P3-2）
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

        // 滚轮/滚动条直接走消息，不依赖 MouseWheel 事件（DeepSeek 122 的 P3-1）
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
                // 这里直接赋新值即可，不要再手动释放一次（V48.5.8，MiniMax 复核 P3-1）。
                // setter 异常时新对象可能还没被接管，按引用判断后释放，避免漏 GDI（Gemini 网页复核 P4）。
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
                        // 跟 MainForm.ShowMenu 一样排到下一拍再释放（Gemini 网页复核 P2）。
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
