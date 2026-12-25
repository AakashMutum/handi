using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace Handi
{
    // Looks after one dialog from the moment it appears until it closes.
    internal sealed class Tracker : IDisposable
    {
        private readonly IntPtr window;
        private readonly IList<string> folders;
        private readonly int started = Environment.TickCount;
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        private readonly Native.WinEventProc onMove; // Kept alive for the hook.
        private IntPtr moveHook;
        private OpenDialog dialog;
        private StripForm strip;
        private string filter;
        private int search;
        private bool disposed;

        public event Action<Tracker> Finished;
        public IntPtr Window { get { return window; } }

        public Tracker(IntPtr window, IList<string> folders)
        {
            this.window = window;
            this.folders = folders;
            onMove = OnMove;
            timer.Tick += delegate { Tick(); };
        }

        public void Start() { Tick(); }

        private void Finish()
        {
            if (!disposed && Finished != null) Finished(this);
        }

        private void Tick()
        {
            if (disposed) return;
            if (!Native.IsWindow(window)) { Finish(); return; }
            if (dialog == null) { Probe(); return; }
            string now = dialog.ReadFilter();
            if (now != filter) { filter = now; Search(); }
            Place();
        }

        // The controls are created a moment after the window, so look again until they are there.
        private void Probe()
        {
            ProbeResult result = OpenDialog.Probe(window, out dialog);
            int age = Environment.TickCount - started;
            if (result == ProbeResult.No || (result == ProbeResult.NotYet && age > 4000)) { Finish(); return; }
            if (result == ProbeResult.NotYet)
            {
                timer.Interval = age < 500 ? 15 : 100;
                timer.Start();
                return;
            }
            uint process;
            uint thread = Native.GetWindowThreadProcessId(window, out process);
            if (!Native.CanControl(process)) { Finish(); return; }
            strip = new StripForm();
            strip.Picked += OnPicked;
            IntPtr force = strip.Handle;
            moveHook = Native.SetWinEventHook(Native.EVENT_OBJECT_LOCATIONCHANGE, Native.EVENT_OBJECT_LOCATIONCHANGE, IntPtr.Zero, onMove, process, thread, 2);
            filter = dialog.ReadFilter();
            Search();
            timer.Interval = 500;
            timer.Start();
        }

        private void Search()
        {
            int id = ++search;
            string text = filter;
            float scale = Native.ScaleOf(window);
            int size = strip.PictureSize(scale);
            Thread t = new Thread(delegate()
            {
                try
                {
                    List<RecentFile> files = RecentFiles.Find(folders, text);
                    Post(delegate { if (id == search) ShowFiles(files); });
                    foreach (RecentFile f in files)
                    {
                        if (id != search || disposed) return;
                        RecentFile file = f;
                        Bitmap picture = Pictures.Load(file, size);
                        if (picture == null) continue;
                        if (!Post(delegate
                        {
                            if (disposed || id != search) { picture.Dispose(); return; }
                            file.Picture = picture;
                            strip.Invalidate();
                        })) picture.Dispose();
                    }
                }
                catch (Exception e) { Log.Write("Reading recent files failed: " + e.GetType().Name); }
            });
            t.IsBackground = true;
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
        }

        private bool Post(Action action)
        {
            try { strip.BeginInvoke(action); return true; }
            catch (InvalidOperationException) { return false; } // The strip closed in the meantime.
        }

        private void ShowFiles(List<RecentFile> files)
        {
            if (disposed) return;
            strip.SetFiles(files);
            strip.ApplyTheme();
            Place();
        }

        private void OnMove(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            if (hwnd == window && idObject == 0) Place();
        }

        public void Place()
        {
            if (disposed || strip == null) return;
            bool show = Native.IsWindowVisible(window) && !Native.IsIconic(window);
            if (show) show = strip.PlaceBeside(Native.FrameOf(window), Screen.FromHandle(window).WorkingArea, Native.ScaleOf(window));
            if (strip.Visible != show) strip.Visible = show;
            if (show) Stack();
        }

        // Keeps the strip just above the dialog, so other windows can still cover both.
        private void Stack()
        {
            IntPtr above = Native.GetWindow(window, 3);
            if (above == strip.Handle) return;
            Native.SetWindowPos(strip.Handle, above, 0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
        }

        private void OnPicked(RecentFile file)
        {
            strip.Busy = true;
            OpenDialog target = dialog;
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool ok = false;
                try { ok = File.Exists(file.Path) && target.Submit(file.Path); }
                catch (Exception e) { Log.Write("Click failed: " + e.GetType().Name); }
                if (!ok) Log.Write("Nothing was opened: the file is gone or the name box did not take the path.");
                Post(delegate
                {
                    if (disposed) return;
                    strip.Busy = false;
                    if (!ok) Search();
                });
            });
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            timer.Dispose();
            if (moveHook != IntPtr.Zero) Native.UnhookWinEvent(moveHook);
            if (strip != null) strip.Dispose();
        }
    }
}
