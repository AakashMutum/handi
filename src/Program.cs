using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("handi")]
[assembly: AssemblyProduct("handi")]
[assembly: AssemblyVersion("0.1.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace Handi
{
    // Problems are written next to the program. File names are never logged.
    internal static class Log
    {
        private static readonly object Gate = new object();

        public static void Write(string line)
        {
            try
            {
                lock (Gate)
                    File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "handi.log"),
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + line + Environment.NewLine);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    internal sealed class App : ApplicationContext
    {
        private readonly List<string> folders;
        private readonly Dictionary<IntPtr, Tracker> trackers = new Dictionary<IntPtr, Tracker>();
        private readonly Native.WinEventProc onEvent; // Kept alive for the hooks.
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly MenuItem pause;
        private IntPtr showHook, frontHook;

        public App(List<string> folders)
        {
            this.folders = folders;
            onEvent = OnEvent;
            pause = new MenuItem("Pause", delegate { SetPaused(!pause.Checked); });
            tray.ContextMenu = new ContextMenu(new MenuItem[] { pause, new MenuItem("Quit", delegate { ExitThread(); }) });
            tray.Icon = MakeIcon();
            tray.Visible = true;
            SetPaused(false);
        }

        private void SetPaused(bool paused)
        {
            pause.Checked = paused;
            tray.Text = paused ? "handi (paused)" : "handi";
            if (paused) { Unhook(); CloseAll(); return; }
            showHook = Native.SetWinEventHook(Native.EVENT_OBJECT_DESTROY, Native.EVENT_OBJECT_HIDE, IntPtr.Zero, onEvent, 0, 0, 2);
            frontHook = Native.SetWinEventHook(Native.EVENT_SYSTEM_FOREGROUND, Native.EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, onEvent, 0, 0, 2);
            if (showHook == IntPtr.Zero) Log.Write("Could not listen for dialogs.");
            Native.EnumWindows(delegate(IntPtr h, IntPtr l) { if (Native.IsWindowVisible(h)) Track(h); return true; }, IntPtr.Zero);
        }

        private void Unhook()
        {
            if (showHook != IntPtr.Zero) Native.UnhookWinEvent(showHook);
            if (frontHook != IntPtr.Zero) Native.UnhookWinEvent(frontHook);
            showHook = frontHook = IntPtr.Zero;
        }

        private void CloseAll()
        {
            foreach (Tracker t in new List<Tracker>(trackers.Values)) t.Dispose();
            trackers.Clear();
        }

        private void OnEvent(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            if (evt == Native.EVENT_SYSTEM_FOREGROUND)
            {
                foreach (Tracker t in trackers.Values) t.Place();
                return;
            }
            if (idObject != 0 || idChild != 0 || hwnd == IntPtr.Zero) return;
            Tracker known;
            if (trackers.TryGetValue(hwnd, out known))
            {
                if (evt == Native.EVENT_OBJECT_DESTROY) Remove(known);
                else known.Place();
            }
            else if (evt == Native.EVENT_OBJECT_SHOW) Track(hwnd);
        }

        private void Track(IntPtr hwnd)
        {
            if (trackers.ContainsKey(hwnd) || Native.ClassOf(hwnd) != "#32770") return;
            Tracker t = new Tracker(hwnd, folders);
            t.Finished += Remove;
            trackers.Add(hwnd, t);
            t.Start();
        }

        private void Remove(Tracker t)
        {
            trackers.Remove(t.Window);
            t.Dispose();
        }

        private static Icon MakeIcon()
        {
            int s = SystemInformation.SmallIconSize.Width;
            using (Bitmap b = new Bitmap(s, s))
            {
                using (Graphics g = Graphics.FromImage(b))
                using (SolidBrush blue = new SolidBrush(Color.FromArgb(0, 120, 212)))
                {
                    float u = s / 16f;
                    g.FillRectangle(blue, 1 * u, 1 * u, 14 * u, 14 * u);
                    for (int i = 0; i < 3; i++)
                    {
                        g.FillRectangle(Brushes.White, 3 * u, (3 + i * 4) * u, 2 * u, 2 * u);
                        g.FillRectangle(Brushes.White, 7 * u, (3 + i * 4) * u, 6 * u, 2 * u);
                    }
                }
                IntPtr h = b.GetHicon();
                try { using (Icon i = Icon.FromHandle(h)) return (Icon)i.Clone(); }
                finally { Native.DestroyIcon(h); }
            }
        }

        protected override void ExitThreadCore()
        {
            Unhook();
            CloseAll();
            tray.Visible = false;
            tray.Dispose();
            base.ExitThreadCore();
        }
    }

    internal static class Program
    {
        // Optional: --watch <folder>, may be repeated. Replaces Downloads and Screenshots.
        [STAThread]
        private static void Main(string[] args)
        {
            List<string> folders = new List<string>();
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "--watch") folders.Add(args[++i]);
            if (folders.Count == 0) folders = RecentFiles.DefaultFolders();
            bool first;
            using (Mutex one = new Mutex(true, "Handi.SingleInstance", out first))
            {
                if (!first) return;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { Log.Write("Unexpected error: " + e.Exception); };
                Application.Run(new App(folders));
            }
        }
    }
}
