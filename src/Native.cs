using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Handi
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct RECT
    {
        public int Left, Top, Right, Bottom;
        public int Width { get { return Right - Left; } }
        public int Height { get { return Bottom - Top; } }
    }

    internal static class Native
    {
        public delegate void WinEventProc(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
        public delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);

        public const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
        public const uint EVENT_OBJECT_DESTROY = 0x8001;
        public const uint EVENT_OBJECT_SHOW = 0x8002;
        public const uint EVENT_OBJECT_HIDE = 0x8003;
        public const uint EVENT_OBJECT_LOCATIONCHANGE = 0x800B;

        public const int WM_SETTEXT = 0x000C;
        public const int WM_GETTEXT = 0x000D;
        public const int WM_GETTEXTLENGTH = 0x000E;
        public const int WM_MOUSEACTIVATE = 0x0021;
        public const int WM_COMMAND = 0x0111;

        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_NOACTIVATE = 0x08000000;

        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_NOOWNERZORDER = 0x0200;

        [DllImport("user32.dll")]
        public static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEventProc proc, uint process, uint thread, uint flags);
        [DllImport("user32.dll")]
        public static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumProc proc, IntPtr lParam);
        [DllImport("user32.dll")]
        public static extern bool EnumChildWindows(IntPtr parent, EnumProc proc, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hwnd, StringBuilder text, int max);
        [DllImport("user32.dll")]
        public static extern int GetDlgCtrlID(IntPtr hwnd);
        [DllImport("user32.dll")]
        public static extern IntPtr GetParent(IntPtr hwnd);
        [DllImport("user32.dll")]
        public static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);
        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")]
        public static extern bool IsWindowEnabled(IntPtr hwnd);
        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint process);
        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")]
        public static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageTimeoutW")]
        private static extern IntPtr SendMessageTimeout(IntPtr hwnd, int msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageTimeoutW")]
        private static extern IntPtr SendMessageTimeoutText(IntPtr hwnd, int msg, IntPtr w, string l, uint flags, uint timeout, out IntPtr result);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageTimeoutW")]
        private static extern IntPtr SendMessageTimeoutRead(IntPtr hwnd, int msg, IntPtr w, StringBuilder l, uint flags, uint timeout, out IntPtr result);

        [DllImport("user32.dll")]
        public static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out RECT rect, int size);
        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
        [DllImport("gdi32.dll")]
        public static extern bool DeleteObject(IntPtr obj);
        [DllImport("user32.dll")]
        public static extern bool DestroyIcon(IntPtr icon);

        [DllImport("kernel32.dll")]
        private static extern IntPtr OpenProcess(uint access, bool inherit, uint id);
        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();
        [DllImport("advapi32.dll")]
        private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
        [DllImport("advapi32.dll")]
        private static extern bool GetTokenInformation(IntPtr token, int kind, IntPtr buffer, int size, out int needed);
        [DllImport("advapi32.dll")]
        private static extern IntPtr GetSidSubAuthorityCount(IntPtr sid);
        [DllImport("advapi32.dll")]
        private static extern IntPtr GetSidSubAuthority(IntPtr sid, uint index);

        [DllImport("shell32.dll")]
        private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr path);

        public static string ClassOf(IntPtr hwnd)
        {
            StringBuilder sb = new StringBuilder(256);
            GetClassName(hwnd, sb, sb.Capacity);
            return sb.ToString();
        }

        private const uint AbortIfHung = 0x0002;

        // Returns null when the window does not answer in time.
        public static string ReadText(IntPtr hwnd, uint timeout)
        {
            IntPtr result;
            if (SendMessageTimeout(hwnd, WM_GETTEXTLENGTH, IntPtr.Zero, IntPtr.Zero, AbortIfHung, timeout, out result) == IntPtr.Zero)
                return null;
            int length = Math.Min(result.ToInt32(), 32000);
            StringBuilder sb = new StringBuilder(length + 2);
            if (SendMessageTimeoutRead(hwnd, WM_GETTEXT, new IntPtr(length + 1), sb, AbortIfHung, timeout, out result) == IntPtr.Zero)
                return null;
            return sb.ToString();
        }

        public static bool WriteText(IntPtr hwnd, string text, uint timeout)
        {
            IntPtr result;
            return SendMessageTimeoutText(hwnd, WM_SETTEXT, IntPtr.Zero, text, AbortIfHung, timeout, out result) != IntPtr.Zero;
        }

        // Visible frame in physical pixels, without the invisible resize border.
        public static RECT FrameOf(IntPtr hwnd)
        {
            RECT r;
            if (DwmGetWindowAttribute(hwnd, 9, out r, Marshal.SizeOf(typeof(RECT))) != 0)
                GetWindowRect(hwnd, out r);
            return r;
        }

        public static float ScaleOf(IntPtr hwnd)
        {
            uint x, y;
            try
            {
                if (GetDpiForMonitor(MonitorFromWindow(hwnd, 2), 0, out x, out y) == 0) return x / 96f;
            }
            catch (DllNotFoundException) { }
            return 1f;
        }

        public static string KnownFolder(string id)
        {
            IntPtr p;
            const uint dontVerify = 0x4000;
            int hr = SHGetKnownFolderPath(new Guid(id), dontVerify, IntPtr.Zero, out p);
            string path = hr == 0 ? Marshal.PtrToStringUni(p) : null;
            Marshal.FreeCoTaskMem(p);
            return path;
        }

        private static int IntegrityOf(IntPtr process)
        {
            IntPtr token;
            if (!OpenProcessToken(process, 8, out token)) return int.MaxValue;
            IntPtr buffer = Marshal.AllocHGlobal(256);
            try
            {
                int needed;
                if (!GetTokenInformation(token, 25, buffer, 256, out needed)) return int.MaxValue;
                IntPtr sid = Marshal.ReadIntPtr(buffer);
                byte count = Marshal.ReadByte(GetSidSubAuthorityCount(sid));
                return Marshal.ReadInt32(GetSidSubAuthority(sid, (uint)(count - 1)));
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
                CloseHandle(token);
            }
        }

        // Windows blocks messages to windows that run with higher rights.
        public static bool CanControl(uint process)
        {
            IntPtr h = OpenProcess(0x1000, false, process);
            if (h == IntPtr.Zero) return false;
            try { return IntegrityOf(h) <= IntegrityOf(GetCurrentProcess()); }
            finally { CloseHandle(h); }
        }
    }
}
