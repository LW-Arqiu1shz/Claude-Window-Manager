// 小克窗口管理器 (Claude Window Manager)
// 1. 接管 Alt+Tab：已经贴靠成组的窗口只显示成一个「组」，不再重复显示组里的单个窗口。
// 2. 标题栏右键：不再弹出系统菜单，只显示「置顶 / 取消置顶」。按住 Shift 右键可打开原来的菜单。
// 用 .NET Framework 自带的 csc 编译（C# 5），不需要安装任何东西，见 打包方法.bat。

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("Claude Window Manager")]
[assembly: System.Reflection.AssemblyCompany("Claude & Arqiu-owo")]
[assembly: System.Reflection.AssemblyCopyright("Claude & Arqiu-owo")]
[assembly: System.Reflection.AssemblyProduct("Claude Window Manager")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.0.0")]

namespace ClaudeWindowManager
{
    static class Program
    {
        public const string Version = "1.0.0";
        public const string AppName = "小克窗口管理器";

        [STAThread]
        static void Main(string[] args)
        {
            string makeIcon = null, dump = null;
            bool acceptInjected = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--make-icon" && i + 1 < args.Length) makeIcon = args[++i];
                else if (args[i] == "--dump" && i + 1 < args.Length) dump = args[++i];
                else if (args[i] == "--accept-injected") acceptInjected = true;
            }

            try { Native.SetProcessDpiAwarenessContext(new IntPtr(-4)); }
            catch { try { Native.SetProcessDPIAware(); } catch { } }

            if (makeIcon != null) { Logo.WriteIco(makeIcon); return; }
            if (dump != null) { WindowScanner.Dump(dump); return; }

            bool created;
            using (var mutex = new Mutex(true, "ClaudeWindowManager_SingleInstance", out created))
            {
                if (!created)
                {
                    MessageBox.Show("小克窗口管理器已经在运行啦，看看任务栏右下角的托盘～", AppName);
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += (s, e) => Util.Log("UI 线程异常: " + e.Exception);
                Application.Run(new TrayApp(acceptInjected));
            }
        }
    }

    // ------------------------------------------------------------------ Win32
    static class Native
    {
        public const int WM_KEYDOWN = 0x100, WM_KEYUP = 0x101, WM_SYSKEYDOWN = 0x104, WM_SYSKEYUP = 0x105;
        public const int WM_RBUTTONDOWN = 0x204, WM_RBUTTONUP = 0x205;
        public const uint LLKHF_INJECTED = 0x10, LLKHF_ALTDOWN = 0x20, LLMHF_INJECTED = 1;
        public const int VK_TAB = 9, VK_RETURN = 0xD, VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12, VK_ESCAPE = 0x1B,
            VK_LEFT = 0x25, VK_UP = 0x26, VK_RIGHT = 0x27, VK_DOWN = 0x28, VK_LWIN = 0x5B, VK_RWIN = 0x5C, VK_LMENU = 0xA4, VK_RMENU = 0xA5;
        public const int GWL_EXSTYLE = -20;
        public const long WS_EX_TOPMOST = 0x8, WS_EX_TOOLWINDOW = 0x80, WS_EX_APPWINDOW = 0x40000, WS_EX_NOACTIVATE = 0x8000000;
        public const uint GA_ROOT = 2, GA_ROOTOWNER = 3, GW_OWNER = 4;
        public const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40, SWP_ASYNCWINDOWPOS = 0x4000;
        public static readonly IntPtr HWND_TOP = IntPtr.Zero, HWND_TOPMOST = new IntPtr(-1), HWND_NOTOPMOST = new IntPtr(-2);
        public const int HTTRANSPARENT = -1, HTCAPTION = 2;

        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom;
            public Rectangle ToRectangle() { return Rectangle.FromLTRB(Left, Top, Right, Bottom); } }
        [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int cx, cy; }
        [StructLayout(LayoutKind.Sequential)] public struct KBDLLHOOKSTRUCT { public uint vkCode, scanCode, flags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)] public struct MSLLHOOKSTRUCT { public POINT pt; public uint mouseData, flags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }
        [StructLayout(LayoutKind.Sequential)] public struct DWM_THUMBNAIL_PROPERTIES {
            public int dwFlags; public RECT rcDestination; public RECT rcSource; public byte opacity; public bool fVisible; public bool fSourceClientAreaOnly; }
        [StructLayout(LayoutKind.Sequential)] public struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)] public struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Explicit)] public struct INPUTUNION { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
        [StructLayout(LayoutKind.Sequential)] public struct INPUT { public uint type; public INPUTUNION u; }

        public delegate IntPtr LowLevelProc(int nCode, IntPtr wParam, IntPtr lParam);
        public delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);
        public delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);

        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SetWindowsHookEx(int id, LowLevelProc fn, IntPtr hMod, uint thread);
        [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h, int n, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc fn, uint pid, uint tid, uint flags);
        [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string name);
        [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr l);
        [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr parent, EnumWindowsProc cb, IntPtr l);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll")] public static extern int GetWindowTextLength(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int idx);
        [DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")] public static extern IntPtr GetClassLongPtr(IntPtr h, int idx);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint flags);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] public static extern IntPtr GetLastActivePopup(IntPtr h);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr h);
        [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h, int cmd);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint a, uint b, bool attach);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] public static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern uint SendInput(uint n, INPUT[] inputs, int size);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(POINT p, uint flags);
        [DllImport("user32.dll")] public static extern bool GetMonitorInfo(IntPtr mon, ref MONITORINFO mi);
        [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(IntPtr mon, int type, out uint x, out uint y);
        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")] public static extern IntPtr CreatePopupMenu();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool AppendMenu(IntPtr menu, uint flags, UIntPtr id, string text);
        [DllImport("user32.dll")] public static extern int TrackPopupMenuEx(IntPtr menu, uint flags, int x, int y, IntPtr hwnd, IntPtr tpm);
        [DllImport("user32.dll")] public static extern bool DestroyMenu(IntPtr menu);

        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT r, int size);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int v, int size);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);
        [DllImport("dwmapi.dll")] public static extern int DwmRegisterThumbnail(IntPtr dest, IntPtr src, out IntPtr thumb);
        [DllImport("dwmapi.dll")] public static extern int DwmUnregisterThumbnail(IntPtr thumb);
        [DllImport("dwmapi.dll")] public static extern int DwmUpdateThumbnailProperties(IntPtr thumb, ref DWM_THUMBNAIL_PROPERTIES p);

        [DllImport("kernel32.dll")] public static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder sb, ref int size);
    }

    // ------------------------------------------------------------------ 小工具
    static class Util
    {
        static readonly string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "错误日志.txt");

        public static void Log(string s)
        {
            try { File.AppendAllText(logPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss  ") + s + "\r\n", Encoding.UTF8); } catch { }
        }

        public static bool KeyDown(int vk) { return (Native.GetAsyncKeyState(vk) & 0x8000) != 0; }

        public static string ClassName(IntPtr h)
        {
            var sb = new StringBuilder(256); Native.GetClassName(h, sb, 256); return sb.ToString();
        }

        public static string Title(IntPtr h)
        {
            int n = Native.GetWindowTextLength(h);
            if (n <= 0) return "";
            var sb = new StringBuilder(n + 2); Native.GetWindowText(h, sb, n + 2); return sb.ToString();
        }

        public static long ExStyle(IntPtr h) { return Native.GetWindowLongPtr(h, Native.GWL_EXSTYLE).ToInt64(); }

        public static bool IsTopmost(IntPtr h) { return (ExStyle(h) & Native.WS_EX_TOPMOST) != 0; }

        public static Rectangle WorkArea(IntPtr mon)
        {
            var mi = new Native.MONITORINFO(); mi.cbSize = Marshal.SizeOf(typeof(Native.MONITORINFO));
            Native.GetMonitorInfo(mon, ref mi); return mi.rcWork.ToRectangle();
        }

        public static float DpiScale(IntPtr mon)
        {
            try { uint x, y; if (Native.GetDpiForMonitor(mon, 0, out x, out y) == 0 && x > 0) return x / 96f; } catch { }
            return 1f;
        }

        public static string ProcessPath(IntPtr hwnd)
        {
            uint pid; Native.GetWindowThreadProcessId(hwnd, out pid);
            // UWP 应用的外框属于 ApplicationFrameHost，真正的程序在 CoreWindow 子窗口里
            if (ClassName(hwnd) == "ApplicationFrameWindow")
            {
                uint inner = 0;
                Native.EnumChildWindows(hwnd, (c, l) =>
                {
                    if (ClassName(c) == "Windows.UI.Core.CoreWindow") { Native.GetWindowThreadProcessId(c, out inner); return false; }
                    return true;
                }, IntPtr.Zero);
                if (inner != 0) pid = inner;
            }
            IntPtr hp = Native.OpenProcess(0x1000, false, pid);
            if (hp == IntPtr.Zero) return null;
            try
            {
                var sb = new StringBuilder(1024); int size = sb.Capacity;
                return Native.QueryFullProcessImageName(hp, 0, sb, ref size) ? sb.ToString() : null;
            }
            finally { Native.CloseHandle(hp); }
        }

        public static string AppName(IntPtr hwnd, string fallback)
        {
            try
            {
                string p = ProcessPath(hwnd);
                if (p != null)
                {
                    string d = FileVersionInfo.GetVersionInfo(p).FileDescription;
                    if (!string.IsNullOrEmpty(d) && d.Trim().Length > 0) return d.Trim();
                }
            }
            catch { }
            return fallback;
        }

        public static Bitmap WindowIcon(IntPtr h)
        {
            IntPtr icon = IntPtr.Zero, r;
            int[] kinds = { 1, 2, 0 }; // ICON_BIG, ICON_SMALL2, ICON_SMALL
            foreach (int k in kinds)
            {
                if (Native.SendMessageTimeout(h, 0x7F, new IntPtr(k), IntPtr.Zero, 0x2, 60, out r) != IntPtr.Zero && r != IntPtr.Zero) { icon = r; break; }
            }
            if (icon == IntPtr.Zero) icon = Native.GetClassLongPtr(h, -14);
            if (icon == IntPtr.Zero) icon = Native.GetClassLongPtr(h, -34);
            try
            {
                if (icon != IntPtr.Zero && ClassName(h) != "ApplicationFrameWindow")
                    using (var ic = Icon.FromHandle(icon)) return ic.ToBitmap();
            }
            catch { }
            try
            {
                string p = ProcessPath(h);
                if (p != null) using (var ic = Icon.ExtractAssociatedIcon(p)) if (ic != null) return ic.ToBitmap();
            }
            catch { }
            return null;
        }

        /// 把窗口放到前台。先直接试，不行再借前台线程的输入队列。
        public static void ForceForeground(IntPtr h)
        {
            if (Native.SetForegroundWindow(h)) return;
            IntPtr fg = Native.GetForegroundWindow();
            uint pid; uint fgThread = Native.GetWindowThreadProcessId(fg, out pid);
            uint me = Native.GetCurrentThreadId();
            if (fgThread != 0 && fgThread != me)
            {
                Native.AttachThreadInput(me, fgThread, true);
                Native.BringWindowToTop(h);
                Native.SetForegroundWindow(h);
                Native.AttachThreadInput(me, fgThread, false);
            }
            else { Native.BringWindowToTop(h); Native.SetForegroundWindow(h); }
        }

        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            var p = new GraphicsPath(); float d = radius * 2;
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }

        public static Rectangle Fit(Size src, Rectangle area)
        {
            if (src.Width <= 0 || src.Height <= 0) return area;
            double k = Math.Min((double)area.Width / src.Width, (double)area.Height / src.Height);
            int w = (int)(src.Width * k), hh = (int)(src.Height * k);
            return new Rectangle(area.X + (area.Width - w) / 2, area.Y + (area.Height - hh) / 2, w, hh);
        }

        public static bool LightTheme()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    if (k != null) { object v = k.GetValue("AppsUseLightTheme"); if (v is int) return (int)v != 0; }
            }
            catch { }
            return true;
        }
    }

    // ------------------------------------------------------------------ 窗口扫描 + 分组识别
    class Win
    {
        public IntPtr Hwnd;
        public string Title, ClassName;
        public Rectangle Bounds;      // 看得见的边框（不含隐形的拖拽边）
        public Rectangle WindowRect;  // GetWindowRect
        public bool Minimized, Maximized;
        public IntPtr Monitor;
        public int Z, Rank;
    }

    class SwitchItem
    {
        public List<Win> Members = new List<Win>(); // 按最近使用排序，第一个是「主窗口」
        public int Rank;
        public bool IsGroup { get { return Members.Count > 1; } }
        public Win Primary { get { return Members[0]; } }
        public bool Contains(IntPtr h) { foreach (var m in Members) if (m.Hwnd == h) return true; return false; }
    }

    static class WindowScanner
    {
        static readonly HashSet<string> skipClasses = new HashSet<string> {
            "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow" };

        public static bool IsAltTabWindow(IntPtr h)
        {
            if (!Native.IsWindowVisible(h)) return false;
            if (Native.GetWindowTextLength(h) == 0) return false;
            long ex = Util.ExStyle(h);
            bool app = (ex & Native.WS_EX_APPWINDOW) != 0;
            if (!app)
            {
                if ((ex & Native.WS_EX_TOOLWINDOW) != 0) return false;
                if ((ex & Native.WS_EX_NOACTIVATE) != 0) return false;
                if (Native.GetWindow(h, Native.GW_OWNER) != IntPtr.Zero) return false;
            }
            int cloaked;
            if (Native.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return false; // 其他虚拟桌面 / 隐藏的 UWP
            if (skipClasses.Contains(Util.ClassName(h))) return false;
            return true;
        }

        public static List<Win> ScanWindows(ICollection<IntPtr> exclude)
        {
            var list = new List<Win>(); int z = 0;
            Native.EnumWindows((h, l) =>
            {
                z++;
                if (exclude != null && exclude.Contains(h)) return true;
                if (!IsAltTabWindow(h)) return true;
                var w = new Win { Hwnd = h, Z = z, Title = Util.Title(h), ClassName = Util.ClassName(h) };
                Native.RECT wr; Native.GetWindowRect(h, out wr); w.WindowRect = wr.ToRectangle();
                Native.RECT fr;
                w.Bounds = Native.DwmGetWindowAttribute(h, 9, out fr, 16) == 0 ? fr.ToRectangle() : w.WindowRect;
                w.Minimized = Native.IsIconic(h);
                w.Maximized = Native.IsZoomed(h);
                w.Monitor = Native.MonitorFromWindow(h, 2);
                list.Add(w);
                return true;
            }, IntPtr.Zero);
            return list;
        }

        /// 分组识别：同一屏幕上、互不重叠、彼此相邻、每个都贴着工作区至少两条边，
        /// 加起来正好铺满工作区的 2~4 个窗口，就是贴靠布局拼出来的一组。
        public static List<SwitchItem> BuildItems(List<Win> wins, Func<Win, int> rankOf)
        {
            foreach (var w in wins) w.Rank = rankOf(w);
            var used = new HashSet<IntPtr>();
            var items = new List<SwitchItem>();

            for (int i = 0; i < wins.Count; i++)
            {
                var a = wins[i];
                if (used.Contains(a.Hwnd) || !Candidate(a)) continue;
                Rectangle work = Util.WorkArea(a.Monitor);
                int tol = (int)(10 * Util.DpiScale(a.Monitor));
                if (!Snapped(a.Bounds, work, tol)) continue;
                var set = new List<Win> { a };
                bool full = false;
                for (int j = i + 1; j < wins.Count && set.Count < 4 && !full; j++)
                {
                    var b = wins[j];
                    if (used.Contains(b.Hwnd) || !Candidate(b) || b.Monitor != a.Monitor || !Snapped(b.Bounds, work, tol)) continue;
                    bool ok = true, adj = false;
                    foreach (var m in set)
                    {
                        // 有最小宽度的窗口（比如画图）贴靠后会和旁边的窗口叠一点，允许叠一小块
                        Rectangle x = Rectangle.Intersect(m.Bounds, b.Bounds);
                        if (Area(x) > Math.Min(Area(m.Bounds), Area(b.Bounds)) * 0.15) { ok = false; break; }
                        if (Adjacent(m.Bounds, b.Bounds, tol)) adj = true;
                    }
                    if (!ok || !adj) continue;
                    set.Add(b);
                    full = Coverage(set, work) >= 0.97;
                }
                if (set.Count >= 2 && full)
                {
                    var it = new SwitchItem();
                    set.Sort((p, q) => p.Rank.CompareTo(q.Rank));
                    it.Members.AddRange(set);
                    foreach (var m in set) used.Add(m.Hwnd);
                    items.Add(it);
                }
            }
            foreach (var w in wins)
            {
                if (used.Contains(w.Hwnd)) continue;
                var it = new SwitchItem(); it.Members.Add(w); items.Add(it);
            }
            foreach (var it in items) it.Rank = it.Primary.Rank;
            items.Sort((p, q) => p.Rank.CompareTo(q.Rank));
            return items;
        }

        static bool Candidate(Win w) { return !w.Minimized && !w.Maximized && w.Bounds.Width > 50 && w.Bounds.Height > 50; }
        static long Area(Rectangle r) { return (long)r.Width * r.Height; }

        static bool Snapped(Rectangle r, Rectangle work, int tol)
        {
            Rectangle big = work; big.Inflate(tol, tol);
            if (!big.Contains(r)) return false;
            int edges = 0;
            if (Math.Abs(r.Left - work.Left) <= tol) edges++;
            if (Math.Abs(r.Right - work.Right) <= tol) edges++;
            if (Math.Abs(r.Top - work.Top) <= tol) edges++;
            if (Math.Abs(r.Bottom - work.Bottom) <= tol) edges++;
            return edges >= 2 && Area(r) < (long)work.Width * work.Height * 0.95;
        }

        /// 两个窗口挨着（边贴边，或者叠了一点），并且共享的那条边有一定长度
        static bool Adjacent(Rectangle a, Rectangle b, int tol)
        {
            Rectangle big = a; big.Inflate(tol, tol);
            Rectangle x = Rectangle.Intersect(big, b);
            if (x.IsEmpty) return false;
            return x.Width > tol * 3 || x.Height > tol * 3;
        }

        /// 这几个窗口一共盖住了工作区的多少（网格采样）
        static double Coverage(List<Win> set, Rectangle work)
        {
            const int N = 80; int hit = 0;
            for (int gy = 0; gy < N; gy++)
                for (int gx = 0; gx < N; gx++)
                {
                    var p = new Point(work.X + (int)((gx + 0.5) * work.Width / N), work.Y + (int)((gy + 0.5) * work.Height / N));
                    foreach (var m in set) if (m.Bounds.Contains(p)) { hit++; break; }
                }
            return (double)hit / (N * N);
        }

        // 调试用：把扫描结果写进文件
        public static void Dump(string path)
        {
            var wins = ScanWindows(null);
            var items = BuildItems(wins, w => w.Z);
            var sb = new StringBuilder();
            foreach (var it in items)
            {
                sb.AppendLine(it.IsGroup ? "[组]" : "[单]");
                foreach (var m in it.Members)
                    sb.AppendLine(string.Format("    {0}  {1}  {2}  min={3} max={4}  \"{5}\"",
                        m.Hwnd, m.ClassName, m.Bounds, m.Minimized, m.Maximized, m.Title));
            }
            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        }
    }

    // ------------------------------------------------------------------ 最近使用顺序
    class MruTracker : IDisposable
    {
        readonly List<IntPtr> order = new List<IntPtr>();
        readonly Native.WinEventProc proc;
        IntPtr hook;
        readonly Func<IntPtr, bool> isOurs;

        public MruTracker(Func<IntPtr, bool> isOurs)
        {
            this.isOurs = isOurs;
            var wins = WindowScanner.ScanWindows(null); // 启动时先按叠放顺序填好
            foreach (var w in wins) order.Add(w.Hwnd);
            proc = OnEvent;
            hook = Native.SetWinEventHook(3, 3, IntPtr.Zero, proc, 0, 0, 0); // EVENT_SYSTEM_FOREGROUND, OUTOFCONTEXT
        }

        void OnEvent(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time) { Touch(hwnd); }

        public void Touch(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            IntPtr root = Native.GetAncestor(hwnd, Native.GA_ROOTOWNER);
            if (root == IntPtr.Zero || isOurs(root)) return;
            order.Remove(root);
            order.Insert(0, root);
            if (order.Count > 300) order.RemoveRange(300, order.Count - 300);
        }

        public int RankOf(Win w)
        {
            int i = order.IndexOf(w.Hwnd);
            return i >= 0 ? i : 100000 + w.Z;
        }

        public void Dispose() { if (hook != IntPtr.Zero) Native.UnhookWinEvent(hook); hook = IntPtr.Zero; }
    }

    // ------------------------------------------------------------------ 全局键盘 / 鼠标钩子
    class Hooks : IDisposable
    {
        Native.LowLevelProc kbProc, msProc;
        IntPtr kb, ms;
        public Func<int, Native.KBDLLHOOKSTRUCT, bool> OnKey;
        public Func<int, Native.MSLLHOOKSTRUCT, bool> OnMouse;

        public void Install()
        {
            Uninstall();
            kbProc = KbCallback; msProc = MsCallback;
            IntPtr mod = Native.GetModuleHandle(null);
            kb = Native.SetWindowsHookEx(13, kbProc, mod, 0);
            ms = Native.SetWindowsHookEx(14, msProc, mod, 0);
            if (kb == IntPtr.Zero || ms == IntPtr.Zero) Util.Log("装钩子失败: " + Marshal.GetLastWin32Error());
        }

        public void Uninstall()
        {
            if (kb != IntPtr.Zero) Native.UnhookWindowsHookEx(kb);
            if (ms != IntPtr.Zero) Native.UnhookWindowsHookEx(ms);
            kb = ms = IntPtr.Zero;
        }

        IntPtr KbCallback(int n, IntPtr w, IntPtr l)
        {
            if (n >= 0 && OnKey != null)
            {
                try
                {
                    var k = (Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(l, typeof(Native.KBDLLHOOKSTRUCT));
                    if (OnKey(w.ToInt32(), k)) return new IntPtr(1);
                }
                catch (Exception ex) { Util.Log("键盘钩子: " + ex); }
            }
            return Native.CallNextHookEx(kb, n, w, l);
        }

        IntPtr MsCallback(int n, IntPtr w, IntPtr l)
        {
            int msg = w.ToInt32();
            if (n >= 0 && OnMouse != null && (msg == Native.WM_RBUTTONDOWN || msg == Native.WM_RBUTTONUP))
            {
                try
                {
                    var m = (Native.MSLLHOOKSTRUCT)Marshal.PtrToStructure(l, typeof(Native.MSLLHOOKSTRUCT));
                    if (OnMouse(msg, m)) return new IntPtr(1);
                }
                catch (Exception ex) { Util.Log("鼠标钩子: " + ex); }
            }
            return Native.CallNextHookEx(ms, n, w, l);
        }

        public void Dispose() { Uninstall(); }
    }

    // ------------------------------------------------------------------ Alt+Tab
    class AltTabSwitcher
    {
        public bool Enabled = true, AcceptInjected;
        readonly SwitcherForm form;
        readonly MruTracker mru;
        readonly Func<IntPtr, bool> isOurs;
        readonly System.Windows.Forms.Timer showTimer = new System.Windows.Forms.Timer { Interval = 110 };
        readonly System.Windows.Forms.Timer altPoll = new System.Windows.Forms.Timer { Interval = 60 };
        List<SwitchItem> items = new List<SwitchItem>();
        int sel = -1;
        bool active;
        IntPtr monitor;

        public AltTabSwitcher(SwitcherForm form, MruTracker mru, Func<IntPtr, bool> isOurs)
        {
            this.form = form; this.mru = mru; this.isOurs = isOurs;
            showTimer.Tick += (s, e) => { showTimer.Stop(); if (active && items.Count > 0) form.ShowSwitcher(items, sel, monitor); };
            altPoll.Tick += (s, e) => { if (active && !Util.KeyDown(Native.VK_MENU)) Commit(); };
            form.TileClicked += i => { if (active && i >= 0 && i < items.Count) { sel = i; Commit(); } };
            form.TileHovered += i => { if (active && i >= 0 && i < items.Count && i != sel) { sel = i; form.SetSelected(sel); } };
        }

        public bool IsActive { get { return active; } }

        public bool OnKey(int msg, Native.KBDLLHOOKSTRUCT k)
        {
            if ((k.flags & Native.LLKHF_INJECTED) != 0 && !AcceptInjected) return false;
            bool down = msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN;
            int vk = (int)k.vkCode;

            if (vk == Native.VK_TAB)
            {
                if (!down) return active; // 切换中的 Tab 抬起也吞掉
                bool alt = (k.flags & Native.LLKHF_ALTDOWN) != 0 || Util.KeyDown(Native.VK_MENU);
                if (!alt) return false;
                bool shift = Util.KeyDown(Native.VK_SHIFT);
                if (!active)
                {
                    if (!Enabled || Util.KeyDown(Native.VK_CONTROL) || Util.KeyDown(Native.VK_LWIN) || Util.KeyDown(Native.VK_RWIN)) return false;
                    Begin(shift);
                }
                else Move(shift ? -1 : 1);
                return true;
            }
            if (!active) return false;

            if (down)
            {
                switch (vk)
                {
                    case Native.VK_ESCAPE: Cancel(); return true;
                    case Native.VK_LEFT: Move(-1); return true;
                    case Native.VK_RIGHT: Move(1); return true;
                    case Native.VK_UP: Move(-form.Columns); return true;
                    case Native.VK_DOWN: Move(form.Columns); return true;
                    case Native.VK_RETURN: Commit(); return true;
                }
                return false;
            }
            if (vk == Native.VK_MENU || vk == Native.VK_LMENU || vk == Native.VK_RMENU) Commit(); // Alt 抬起照常放行
            return false;
        }

        void Begin(bool shift)
        {
            SendDummyKey(); // 防止单独的 Alt 抬起把当前程序的菜单栏点亮
            IntPtr fg = Native.GetForegroundWindow();
            IntPtr fgRoot = fg == IntPtr.Zero ? IntPtr.Zero : Native.GetAncestor(fg, Native.GA_ROOTOWNER);
            mru.Touch(fg);
            var wins = WindowScanner.ScanWindows(null);
            wins.RemoveAll(w => isOurs(w.Hwnd));
            items = WindowScanner.BuildItems(wins, w => w.Hwnd == fgRoot ? -1 : mru.RankOf(w));
            monitor = fg != IntPtr.Zero ? Native.MonitorFromWindow(fg, 2) : Native.MonitorFromPoint(new Native.POINT { X = Cursor.Position.X, Y = Cursor.Position.Y }, 2);
            active = true;
            if (items.Count == 0) sel = -1;
            else if (shift) sel = items.Count - 1;
            else sel = (items.Count > 1 && items[0].Contains(fgRoot)) ? 1 : 0;
            showTimer.Stop(); showTimer.Start();
            altPoll.Start();
        }

        void Move(int delta)
        {
            if (items.Count == 0) return;
            if (Math.Abs(delta) > 1) { int n = sel + delta; if (n >= 0 && n < items.Count) sel = n; }
            else sel = ((sel + delta) % items.Count + items.Count) % items.Count;
            form.SetSelected(sel);
        }

        void Cancel()
        {
            active = false; showTimer.Stop(); altPoll.Stop(); form.HideSwitcher();
        }

        void Commit()
        {
            if (!active) return;
            active = false; showTimer.Stop(); altPoll.Stop();
            SwitchItem it = (sel >= 0 && sel < items.Count) ? items[sel] : null;
            form.HideSwitcher();
            if (it != null) Activate(it);
        }

        static void Activate(SwitchItem it)
        {
            // 先把组里其他窗口抬上来，最后激活主窗口，这样整组都在最前面。
            // 单纯 HWND_TOP 对别的进程的后台窗口常常不生效，所以用「先置顶再取消置顶」
            // 的办法把它们抬到所有普通窗口上面（本来就置顶的窗口不动，免得把置顶取消了）。
            for (int i = it.Members.Count - 1; i >= 1; i--) RaiseNoActivate(it.Members[i].Hwnd);
            IntPtr h = it.Primary.Hwnd;
            if (Native.IsIconic(h)) Native.ShowWindowAsync(h, 9);
            IntPtr popup = Native.GetLastActivePopup(h);
            IntPtr target = (popup != IntPtr.Zero && Native.IsWindowVisible(popup)) ? popup : h;
            Util.ForceForeground(target);

            if (it.Members.Count < 2) return;
            // 激活之后再补一次：把其他成员紧贴着塞到主窗口下面，防止激活过程又把它们压下去
            var members = new List<IntPtr>();
            for (int i = 1; i < it.Members.Count; i++) members.Add(it.Members[i].Hwnd);
            var t = new System.Windows.Forms.Timer { Interval = 120 };
            t.Tick += delegate
            {
                t.Stop(); t.Dispose();
                IntPtr after = h;
                foreach (IntPtr m in members)
                {
                    if (!Native.IsWindowVisible(m) || Util.IsTopmost(m)) continue;
                    if (Util.IsTopmost(after)) RaiseNoActivate(m);
                    else Native.SetWindowPos(m, after, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
                    after = m;
                }
            };
            t.Start();
        }

        static void RaiseNoActivate(IntPtr m)
        {
            if (Native.IsIconic(m)) Native.ShowWindowAsync(m, 4); // SW_SHOWNOACTIVATE
            if (Util.IsTopmost(m)) return;
            const uint f = Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE;
            Native.SetWindowPos(m, Native.HWND_TOPMOST, 0, 0, 0, 0, f);
            Native.SetWindowPos(m, Native.HWND_NOTOPMOST, 0, 0, 0, 0, f);
        }

        static void SendDummyKey()
        {
            var inputs = new Native.INPUT[2];
            inputs[0].type = 1; inputs[0].u.ki.wVk = 0xE8;
            inputs[1].type = 1; inputs[1].u.ki.wVk = 0xE8; inputs[1].u.ki.dwFlags = 2;
            Native.SendInput(2, inputs, Marshal.SizeOf(typeof(Native.INPUT)));
        }
    }

    // ------------------------------------------------------------------ 切换界面
    class SwitcherForm : Form
    {
        public event Action<int> TileClicked, TileHovered;
        public int Columns = 1;

        List<SwitchItem> items = new List<SwitchItem>();
        int sel;
        float s = 1f;
        readonly List<Rectangle> tiles = new List<Rectangle>();
        readonly List<Rectangle> areas = new List<Rectangle>();
        readonly List<Rectangle[]> memberRects = new List<Rectangle[]>();
        readonly List<IntPtr> thumbs = new List<IntPtr>();
        readonly Dictionary<IntPtr, Bitmap> icons = new Dictionary<IntPtr, Bitmap>();
        readonly Dictionary<IntPtr, string> headers = new Dictionary<IntPtr, string>();
        Font font;
        bool light = true;
        int pad, header;

        static readonly Color Accent = Color.FromArgb(217, 119, 87); // 小克橙

        public SwitcherForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            TopMost = true;
            DoubleBuffered = true;
            Text = "小克窗口管理器 - 切换";
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= (int)(Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOPMOST);
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int round = 2; Native.DwmSetWindowAttribute(Handle, 33, ref round, 4); // 圆角
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; } // WM_MOUSEACTIVATE -> MA_NOACTIVATE
            base.WndProc(ref m);
        }

        public void ShowSwitcher(List<SwitchItem> list, int selected, IntPtr monitor)
        {
            ClearThumbs();
            items = list; sel = selected;
            s = Util.DpiScale(monitor);
            light = Util.LightTheme();
            if (font != null) font.Dispose();
            font = new Font("Microsoft YaHei UI", 12.5f * s, GraphicsUnit.Pixel);
            LoadIconsAndHeaders();
            Rectangle work = Util.WorkArea(monitor);
            Rectangle bounds = DoLayout(work);
            BackColor = light ? Color.FromArgb(243, 243, 243) : Color.FromArgb(32, 32, 32);
            Bounds = bounds;
            if (!Visible) Show();
            Native.SetWindowPos(Handle, Native.HWND_TOPMOST, bounds.X, bounds.Y, bounds.Width, bounds.Height,
                Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
            RegisterThumbs();
            Invalidate();
        }

        public void SetSelected(int i) { sel = i; if (Visible) Invalidate(); }

        public void HideSwitcher()
        {
            ClearThumbs();
            if (Visible) Hide();
        }

        void LoadIconsAndHeaders()
        {
            foreach (var b in icons.Values) if (b != null) b.Dispose();
            icons.Clear(); headers.Clear();
            foreach (var it in items)
            {
                foreach (var m in it.Members) icons[m.Hwnd] = Util.WindowIcon(m.Hwnd);
                if (it.IsGroup)
                    headers[it.Primary.Hwnd] = "组 | " + Util.AppName(it.Primary.Hwnd, it.Primary.Title) + " 和另外 " + (it.Members.Count - 1) + " 个窗口";
            }
        }

        Rectangle DoLayout(Rectangle work)
        {
            tiles.Clear(); areas.Clear(); memberRects.Clear();
            float k = 1f;
            int thumbW = 0, thumbH = 0, gap = 0, outer = 0, tileW = 0, tileH = 0, cols = 1, rows = 1;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                thumbW = (int)(250 * s * k); thumbH = (int)(150 * s * k);
                pad = (int)(10 * s); header = (int)(30 * s); gap = (int)(6 * s); outer = (int)(16 * s);
                tileW = thumbW + pad * 2; tileH = header + thumbH + pad * 2;
                int maxCols = Math.Max(1, (int)((work.Width * 0.92 - outer * 2 + gap) / (tileW + gap)));
                cols = Math.Min(items.Count, maxCols);
                rows = (items.Count + cols - 1) / cols;
                int maxRows = Math.Max(1, (int)((work.Height * 0.9 - outer * 2 + gap) / (tileH + gap)));
                if (rows <= maxRows) break;
                k *= 0.8f;
            }
            Columns = cols;
            int width = outer * 2 + cols * tileW + (cols - 1) * gap;
            int height = outer * 2 + rows * tileH + (rows - 1) * gap;

            for (int i = 0; i < items.Count; i++)
            {
                int row = i / cols, col = i % cols;
                int inRow = Math.Min(cols, items.Count - row * cols);
                int rowOffset = (cols - inRow) * (tileW + gap) / 2; // 最后一行居中
                var t = new Rectangle(outer + rowOffset + col * (tileW + gap), outer + row * (tileH + gap), tileW, tileH);
                tiles.Add(t);
                var a = new Rectangle(t.X + pad, t.Y + pad + header, thumbW, thumbH);
                areas.Add(a);

                var it = items[i];
                var rects = new Rectangle[it.Members.Count];
                if (!it.IsGroup)
                {
                    rects[0] = Util.Fit(it.Primary.Bounds.Size, a);
                }
                else
                {
                    Rectangle u = it.Members[0].Bounds;
                    foreach (var m in it.Members) u = Rectangle.Union(u, m.Bounds);
                    Rectangle d = Util.Fit(u.Size, a);
                    int g = Math.Max(1, (int)(2 * s));
                    for (int j = 0; j < it.Members.Count; j++)
                    {
                        Rectangle b = it.Members[j].Bounds;
                        int x1 = d.X + (int)((long)(b.Left - u.Left) * d.Width / u.Width);
                        int x2 = d.X + (int)((long)(b.Right - u.Left) * d.Width / u.Width);
                        int y1 = d.Y + (int)((long)(b.Top - u.Top) * d.Height / u.Height);
                        int y2 = d.Y + (int)((long)(b.Bottom - u.Top) * d.Height / u.Height);
                        rects[j] = Rectangle.FromLTRB(x1 + g, y1 + g, x2 - g, y2 - g);
                    }
                }
                memberRects.Add(rects);
            }
            return new Rectangle(work.X + (work.Width - width) / 2, work.Y + (work.Height - height) / 2, width, height);
        }

        void RegisterThumbs()
        {
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                for (int j = 0; j < it.Members.Count; j++)
                {
                    var m = it.Members[j];
                    if (m.Minimized || !Native.IsWindow(m.Hwnd)) continue;
                    IntPtr t;
                    if (Native.DwmRegisterThumbnail(Handle, m.Hwnd, out t) != 0) continue;
                    thumbs.Add(t);
                    var dst = memberRects[i][j];
                    var p = new Native.DWM_THUMBNAIL_PROPERTIES();
                    p.dwFlags = 0x1 | 0x2 | 0x4 | 0x8 | 0x10;
                    p.rcDestination = new Native.RECT { Left = dst.Left, Top = dst.Top, Right = dst.Right, Bottom = dst.Bottom };
                    // 只取看得见的部分，去掉窗口四周隐形的拖拽边
                    p.rcSource = new Native.RECT {
                        Left = m.Bounds.Left - m.WindowRect.Left, Top = m.Bounds.Top - m.WindowRect.Top,
                        Right = m.Bounds.Right - m.WindowRect.Left, Bottom = m.Bounds.Bottom - m.WindowRect.Top };
                    p.opacity = 255; p.fVisible = true; p.fSourceClientAreaOnly = false;
                    Native.DwmUpdateThumbnailProperties(t, ref p);
                }
            }
        }

        void ClearThumbs()
        {
            foreach (var t in thumbs) Native.DwmUnregisterThumbnail(t);
            thumbs.Clear();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            Color fg = light ? Color.FromArgb(28, 28, 28) : Color.FromArgb(240, 240, 240);
            Color placeholder = light ? Color.FromArgb(226, 226, 226) : Color.FromArgb(48, 48, 48);
            int iconSz = (int)(20 * s);

            for (int i = 0; i < items.Count && i < tiles.Count; i++)
            {
                var t = tiles[i]; var it = items[i];
                if (i == sel)
                {
                    using (var path = Util.RoundRect(new RectangleF(t.X + 1.5f * s, t.Y + 1.5f * s, t.Width - 3 * s, t.Height - 3 * s), 8 * s))
                    using (var fill = new SolidBrush(light ? Color.FromArgb(255, 233, 224) : Color.FromArgb(70, 48, 40)))
                    using (var pen = new Pen(Accent, 2.5f * s))
                    { g.FillPath(fill, path); g.DrawPath(pen, path); }
                }

                int x = t.X + pad, y = t.Y + pad;
                foreach (var m in it.Members)
                {
                    Bitmap ic; icons.TryGetValue(m.Hwnd, out ic);
                    if (ic != null) g.DrawImage(ic, x, y + (header - iconSz) / 2, iconSz, iconSz);
                    x += iconSz + (int)(4 * s);
                    if (!it.IsGroup) break;
                }
                string text;
                if (!it.IsGroup || !headers.TryGetValue(it.Primary.Hwnd, out text)) text = it.Primary.Title;
                TextRenderer.DrawText(g, text, font, new Rectangle(x + (int)(2 * s), y, t.Right - pad - x, header - (int)(4 * s)), fg,
                    TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

                for (int j = 0; j < it.Members.Count; j++)
                {
                    var r = memberRects[i][j];
                    using (var path = Util.RoundRect(r, 4 * s)) using (var b = new SolidBrush(placeholder)) g.FillPath(b, path);
                    if (it.Members[j].Minimized)
                    {
                        Bitmap ic; icons.TryGetValue(it.Members[j].Hwnd, out ic);
                        int big = (int)Math.Min(48 * s, Math.Min(r.Width, r.Height) * 0.6);
                        if (ic != null) g.DrawImage(ic, r.X + (r.Width - big) / 2, r.Y + (r.Height - big) / 2, big, big);
                    }
                }
            }
        }

        int TileAt(Point p) { for (int i = 0; i < tiles.Count; i++) if (tiles[i].Contains(p)) return i; return -1; }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int i = TileAt(e.Location); if (i >= 0 && TileHovered != null) TileHovered(i);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            int i = TileAt(e.Location); if (i >= 0 && TileClicked != null) TileClicked(i);
        }
    }

    // ------------------------------------------------------------------ 标题栏右键菜单
    class CaptionMenu
    {
        public bool Enabled = true, AcceptInjected;
        public event Action<string> Notify;
        readonly Form host;
        readonly Func<IntPtr, bool> isOurs;
        IntPtr pending;
        static readonly HashSet<string> skip = new HashSet<string> { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd" };

        public CaptionMenu(Form host, Func<IntPtr, bool> isOurs) { this.host = host; this.isOurs = isOurs; }

        public bool OnMouse(int msg, Native.MSLLHOOKSTRUCT m)
        {
            if ((m.flags & Native.LLMHF_INJECTED) != 0 && !AcceptInjected) return false;
            if (msg == Native.WM_RBUTTONDOWN)
            {
                pending = IntPtr.Zero;
                if (!Enabled || Util.KeyDown(Native.VK_SHIFT)) return false; // Shift+右键 = 原来的系统菜单
                IntPtr target = CaptionWindowAt(m.pt);
                if (target == IntPtr.Zero) return false;
                pending = target;
                return true;
            }
            if (msg == Native.WM_RBUTTONUP && pending != IntPtr.Zero)
            {
                IntPtr t = pending; pending = IntPtr.Zero;
                Point pt = new Point(m.pt.X, m.pt.Y);
                host.BeginInvoke(new Action(() => ShowMenu(t, pt)));
                return true;
            }
            return false;
        }

        IntPtr CaptionWindowAt(Native.POINT pt)
        {
            IntPtr h = Native.WindowFromPoint(pt);
            if (h == IntPtr.Zero) return IntPtr.Zero;
            IntPtr root = Native.GetAncestor(h, Native.GA_ROOT);
            if (root == IntPtr.Zero || isOurs(root) || skip.Contains(Util.ClassName(root))) return IntPtr.Zero;
            int hit = HitTest(h, pt);
            IntPtr cur = h;
            while (hit == Native.HTTRANSPARENT && cur != root)
            {
                cur = Native.GetAncestor(cur, 1); // GA_PARENT
                if (cur == IntPtr.Zero) break;
                hit = HitTest(cur, pt);
            }
            return hit == Native.HTCAPTION ? root : IntPtr.Zero;
        }

        static int HitTest(IntPtr h, Native.POINT pt)
        {
            IntPtr lp = new IntPtr(((pt.Y & 0xFFFF) << 16) | (pt.X & 0xFFFF));
            IntPtr r;
            if (Native.SendMessageTimeout(h, 0x84, IntPtr.Zero, lp, 0x2, 120, out r) == IntPtr.Zero) return 0;
            return (short)(r.ToInt64() & 0xFFFF);
        }

        void ShowMenu(IntPtr target, Point pt)
        {
            if (!Native.IsWindow(target)) return;
            bool top = Util.IsTopmost(target);
            IntPtr menu = Native.CreatePopupMenu();
            Native.AppendMenu(menu, 0, new UIntPtr(1), top ? "取消置顶" : "置顶");
            Util.ForceForeground(host.Handle);
            // TPM_RETURNCMD | TPM_RIGHTBUTTON | TPM_NONOTIFY
            int cmd = Native.TrackPopupMenuEx(menu, 0x100 | 0x2 | 0x80, pt.X, pt.Y, host.Handle, IntPtr.Zero);
            Native.PostMessage(host.Handle, 0, IntPtr.Zero, IntPtr.Zero);
            Native.DestroyMenu(menu);
            if (cmd == 1) Toggle(target, Notify);
            Util.ForceForeground(target);
        }

        /// 切换置顶。失败（通常是管理员权限的窗口）时通过 notify 提示。返回切换后的状态。
        public static bool Toggle(IntPtr target, Action<string> notify)
        {
            bool top = Util.IsTopmost(target);
            bool ok = Native.SetWindowPos(target, top ? Native.HWND_NOTOPMOST : Native.HWND_TOPMOST, 0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            bool now = Util.IsTopmost(target);
            if ((!ok || now == top) && notify != null)
                notify("这个窗口是用管理员权限开的，小克够不着它 (｡•́︿•̀｡)\n用管理员身份运行小克窗口管理器就可以了。");
            return now;
        }
    }

    // ------------------------------------------------------------------ 图标
    static class Logo
    {
        public static Bitmap Draw(int size)
        {
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                float S = size;
                using (var p = Util.RoundRect(new RectangleF(0.5f, 0.5f, S - 1, S - 1), S * 0.22f))
                using (var b = new SolidBrush(Color.FromArgb(217, 119, 87))) g.FillPath(b, p);
                // 后面一扇窗：白色描边
                using (var p = Util.RoundRect(new RectangleF(S * 0.17f, S * 0.18f, S * 0.48f, S * 0.40f), S * 0.06f))
                using (var pen = new Pen(Color.White, Math.Max(1f, S * 0.07f))) g.DrawPath(pen, p);
                // 前面一扇窗：白色实心 + 橙色标题栏线
                var front = new RectangleF(S * 0.35f, S * 0.40f, S * 0.48f, S * 0.42f);
                using (var p = Util.RoundRect(front, S * 0.06f)) using (var b = new SolidBrush(Color.White)) g.FillPath(b, p);
                using (var b = new SolidBrush(Color.FromArgb(217, 119, 87)))
                    g.FillRectangle(b, front.X + S * 0.06f, front.Y + S * 0.08f, front.Width - S * 0.12f, Math.Max(1f, S * 0.05f));
            }
            return bmp;
        }

        public static Icon TrayIcon()
        {
            // 优先用打包时嵌进去的 小克窗口管理器.ico（豆包画的小克）
            try
            {
                var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico");
                if (s != null) using (s) return new Icon(s, SystemInformation.SmallIconSize);
            }
            catch { }
            int sz = SystemInformation.SmallIconSize.Width;
            if (sz < 16) sz = 16;
            using (var bmp = Draw(sz)) return Icon.FromHandle(bmp.GetHicon());
        }

        public static void WriteIco(string path)
        {
            int[] sizes = { 256, 64, 48, 32, 24, 16 };
            var pngs = new List<byte[]>();
            foreach (int sz in sizes)
                using (var bmp = Draw(sz)) using (var ms = new MemoryStream()) { bmp.Save(ms, ImageFormat.Png); pngs.Add(ms.ToArray()); }
            using (var fs = new FileStream(path, FileMode.Create)) using (var w = new BinaryWriter(fs))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i])); w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    w.Write((byte)0); w.Write((byte)0); w.Write((short)1); w.Write((short)32);
                    w.Write(pngs[i].Length); w.Write(offset); offset += pngs[i].Length;
                }
                foreach (var p in pngs) w.Write(p);
            }
        }
    }

    // ------------------------------------------------------------------ 快捷键 Win+Ctrl+T
    class HotkeyWindow : NativeWindow, IDisposable
    {
        public event Action Pressed;
        public readonly bool Registered;
        public HotkeyWindow()
        {
            CreateHandle(new CreateParams { Caption = "小克窗口管理器 - 快捷键" });
            // MOD_CONTROL | MOD_WIN | MOD_NOREPEAT, 'T'
            Registered = Native.RegisterHotKey(Handle, 1, 0x2 | 0x8 | 0x4000, 0x54);
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x312 && m.WParam.ToInt32() == 1) { if (Pressed != null) Pressed(); return; } // WM_HOTKEY
            base.WndProc(ref m);
        }
        public void Dispose() { if (Handle != IntPtr.Zero) { Native.UnregisterHotKey(Handle, 1); DestroyHandle(); } }
    }

    // ------------------------------------------------------------------ 托盘程序
    class TrayApp : ApplicationContext
    {
        const string RegKey = @"Software\ClaudeWindowManager";
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName = "ClaudeWindowManager";

        readonly NotifyIcon tray;
        readonly SwitcherForm switcher;
        readonly Form menuHost;
        readonly Hooks hooks = new Hooks();
        readonly MruTracker mru;
        readonly AltTabSwitcher altTab;
        readonly CaptionMenu caption;
        readonly System.Windows.Forms.Timer rehook = new System.Windows.Forms.Timer { Interval = 5 * 60 * 1000 };
        ToolStripMenuItem miAltTab, miCaption, miStartup, miPin;
        HotkeyWindow hotkey;
        Func<IntPtr, bool> isOursFn;

        public TrayApp(bool acceptInjected)
        {
            switcher = new SwitcherForm();
            var unused = switcher.Handle;
            menuHost = new Form { ShowInTaskbar = false, FormBorderStyle = FormBorderStyle.None, Text = "小克窗口管理器 - 菜单" };
            unused = menuHost.Handle;

            Func<IntPtr, bool> isOurs = h => h == switcher.Handle || h == menuHost.Handle || IsOwnProcess(h);
            isOursFn = isOurs;
            mru = new MruTracker(isOurs);
            altTab = new AltTabSwitcher(switcher, mru, isOurs) { AcceptInjected = acceptInjected };
            caption = new CaptionMenu(menuHost, isOurs) { AcceptInjected = acceptInjected };
            caption.Notify += msg => tray.ShowBalloonTip(4000, Program.AppName, msg, ToolTipIcon.Info);

            altTab.Enabled = GetSetting("AltTab", true);
            caption.Enabled = GetSetting("CaptionMenu", true);

            hooks.OnKey = altTab.OnKey;
            hooks.OnMouse = caption.OnMouse;
            hooks.Install();
            // Windows 会悄悄卸掉响应太慢的钩子，定期重装一次保险
            rehook.Tick += (s, e) => { if (!altTab.IsActive) hooks.Install(); };
            rehook.Start();

            var menu = new ContextMenuStrip();
            var title = new ToolStripMenuItem(Program.AppName + " " + Program.Version) { Enabled = false };
            miAltTab = new ToolStripMenuItem("Alt+Tab：分组窗口只显示一次") { Checked = altTab.Enabled };
            miAltTab.Click += (s, e) => { altTab.Enabled = !altTab.Enabled; miAltTab.Checked = altTab.Enabled; SetSetting("AltTab", altTab.Enabled); };
            miCaption = new ToolStripMenuItem("标题栏右键：只显示置顶") { Checked = caption.Enabled };
            miCaption.Click += (s, e) => { caption.Enabled = !caption.Enabled; miCaption.Checked = caption.Enabled; SetSetting("CaptionMenu", caption.Enabled); };
            miStartup = new ToolStripMenuItem("开机自动启动") { Checked = IsStartup() };
            miStartup.Click += (s, e) => { SetStartup(!IsStartup()); miStartup.Checked = IsStartup(); };
            // 给没有标题栏的软件（比如 HMCL）用的入口：列出所有窗口，点一下切换置顶
            miPin = new ToolStripMenuItem("置顶窗口（Win+Ctrl+T）");
            miPin.DropDownItems.Add("(加载中)");
            miPin.DropDownOpening += (s, e) => FillPinMenu();
            var miHelp = new ToolStripMenuItem("使用说明");
            miHelp.Click += (s, e) => ShowHelp();
            var miExit = new ToolStripMenuItem("退出");
            miExit.Click += (s, e) => ExitThread();
            menu.Items.AddRange(new ToolStripItem[] { title, new ToolStripSeparator(), miPin, new ToolStripSeparator(), miAltTab, miCaption, miStartup,
                new ToolStripSeparator(), miHelp, miExit });

            tray = new NotifyIcon { Icon = Logo.TrayIcon(), Text = Program.AppName, ContextMenuStrip = menu, Visible = true };
            tray.DoubleClick += (s, e) => ShowHelp();

            hotkey = new HotkeyWindow();
            hotkey.Pressed += ToggleForeground;
            if (!hotkey.Registered)
                Util.Log("Win+Ctrl+T 已被别的程序占用（比如 PowerToys 的「始终置顶」），快捷键没注册上");

            if (!GetSetting("Welcomed", false))
            {
                SetSetting("Welcomed", true);
                tray.ShowBalloonTip(5000, Program.AppName, "小克在托盘里待命啦 (≧▽≦)\n右键这个图标可以开关功能、设开机自启。", ToolTipIcon.Info);
            }
        }

        void Notify(string msg) { tray.ShowBalloonTip(4000, Program.AppName, msg, ToolTipIcon.Info); }

        void ToggleForeground()
        {
            IntPtr fg = Native.GetForegroundWindow();
            if (fg == IntPtr.Zero) return;
            IntPtr root = Native.GetAncestor(fg, Native.GA_ROOT);
            if (root == IntPtr.Zero || isOursFn(root)) return;
            string cls = Util.ClassName(root);
            if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd") return;
            bool was = Util.IsTopmost(root);
            bool now = CaptionMenu.Toggle(root, Notify);
            if (now != was)
            {
                string t = Util.Title(root); if (t.Length > 40) t = t.Substring(0, 40) + "…";
                Notify((now ? "已置顶：" : "已取消置顶：") + t);
            }
        }

        void FillPinMenu()
        {
            miPin.DropDownItems.Clear();
            miPin.DropDownItems.Add(new ToolStripMenuItem("切换当前窗口：Win+Ctrl+T" + (hotkey.Registered ? "" : "（被别的程序占用了）")) { Enabled = false });
            miPin.DropDownItems.Add(new ToolStripSeparator());
            List<Win> wins;
            try { wins = WindowScanner.ScanWindows(new IntPtr[0]); } catch { wins = new List<Win>(); }
            int n = 0;
            foreach (var w in wins)
            {
                if (isOursFn(w.Hwnd)) continue;
                string t = w.Title; if (t.Length > 50) t = t.Substring(0, 50) + "…";
                var item = new ToolStripMenuItem(t) { Checked = Util.IsTopmost(w.Hwnd) };
                IntPtr h = w.Hwnd;
                item.Click += (s, e) => { if (Native.IsWindow(h)) CaptionMenu.Toggle(h, Notify); };
                miPin.DropDownItems.Add(item);
                n++;
            }
            if (n == 0) miPin.DropDownItems.Add(new ToolStripMenuItem("（没有窗口）") { Enabled = false });
        }

        static readonly uint ownPid = (uint)Process.GetCurrentProcess().Id;
        static bool IsOwnProcess(IntPtr h) { uint pid; Native.GetWindowThreadProcessId(h, out pid); return pid == ownPid; }

        void ShowHelp()
        {
            MessageBox.Show(
                "小克窗口管理器 " + Program.Version + "\n\n" +
                "· Alt+Tab：贴靠在一起的窗口（比如左右各一半）只显示成一个「组」，\n" +
                "  组里的窗口不会再单独出现。选中组会把整组一起带到前面。\n" +
                "  按住 Alt 时：Tab / Shift+Tab / 方向键 换选择，Esc 取消，也可以直接用鼠标点。\n\n" +
                "· 标题栏右键：只弹出「置顶 / 取消置顶」。\n" +
                "  想要原来的系统菜单（移动、大小……）就按住 Shift 再右键，或者按 Alt+空格。\n\n" +
                "· 没有标题栏的软件（比如 HMCL）：选中它按 Win+Ctrl+T 切换置顶，\n" +
                "  或者右键托盘图标 →「置顶窗口」，在列表里点它（打勾的是已置顶的）。\n\n" +
                "· 右键托盘图标可以单独开关这两个功能，或者设成开机自动启动。",
                Program.AppName);
        }

        static bool GetSetting(string name, bool def)
        {
            try { using (var k = Registry.CurrentUser.OpenSubKey(RegKey)) { if (k != null) { object v = k.GetValue(name); if (v is int) return (int)v != 0; } } }
            catch { }
            return def;
        }

        static void SetSetting(string name, bool v)
        {
            try { using (var k = Registry.CurrentUser.CreateSubKey(RegKey)) k.SetValue(name, v ? 1 : 0, RegistryValueKind.DWord); } catch { }
        }

        static bool IsStartup()
        {
            try { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue(RunName) != null; } catch { return false; }
        }

        static void SetStartup(bool on)
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (on) k.SetValue(RunName, "\"" + Application.ExecutablePath + "\"");
                    else k.DeleteValue(RunName, false);
                }
            }
            catch (Exception ex) { Util.Log("设置开机启动失败: " + ex); }
        }

        protected override void ExitThreadCore()
        {
            hooks.Dispose();
            if (hotkey != null) hotkey.Dispose();
            mru.Dispose();
            tray.Visible = false;
            tray.Dispose();
            switcher.Dispose();
            menuHost.Dispose();
            base.ExitThreadCore();
        }
    }
}
