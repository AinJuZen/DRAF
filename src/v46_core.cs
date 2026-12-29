// 严父 DRAF · 基础层（DPI / 主题 / 提示音 / 品牌图标 / 文件系统）
// 多文件编译为单 exe，零外部依赖，.NET Framework 4，WinForms。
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
        // 统一版本号来源，避免出现多套不一致的版本串。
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
        // 失败只影响观感，不记日志。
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
        // BOM 另行处理，避免把 U+FEFF 带进正文。
        // 逐行独立判定：一行坏字节只影响那一行，不会把整份文件带偏。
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
        // 盘根判断用于区分“目录被删”和“盘暂时不可达”。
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
        // 这类路径不挂实时监听，统一走轮询。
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
        // 禁止对旧版根目录任务执行整目录搬移，避免误搬整个工作区。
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

        // Windows SDK shellapi.h 在 !_WIN64 下使用 pshpack1.h：x86 原生 SHFILEOPSTRUCTW 为 1 字节对齐
        // （Size=30，fAnyOperationsAborted 偏移 18），此处必须显式指定 Pack=1。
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

}
