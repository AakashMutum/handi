using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// Usage: ui-tests.exe <work folder> <mode> [strip exe]
//   dump   print the controls of each kind of dialog
//   clicks real clicks on the strip: <strip exe> [count, 60 if left out]
//   app    a real program: <strip exe> <name> <exe> <arguments>
//   tray   pause, start with Windows and quit from the tray menu: <strip exe>
//   word   Word's Open and Insert Picture dialogs: <strip exe>
//   real   strip shows with the real folders
//   behave other dialogs, placement, focus, file type changes
internal static class UiTests
{
    static string work, down, shots;
    static Form back;
    static readonly uint Me = (uint)Process.GetCurrentProcess().Id;

    // ---- Windows ----
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h, EnumProc p, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern int GetDlgCtrlID(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int c, uint f);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] static extern void mouse_event(uint f, int x, int y, uint d, IntPtr e);
    [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr p, int kind);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int s);

    static string Class(IntPtr h) { var s = new StringBuilder(256); GetClassName(h, s, 256); return s.ToString(); }
    static string Title(IntPtr h) { var s = new StringBuilder(512); GetWindowText(h, s, 512); return s.ToString(); }
    static uint Pid(IntPtr h) { uint p; GetWindowThreadProcessId(h, out p); return p; }
    static Rectangle Frame(IntPtr h) { RECT r; if (DwmGetWindowAttribute(h, 9, out r, 16) != 0) GetWindowRect(h, out r); return Rectangle.FromLTRB(r.L, r.T, r.R, r.B); }
    static IntPtr FindTop(Func<IntPtr, bool> f)
    {
        IntPtr hit = IntPtr.Zero;
        EnumWindows((h, l) => { if (IsWindowVisible(h) && f(h)) { hit = h; return false; } return true; }, IntPtr.Zero);
        return hit;
    }
    static IntPtr MyDialog() { return FindTop(h => Class(h) == "#32770" && Pid(h) == Me); }
    static uint stripPid;
    static IntPtr Strip() { return FindTop(h => Pid(h) == stripPid && Title(h) == "handi"); }
    static bool WaitFor(Func<bool> f, int ms) { var w = Stopwatch.StartNew(); while (w.ElapsedMilliseconds < ms) { if (f()) return true; Thread.Sleep(4); } return f(); }

    // ---- Shell dialogs, used directly so nothing is added to Recent items ----
    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem
    {
        void BindToHandler(IntPtr b, ref Guid h, ref Guid i, out IntPtr p);
        void GetParent(out IShellItem i);
        void GetDisplayName(uint n, [MarshalAs(UnmanagedType.LPWStr)] out string s);
        void GetAttributes(uint m, out uint a);
        void Compare(IShellItem i, uint h, out int o);
    }
    [ComImport, Guid("b63ea76d-1f85-456f-a19c-48159efa858b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemArray
    {
        void BindToHandler(IntPtr b, ref Guid h, ref Guid i, out IntPtr p);
        void GetPropertyStore(int f, ref Guid i, out IntPtr p);
        void GetPropertyDescriptionList(IntPtr k, ref Guid i, out IntPtr p);
        void GetAttributes(int f, uint m, out uint a);
        void GetCount(out uint n);
        void GetItemAt(uint n, out IShellItem i);
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Spec { [MarshalAs(UnmanagedType.LPWStr)] public string Name; [MarshalAs(UnmanagedType.LPWStr)] public string Pattern; }
    [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileDialog
    {
        [PreserveSig] int Show(IntPtr owner);
        void SetFileTypes(uint n, [MarshalAs(UnmanagedType.LPArray)] Spec[] s);
        void SetFileTypeIndex(uint i);
        void GetFileTypeIndex(out uint i);
        void Advise(IntPtr e, out uint c);
        void Unadvise(uint c);
        void SetOptions(uint o);
        void GetOptions(out uint o);
        void SetDefaultFolder(IShellItem i);
        void SetFolder(IShellItem i);
        void GetFolder(out IShellItem i);
        void GetCurrentSelection(out IShellItem i);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string s);
        void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string s);
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string s);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string s);
        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string s);
        void GetResult(out IShellItem i);
        void AddPlace(IShellItem i, int f);
        void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string s);
        void Close(int hr);
        void SetClientGuid(ref Guid g);
        void ClearClientData();
        void SetFilter(IntPtr f);
        void GetResults(out IShellItemArray a);
    }
    [ComImport, Guid("d57c7288-d4ad-4768-be02-9d969532d960"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IOpenMarker { }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHCreateItemFromParsingName(string p, IntPtr c, [MarshalAs(UnmanagedType.LPStruct)] Guid i, out IShellItem o);

    sealed class Outcome { public bool Done; public int Hr; public string[] Paths = new string[0]; public string Error; }

    // kind: open, multi, images, save, folder, oldopen, oldsave
    static Outcome Open(string kind)
    {
        var o = new Outcome();
        back.BeginInvoke((Action)(() =>
        {
            try
            {
                if (kind.StartsWith("old"))
                {
                    FileDialog f = kind == "oldopen" ? (FileDialog)new OpenFileDialog() : new SaveFileDialog();
                    f.AutoUpgradeEnabled = false; f.InitialDirectory = work; f.Title = "Strip test";
                    o.Hr = f.ShowDialog(back) == DialogResult.OK ? 0 : 1; o.Paths = f.FileNames; f.Dispose();
                    return;
                }
                bool save = kind == "save";
                Type t = Type.GetTypeFromCLSID(new Guid(save ? "C0B4E2F3-BA21-4773-8DBA-335EC946EB8B" : "DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7"));
                object com = Activator.CreateInstance(t);
                var d = (IFileDialog)com;
                Guid own = new Guid("6f0c2a51-8a0e-4a6e-9c1e-51d2f8a7b301");
                d.SetClientGuid(ref own);
                uint opt; d.GetOptions(out opt);
                opt |= 0x02000000 | 0x40; // no Recent items, file system only
                if (kind == "multi") opt |= 0x200;
                if (kind == "folder") opt |= 0x20;
                d.SetOptions(opt);
                if (kind == "images") d.SetFileTypes(2, new[] { new Spec { Name = "Pictures (*.png;*.jpg)", Pattern = "*.png;*.jpg" }, new Spec { Name = "Everything (*.*)", Pattern = "*.*" } });
                else if (kind != "folder") d.SetFileTypes(1, new[] { new Spec { Name = "All files (*.*)", Pattern = "*.*" } });
                IShellItem dir; SHCreateItemFromParsingName(work, IntPtr.Zero, typeof(IShellItem).GUID, out dir);
                d.SetFolder(dir);
                d.SetTitle("Strip test");
                o.Hr = d.Show(back.Handle);
                if (o.Hr == 0)
                {
                    if (kind == "save" || kind == "folder") { IShellItem i; string s; d.GetResult(out i); i.GetDisplayName(0x80058000, out s); o.Paths = new[] { s }; }
                    else
                    {
                        IntPtr unk = Marshal.GetIUnknownForObject(com), p; Guid iid = typeof(IOpenMarker).GUID;
                        Marshal.QueryInterface(unk, ref iid, out p);
                        // GetResults is slot 27 of IFileOpenDialog, right after the IFileDialog methods.
                        IntPtr fn = Marshal.ReadIntPtr(Marshal.ReadIntPtr(p), 27 * IntPtr.Size), arr;
                        ((GetResultsFn)Marshal.GetDelegateForFunctionPointer(fn, typeof(GetResultsFn)))(p, out arr);
                        var a = (IShellItemArray)Marshal.GetObjectForIUnknown(arr);
                        uint n; a.GetCount(out n);
                        var l = new List<string>();
                        for (uint k = 0; k < n; k++) { IShellItem i; string s; a.GetItemAt(k, out i); i.GetDisplayName(0x80058000, out s); l.Add(s); }
                        o.Paths = l.ToArray();
                        Marshal.Release(arr); Marshal.Release(p); Marshal.Release(unk);
                    }
                }
                Marshal.FinalReleaseComObject(com);
            }
            catch (Exception e) { o.Error = e.ToString(); }
            finally { o.Done = true; }
        }));
        return o;
    }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetResultsFn(IntPtr self, out IntPtr array);

    static void Cancel(Outcome o)
    {
        for (int i = 0; i < 5 && !o.Done; i++)
        {
            IntPtr d = MyDialog();
            if (d != IntPtr.Zero) PostMessage(d, 0x111, new IntPtr(2), IntPtr.Zero);
            WaitFor(() => o.Done, 1500);
        }
    }

    // Clicks only if the point really belongs to the expected window.
    static bool Click(Point p, IntPtr expected)
    {
        POINT old; GetCursorPos(out old);
        SetCursorPos(p.X, p.Y);
        Thread.Sleep(25);
        IntPtr at = GetAncestor(WindowFromPoint(new POINT { X = p.X, Y = p.Y }), 2);
        if (at != expected) { SetCursorPos(old.X, old.Y); return false; }
        mouse_event(2, 0, 0, 0, IntPtr.Zero); Thread.Sleep(15); mouse_event(4, 0, 0, 0, IntPtr.Zero);
        Thread.Sleep(10);
        SetCursorPos(old.X, old.Y);
        return true;
    }
    static Point Row(IntPtr strip, int i, int n)
    {
        Rectangle r = Frame(strip);
        return r.Width > r.Height * 2 ? new Point(r.Left + (int)(r.Width * (i + .5) / n), r.Top + r.Height / 2)
                                  : new Point(r.Left + r.Width / 2, r.Top + (int)(r.Height * (i + .5) / n));
    }
    static void Shot(string name, params IntPtr[] windows)
    {
        Rectangle r = windows.Select(Frame).Aggregate(Rectangle.Union);
        r.Inflate(10, 10); r.Intersect(back.Bounds);
        using (var b = new Bitmap(r.Width, r.Height))
        {
            using (var g = Graphics.FromImage(b))
            {
                g.CopyFromScreen(r.Location, Point.Empty, r.Size);
                // Cover the side pane, it lists private folders.
                foreach (IntPtr w in windows)
                    EnumChildWindows(w, (h, l) =>
                    {
                        if (Class(h) != "SHELLDLL_DefView") return true;
                        Rectangle d = Frame(w); RECT v; GetWindowRect(h, out v);
                        g.FillRectangle(Brushes.DimGray, d.Left - r.Left, v.T - r.Top - 4, v.L - d.Left, d.Bottom - v.T);
                        return true;
                    }, IntPtr.Zero);
            }
            b.Save(Path.Combine(Path.GetDirectoryName(work), "shots-" + name + ".png"), ImageFormat.Png);
        }
    }

    static List<string> expected = new List<string>();
    static void MakeFiles()
    {
        down = Path.Combine(work, "Downloads"); shots = Path.Combine(work, "Screenshots");
        Directory.CreateDirectory(down); Directory.CreateDirectory(shots);
        var newest = new[] {
            Path.Combine(shots, "Screenshot 2026-12-26 021500.png"),
            Path.Combine(down, "invoice (3), final & signed.pdf"),
            Path.Combine(down, "r\u00e9sum\u00e9 \u0928\u092e\u0938\u094d\u0924\u0947 \u65e5\u672c.docx"),
            Path.Combine(down, "holiday photo.jpg"),
            Path.Combine(down, "a very long file name that will not fit in the strip because it keeps going on.txt"),
            Path.Combine(shots, "Screenshot 2026-12-25 101112.png"),
            Path.Combine(down, "older.zip"),
            Path.Combine(shots, "Screenshot older.png") };
        double[] minutes = { 0.2, 7, 64, 300, 1600, 4000, 9000, 9900 };
        for (int i = 0; i < newest.Length; i++)
        {
            string e = Path.GetExtension(newest[i]);
            if (e == ".png" || e == ".jpg")
                using (var b = new Bitmap(1200, 800)) using (var g = Graphics.FromImage(b))
                using (var br = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 0, 1200, 800), i % 2 == 0 ? Color.SteelBlue : Color.Orange, i % 2 == 0 ? Color.MediumSeaGreen : Color.Crimson, 45f))
                { g.FillRectangle(br, 0, 0, 1200, 800); g.FillEllipse(Brushes.White, 450, 250, 300, 300); b.Save(newest[i], e == ".png" ? ImageFormat.Png : ImageFormat.Jpeg); }
            else File.WriteAllText(newest[i], "test file " + i);
            DateTime t = DateTime.UtcNow.AddMinutes(-minutes[i]);
            File.SetCreationTimeUtc(newest[i], t); File.SetLastWriteTimeUtc(newest[i], t);
        }
        foreach (string s in new[] { "busy.crdownload", "busy.part", "busy.tmp", "hidden.txt" }) { File.Delete(Path.Combine(down, s)); File.WriteAllText(Path.Combine(down, s), "x"); }
        File.SetAttributes(Path.Combine(down, "hidden.txt"), FileAttributes.Hidden);
        expected = newest.ToList();
    }

    static void Dump(string kind)
    {
        var o = Open(kind);
        WaitFor(() => MyDialog() != IntPtr.Zero, 5000); Thread.Sleep(1200);
        IntPtr d = MyDialog();
        Console.WriteLine("== " + kind + " " + Frame(d));
        EnumChildWindows(d, (h, l) =>
        {
            string c = Class(h); int id = GetDlgCtrlID(h);
            if (c == "Edit" || c == "Button" || c.StartsWith("ComboBox") || c == "DUIViewWndClassName" || c == "SHELLDLL_DefView" || c == "FileNameControlHost" || c == "AppControlHost")
                Console.WriteLine("  {0} id={1} visible={2} parent={3}:{4}", c, id, IsWindowVisible(h), Class(GetParent(h)), GetDlgCtrlID(GetParent(h)));
            return true;
        }, IntPtr.Zero);
        Cancel(o);
        Console.WriteLine("  closed=" + o.Done + " " + o.Error);
    }

    static int fails;
    static void Check(string name, bool ok, string extra)
    {
        if (!ok) fails++;
        Console.WriteLine((ok ? "PASS " : "FAIL ") + name + (string.IsNullOrEmpty(extra) ? "" : "  " + extra));
    }

    static void Run(string exe, string mode, int count)
    {
        var app = Process.Start(new ProcessStartInfo(exe, "--watch \"" + down + "\" --watch \"" + shots + "\"") { UseShellExecute = false });
        stripPid = (uint)app.Id;
        try
        {
            app.WaitForInputIdle(5000); Thread.Sleep(1500);
            app.Refresh();
            Console.WriteLine("idle before use: private {0:N1} MB, working set {1:N1} MB", app.PrivateMemorySize64 / 1048576.0, app.WorkingSet64 / 1048576.0);
            if (mode == "clicks") Clicks(count, app); else Behaviour(app);
            Thread.Sleep(4000);
            app.Refresh(); TimeSpan c0 = app.TotalProcessorTime; Thread.Sleep(5000); app.Refresh();
            Console.WriteLine("idle after use: private {0:N1} MB, working set {1:N1} MB, handles {2}, cpu in 5 s {3:N0} ms", app.PrivateMemorySize64 / 1048576.0, app.WorkingSet64 / 1048576.0, app.HandleCount, (app.TotalProcessorTime - c0).TotalMilliseconds);
            Check("strip still running", !app.HasExited, "");
        }
        finally { if (!app.HasExited) { app.Kill(); app.WaitForExit(3000); } }
        Console.WriteLine("failed checks: " + fails);
    }

    static void Clicks(int count, Process app)
    {
        int good = 0, wrong = 0, cancelled = 0, freeze = 0, noStrip = 0, blocked = 0, focus = 0;
        var toStrip = new List<double>(); var toClose = new List<double>();
        for (int n = 0; n < count; n++)
        {
            if (n > 0 && n % 25 == 0)
            {
                app.Refresh();
                Console.WriteLine("after {0} dialogs: private {1:N1} MB, handles {2}, gdi {3}, user {4}", n, app.PrivateMemorySize64 / 1048576.0, app.HandleCount, GetGuiResources(app.Handle, 0), GetGuiResources(app.Handle, 1));
            }
            string kind = new[] { "open", "multi", "images" }[n % 3];
            var list = kind == "images" ? expected.Where(p => p.EndsWith(".png") || p.EndsWith(".jpg")).Take(6).ToList() : expected.Take(6).ToList();
            int row = (n / 3) % list.Count;
            var o = Open(kind);
            IntPtr d = IntPtr.Zero, s = IntPtr.Zero;
            if (!WaitFor(() => (d = MyDialog()) != IntPtr.Zero, 8000)) { freeze++; Console.WriteLine(n + " no dialog " + o.Error); Cancel(o); continue; }
            var w = Stopwatch.StartNew();
            if (!WaitFor(() => (s = Strip()) != IntPtr.Zero, 4000)) { noStrip++; Console.WriteLine(n + " " + kind + " no strip"); Cancel(o); continue; }
            toStrip.Add(w.Elapsed.TotalMilliseconds);
            Thread.Sleep(n % 2 == 0 ? 60 : 500); // both fast and unhurried clicks
            if (n < 3) { Thread.Sleep(900); Shot("test-" + kind, d, s); }
            if (GetForegroundWindow() != d) focus++;
            s = Strip();
            if (s == IntPtr.Zero || !Click(Row(s, row, list.Count), s)) { blocked++; Console.WriteLine(n + " click blocked, another window at that point"); Cancel(o); continue; }
            w.Restart();
            if (!WaitFor(() => o.Done, 5000)) { freeze++; Console.WriteLine(n + " " + kind + " row " + row + " dialog did not close"); Shot("stuck-" + n, d); Cancel(o); continue; }
            toClose.Add(w.Elapsed.TotalMilliseconds);
            if (w.ElapsedMilliseconds > 500) Console.WriteLine(n + " " + kind + " slow close " + w.ElapsedMilliseconds + " ms, " + Path.GetExtension(list[row]));
            if (o.Error != null) { wrong++; Console.WriteLine(n + " " + o.Error); }
            else if (o.Hr != 0) { cancelled++; Console.WriteLine(n + " cancelled"); }
            else if (o.Paths.Length == 1 && string.Equals(o.Paths[0], list[row], StringComparison.OrdinalIgnoreCase)) good++;
            else { wrong++; Console.WriteLine(n + " wrong: " + string.Join("|", o.Paths)); }
            if (!WaitFor(() => Strip() == IntPtr.Zero, 1000)) Check("strip gone after dialog " + n, false, "");
        }
        toStrip.Sort(); toClose.Sort();
        Console.WriteLine("clicks {0}: first click ok {1}, wrong {2}, cancelled {3}, did not close {4}, no strip {5}, click blocked {6}, dialog not in front {7}", count, good, wrong, cancelled, freeze, noStrip, blocked, focus);
        if (toStrip.Count > 0) Console.WriteLine("dialog to strip ms: median {0:N0}, p95 {1:N0}, max {2:N0}", toStrip[toStrip.Count / 2], toStrip[(int)(toStrip.Count * .95)], toStrip.Last());
        if (toClose.Count > 0) Console.WriteLine("click to closed ms: median {0:N0}, max {1:N0}", toClose[toClose.Count / 2], toClose.Last());
        if (good != count) fails++;
    }

    // ---- Tray menu ----
    [DllImport("user32.dll")] static extern bool GetMenuItemRect(IntPtr h, IntPtr menu, uint i, out RECT r);

    // Asks the tray icon for its menu the way the taskbar does, then clicks the item.
    static void TrayClick(uint item)
    {
        EnumWindows((h, l) => { if (Pid(h) == stripPid && !IsWindowVisible(h)) PostMessage(h, 0x800, IntPtr.Zero, new IntPtr(0x205)); return true; }, IntPtr.Zero);
        IntPtr m = IntPtr.Zero; RECT r = new RECT();
        bool open = WaitFor(() => (m = FindTop(h => Pid(h) == stripPid && Class(h) == "#32768")) != IntPtr.Zero, 3000);
        Thread.Sleep(300);
        open = open && GetMenuItemRect(IntPtr.Zero, SendMessage(m, 0x1E1, IntPtr.Zero, IntPtr.Zero), item, out r) && Click(new Point((r.L + r.R) / 2, (r.T + r.B) / 2), m);
        if (!open) Check("tray menu item " + item, false, "could not click it");
        WaitFor(() => !IsWindow(m), 1500); Thread.Sleep(200);
    }

    static object RunValue() { return Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run", "handi", null); }

    static void Tray(string exe)
    {
        if (RunValue() != null) { Check("no start entry before the test", false, "left alone, remove it first"); return; }
        var app = Process.Start(new ProcessStartInfo(exe, "--watch \"" + down + "\"") { UseShellExecute = false });
        stripPid = (uint)app.Id;
        try
        {
            app.WaitForInputIdle(5000); Thread.Sleep(800);
            TrayClick(0);
            var o = Open("open"); WaitFor(() => MyDialog() != IntPtr.Zero, 8000);
            Check("paused: no strip", !WaitFor(() => Strip() != IntPtr.Zero, 2500), "");
            TrayClick(0);
            Check("resumed: strip on the dialog that is already open", WaitFor(() => Strip() != IntPtr.Zero, 2500), "");
            TrayClick(0);
            Check("paused again: strip goes away, dialog stays", WaitFor(() => Strip() == IntPtr.Zero, 1500) && MyDialog() != IntPtr.Zero, "");
            TrayClick(0);
            Cancel(o);
            TrayClick(1);
            Check("start with Windows on", ("\"" + exe + "\"").Equals(RunValue()), "");
            TrayClick(1);
            Check("start with Windows off again", RunValue() == null, "");
            TrayClick(2);
            Check("quit ends the program", app.WaitForExit(3000) && app.ExitCode == 0, "");
        }
        finally { if (!app.HasExited) { app.Kill(); app.WaitForExit(3000); } }
    }

    // ---- Real apps ----
    static IntPtr DialogOf(IntPtr owner) { return FindTop(h => Class(h) == "#32770" && GetWindow(h, 4) == owner); }
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint c);

    static void RealApp(string name, string exe, string args, string extra)
    {
        var strip = Process.Start(new ProcessStartInfo(extra, "--watch \"" + down + "\" --watch \"" + shots + "\"") { UseShellExecute = false });
        stripPid = (uint)strip.Id;
        var p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false });
        uint pid = (uint)p.Id;
        IntPtr main = IntPtr.Zero;
        try
        {
            bool browser = name != "notepad";
            WaitFor(() => (main = FindTop(h => Pid(h) == pid && (browser ? Title(h).StartsWith("READY") : Class(h) == "Notepad"))) != IntPtr.Zero, 20000);
            if (main == IntPtr.Zero) { Check(name + " opened", false, ""); return; }
            Thread.Sleep(browser ? 1500 : 300);
            // With file extensions hidden, browsers leave the patterns out of the file type box and the strip shows every type.
            bool typesHidden = Equals(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt", 1), 1);
            Console.WriteLine("file extensions hidden: " + typesHidden);
            int good = 0, tries = browser ? 6 : 3; var ms = new List<double>();
            for (int n = 0; n < tries; n++)
            {
                // The page has three bands: any file, several files, pictures only.
                int band = n % 3;
                var list = !browser ? expected.Where(f => f.EndsWith(".txt")).ToList()
                    : band == 2 && !typesHidden ? expected.Where(f => f.EndsWith(".png") || f.EndsWith(".jpg")).ToList() : expected.Take(6).ToList();
                int row = n % list.Count;
                Rectangle r = Frame(main);
                if (browser)
                {
                    int top = r.Top + 200, height = r.Bottom - 40 - top;
                    if (!Click(new Point(r.Left + r.Width / 2, top + height * (band * 2 + 1) / 6), main)) { Console.WriteLine(name + " page click blocked"); continue; }
                }
                else
                {
                    PostMessage(main, 0x111, new IntPtr(1), IntPtr.Zero); // New, so an old title cannot count
                    WaitFor(() => Title(main).StartsWith("Untitled"), 2000);
                    PostMessage(main, 0x111, new IntPtr(2), IntPtr.Zero);
                }
                IntPtr d = IntPtr.Zero, s = IntPtr.Zero;
                if (!WaitFor(() => (d = DialogOf(main)) != IntPtr.Zero, 8000)) { Console.WriteLine(name + " " + n + " no dialog, title " + Title(main)); continue; }
                var w = Stopwatch.StartNew();
                if (!WaitFor(() => (s = Strip()) != IntPtr.Zero, 4000)) { Console.WriteLine(name + " " + n + " no strip"); PostMessage(d, 0x111, new IntPtr(2), IntPtr.Zero); WaitFor(() => !IsWindow(d), 2000); continue; }
                ms.Add(w.Elapsed.TotalMilliseconds);
                Thread.Sleep(n == 0 || n == 2 ? 1200 : 300);
                if (n == 0 || n == 2) Shot(name + "-" + n, d, s);
                s = Strip();
                if (s == IntPtr.Zero || !Click(Row(s, row, list.Count), s)) { Console.WriteLine(name + " " + n + " click blocked"); PostMessage(d, 0x111, new IntPtr(2), IntPtr.Zero); WaitFor(() => !IsWindow(d), 2000); continue; }
                string want = Path.GetFileName(list[row]);
                bool ok = WaitFor(() => browser ? Title(main).StartsWith("READY " + (n + 1) + " " + want.Substring(0, Math.Min(20, want.Length))) : Title(main).Contains(Path.GetFileNameWithoutExtension(want)), 4000);
                if (ok) good++; else Console.WriteLine(name + " " + n + " wanted " + want + ", title " + Title(main));
                WaitFor(() => !IsWindow(d) || !IsWindowVisible(d), 3000);
                Thread.Sleep(300);
            }
            Check(name, good == tries, good + "/" + tries + " first clicks, strip after " + string.Join(", ", ms.Select(x => x.ToString("N0"))) + " ms");
        }
        finally
        {
            if (main != IntPtr.Zero) PostMessage(main, 0x10, IntPtr.Zero, IntPtr.Zero);
            if (!p.WaitForExit(6000)) { Console.WriteLine(name + " had to be ended"); p.Kill(); }
            strip.Kill(); strip.WaitForExit(3000);
        }
    }

    // ---- Word ----
    static object Get(object o, string name, params object[] args) { return o.GetType().InvokeMember(name, System.Reflection.BindingFlags.GetProperty | System.Reflection.BindingFlags.InvokeMethod, null, o, args); }
    static void Set(object o, string name, object value) { o.GetType().InvokeMember(name, System.Reflection.BindingFlags.SetProperty, null, o, new[] { value }); }

    // Word's own Open and Insert Picture dialogs. Needs Word installed and not running.
    static void Word(string exe)
    {
        if (Process.GetProcessesByName("WINWORD").Length > 0) { Check("Word is closed before the test", false, ""); return; }
        string doc = Path.Combine(down, "handi word test.docx");
        var strip = Process.Start(new ProcessStartInfo(exe, "--watch \"" + down + "\" --watch \"" + shots + "\"") { UseShellExecute = false });
        stripPid = (uint)strip.Id;
        object word = Activator.CreateInstance(Type.GetTypeFromProgID("Word.Application"));
        try
        {
            Set(word, "Visible", true); Set(word, "DisplayAlerts", 0);
            object docs = Get(word, "Documents"), missing = Type.Missing, d1 = Get(docs, "Add");
            if (File.Exists(doc)) File.Delete(doc);
            Get(d1, "SaveAs2", doc, 16, missing, missing, false); // not in Word's recent list
            Get(d1, "Close", 0);
            foreach (int dialog in new[] { 80, 163 }) // Open, Insert Picture
            {
                string name = dialog == 80 ? "Word Open" : "Word Insert Picture";
                if (dialog == 163)
                {
                    // Browse dialogs can list every type, so make sure the newest file is a picture.
                    Get(Get(word, "ActiveDocument"), "Close", 0);
                    File.SetCreationTimeUtc(doc, DateTime.UtcNow.AddDays(-30)); File.SetLastWriteTimeUtc(doc, DateTime.UtcNow.AddDays(-30));
                    Get(docs, "Add");
                }
                Get(word, "Activate");
                bool shown = false, clicked = false; double ms = 0;
                var t = new Thread(() =>
                {
                    IntPtr d = IntPtr.Zero, s = IntPtr.Zero;
                    if (!WaitFor(() => (d = FindTop(h => Class(h) == "#32770" && Process.GetProcessById((int)Pid(h)).ProcessName == "WINWORD")) != IntPtr.Zero, 15000)) return;
                    SetForegroundWindow(d); // Word was started from here, so its windows open behind the backdrop
                    var w = Stopwatch.StartNew();
                    shown = WaitFor(() => (s = Strip()) != IntPtr.Zero, 5000); ms = w.Elapsed.TotalMilliseconds;
                    Thread.Sleep(1200);
                    if (shown) { Rectangle r = Frame(s); clicked = Click(new Point(r.Left + r.Width / 2, r.Top + 30), s); }
                    if (!WaitFor(() => !IsWindow(d) || !IsWindowVisible(d), 5000)) { clicked = false; PostMessage(d, 0x111, new IntPtr(2), IntPtr.Zero); }
                });
                t.IsBackground = true; t.Start();
                Get(Get(word, "Dialogs", dialog), "Show");
                t.Join(20000);
                object active = (int)Get(docs, "Count") > 0 ? Get(word, "ActiveDocument") : null;
                bool right = active != null && (dialog == 80 ? string.Equals((string)Get(active, "FullName"), doc, StringComparison.OrdinalIgnoreCase)
                    : (int)Get(Get(active, "InlineShapes"), "Count") == 1);
                Check(name, shown && clicked && right, "strip after " + ms.ToString("N0") + " ms, clicked " + clicked + ", right file " + right);
            }
            object recent = Get(word, "RecentFiles");
            for (int i = (int)Get(recent, "Count"); i > 0; i--)
            {
                object r = Get(recent, "Item", i);
                if ((string)Get(r, "Name") == Path.GetFileName(doc)) Get(r, "Delete");
            }
        }
        finally
        {
            Get(word, "Quit", 0); Marshal.FinalReleaseComObject(word);
            strip.Kill(); strip.WaitForExit(3000);
            File.Delete(doc);
        }
    }

    // Uses the real folders. Only checks that the strip shows, nothing is clicked or captured.
    static void RealFolders(string exe)
    {
        var app = Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false }); stripPid = (uint)app.Id;
        try
        {
            app.WaitForInputIdle(5000); Thread.Sleep(500);
            var o = Open("open");
            bool seen = WaitFor(() => Strip() != IntPtr.Zero, 5000);
            Check("strip shows with the real Downloads and Screenshots folders", seen, seen ? "height " + Frame(Strip()).Height : "");
            Cancel(o);
        }
        finally { app.Kill(); app.WaitForExit(3000); }
    }

    static void Behaviour(Process app)
    {
        foreach (string kind in new[] { "save", "folder", "oldopen", "oldsave" })
        {
            var o = Open(kind);
            bool dlg = WaitFor(() => MyDialog() != IntPtr.Zero, 8000);
            bool seen = WaitFor(() => Strip() != IntPtr.Zero, 4500);
            Check("no strip on " + kind, dlg && !seen, dlg ? "" : "dialog never appeared");
            Cancel(o);
        }
        {
            var o = Open("open"); IntPtr d = IntPtr.Zero;
            WaitFor(() => (d = MyDialog()) != IntPtr.Zero && Strip() != IntPtr.Zero, 5000); Thread.Sleep(400);
            Rectangle area = Screen.FromHandle(d).WorkingArea;
            string[] names = { "left", "right edge", "wide", "full screen" };
            Rectangle[] spots = { new Rectangle(area.Left + 20, area.Top + 40, 900, 620), new Rectangle(area.Right - 920, area.Top + 40, 900, 620), new Rectangle(area.Left + 20, area.Top + 20, area.Width - 40, area.Height - 200), area };
            for (int i = 0; i < 4; i++)
            {
                SetWindowPos(d, IntPtr.Zero, spots[i].X, spots[i].Y, spots[i].Width, spots[i].Height, 0x14);
                Thread.Sleep(700);
                IntPtr s = Strip(); Rectangle f = Frame(d);
                if (i == 3) { Check("no overlap: strip hides when dialog is " + names[i], s == IntPtr.Zero, f.ToString()); continue; }
                Rectangle r = s == IntPtr.Zero ? Rectangle.Empty : Frame(s);
                Check("follows dialog, " + names[i], s != IntPtr.Zero && !r.IntersectsWith(f) && area.Contains(r), "dialog " + f + " strip " + r);
                if (s != IntPtr.Zero) Shot("place-" + i, d, s);
            }
            SetWindowPos(d, IntPtr.Zero, spots[0].X, spots[0].Y, spots[0].Width, spots[0].Height, 0x14);
            Check("strip returns after full screen", WaitFor(() => Strip() != IntPtr.Zero, 1500), "");
            Check("dialog keeps focus", GetForegroundWindow() == d, "");
            Cancel(o);
            Check("cancel by user still works", o.Done && o.Hr != 0, "");
            Check("strip gone after cancel", WaitFor(() => Strip() == IntPtr.Zero, 1000), "");
        }
        {
            var o = Open("images"); IntPtr d = IntPtr.Zero, s = IntPtr.Zero;
            WaitFor(() => (d = MyDialog()) != IntPtr.Zero && (s = Strip()) != IntPtr.Zero, 5000);
            SetWindowPos(d, IntPtr.Zero, 10, 10, 680, 480, 0x14); // narrow, so the strip is a column on small screens too
            Thread.Sleep(900);
            int h1 = Frame(s).Height;
            IntPtr combo = IntPtr.Zero;
            EnumChildWindows(d, (h, l) => { if (GetDlgCtrlID(h) == 1136 && Class(h) == "ComboBox") combo = h; return true; }, IntPtr.Zero);
            SendMessage(combo, 0x14E, new IntPtr(1), IntPtr.Zero);
            PostMessage(GetParent(combo), 0x111, new IntPtr(1136 | 1 << 16), combo);
            Thread.Sleep(1500);
            int h2 = Frame(Strip()).Height;
            Check("list follows file type change", h2 > h1, h1 + " -> " + h2);
            Cancel(o);
        }
    }

    [STAThread]
    static void Main(string[] a)
    {
        Console.OutputEncoding = Encoding.UTF8;
        work = Path.GetFullPath(a[0]);
        MakeFiles();
        Rectangle wa = Screen.PrimaryScreen.Bounds;
        back = new Form { Text = "Strip test backdrop", FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, Bounds = wa, BackColor = Color.FromArgb(120, 130, 140), ShowInTaskbar = false, TopMost = true };
        int code = 0;
        back.Shown += delegate
        {
            var t = new Thread(() =>
            {
                try
                {
                    Thread.Sleep(500);
                    IntPtr h = IntPtr.Zero; back.Invoke((Action)(() => h = back.Handle));
                    Click(new Point(wa.Width / 2, wa.Height / 2), h);
                    Thread.Sleep(200);
                    back.Invoke((Action)(() => back.TopMost = false));
                    Console.WriteLine("backdrop in front: " + (GetForegroundWindow() == h));
                    if (a[1] == "dump") foreach (string k in new[] { "open", "multi", "save", "folder", "oldopen", "oldsave" }) Dump(k);
                    else if (a[1] == "app") RealApp(a[3], a[4], a.Length > 5 ? a[5] : "", Path.GetFullPath(a[2]));
                    else if (a[1] == "tray") Tray(Path.GetFullPath(a[2]));
                    else if (a[1] == "word") Word(Path.GetFullPath(a[2]));
                    else if (a[1] == "real") RealFolders(Path.GetFullPath(a[2]));
                    else Run(Path.GetFullPath(a[2]), a[1], a.Length > 3 ? int.Parse(a[3]) : 60);
                }
                catch (Exception e) { Console.WriteLine(e); code = 2; }
                back.BeginInvoke((Action)(() => back.Close()));
            });
            t.IsBackground = true; t.Start();
        };
        Application.Run(back);
        Environment.Exit(code != 0 ? code : fails > 0 ? 1 : 0);
    }
}
