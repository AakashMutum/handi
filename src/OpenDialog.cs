using System;
using System.Collections.Generic;

namespace Handi
{
    internal enum ProbeResult { NotYet, No, Yes }

    // Finds the parts of a standard Open dialog by window class and control id only.
    internal sealed class OpenDialog
    {
        private const int IdOk = 1;
        private const int IdFilter = 1136;
        private const int IdOpenName = 1148;
        private const int IdSaveName = 1001;
        private const int IdFolderName = 1152;

        public IntPtr Window;
        public IntPtr NameEdit;
        public IntPtr OkButton;
        public IntPtr FilterCombo;

        private sealed class Child
        {
            public IntPtr Hwnd;
            public string Class;
            public int Id;
        }

        public static ProbeResult Probe(IntPtr window, out OpenDialog dialog)
        {
            dialog = null;
            List<Child> children = new List<Child>();
            Native.EnumChildWindows(window, delegate(IntPtr h, IntPtr l)
            {
                Child c = new Child();
                c.Hwnd = h;
                c.Class = Native.ClassOf(h);
                c.Id = Native.GetDlgCtrlID(h);
                children.Add(c);
                return true;
            }, IntPtr.Zero);

            bool shellView = false;
            IntPtr ok = IntPtr.Zero, edit = IntPtr.Zero, filter = IntPtr.Zero;
            int names = 0;
            foreach (Child c in children)
            {
                if (c.Class == "DUIViewWndClassName") shellView = true;
                else if (c.Class == "Edit" && (c.Id == IdSaveName || c.Id == IdFolderName) && Native.IsWindowVisible(c.Hwnd))
                    return ProbeResult.No;
                else if (c.Class == "Button" && c.Id == IdOk && Native.GetParent(c.Hwnd) == window) ok = c.Hwnd;
                else if (c.Class == "ComboBox" && c.Id == IdFilter && Native.IsWindowVisible(c.Hwnd)) filter = c.Hwnd;
                else if (c.Class == "ComboBoxEx32" && c.Id == IdOpenName && Native.IsWindowVisible(c.Hwnd))
                {
                    names++;
                    foreach (Child e in children)
                    {
                        if (e.Class != "Edit") continue;
                        IntPtr combo = Native.GetParent(e.Hwnd);
                        if (Native.ClassOf(combo) == "ComboBox" && Native.GetParent(combo) == c.Hwnd) edit = e.Hwnd;
                    }
                }
            }

            if (!shellView || names != 1 || edit == IntPtr.Zero || ok == IntPtr.Zero || !Native.IsWindowVisible(ok))
                return ProbeResult.NotYet;

            dialog = new OpenDialog();
            dialog.Window = window;
            dialog.NameEdit = edit;
            dialog.OkButton = ok;
            dialog.FilterCombo = filter;
            return ProbeResult.Yes;
        }

        public string ReadFilter()
        {
            return FilterCombo == IntPtr.Zero ? "" : Native.ReadText(FilterCombo, 60) ?? "";
        }

        // Puts the path in the name box and presses Open only if the box holds exactly that path.
        public bool Submit(string path)
        {
            if (!Native.IsWindow(Window) || !Native.IsWindowEnabled(Window)) return false;
            string before = Native.ReadText(NameEdit, 500);
            if (before == null) return false;
            Native.WriteText(NameEdit, path, 1000);
            string now = Native.ReadText(NameEdit, 500);
            if (!string.Equals(now, path, StringComparison.Ordinal))
            {
                Native.WriteText(NameEdit, before, 500);
                return false;
            }
            return Native.PostMessage(Window, Native.WM_COMMAND, new IntPtr(IdOk), OkButton);
        }
    }
}
