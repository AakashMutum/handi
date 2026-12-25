using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace Handi
{
    internal static class Pictures
    {
        private static readonly string[] ImageTypes = { ".png", ".jpg", ".jpeg", ".jpe", ".jfif", ".gif", ".bmp", ".tif", ".tiff" };

        // Square picture for a file: a thumbnail for images, the file icon for the rest.
        public static Bitmap Load(RecentFile file, int size)
        {
            Bitmap picture = null;
            if (!file.OnlineOnly && Array.IndexOf(ImageTypes, Path.GetExtension(file.Path).ToLowerInvariant()) >= 0)
                picture = Thumbnail(file.Path, size);
            return picture ?? Icon(file.Path, size);
        }

        private static Bitmap Thumbnail(string path, int size)
        {
            try
            {
                using (FileStream s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (s.Length > 60 * 1024 * 1024) return null;
                    using (Image image = Image.FromStream(s, false, false))
                    {
                        if ((long)image.Width * image.Height > 60000000L) return null;
                        Rotate(image);
                        int side = Math.Min(image.Width, image.Height);
                        Rectangle crop = new Rectangle((image.Width - side) / 2, (image.Height - side) / 2, side, side);
                        Bitmap b = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
                        using (Graphics g = Graphics.FromImage(b))
                        using (ImageAttributes a = new ImageAttributes())
                        {
                            a.SetWrapMode(WrapMode.TileFlipXY);
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            g.DrawImage(image, new Rectangle(0, 0, size, size), crop.X, crop.Y, crop.Width, crop.Height, GraphicsUnit.Pixel, a);
                        }
                        return b;
                    }
                }
            }
            catch (Exception) { return null; } // Damaged or locked images fall back to the file icon.
        }

        private static void Rotate(Image image)
        {
            const int orientation = 0x0112;
            if (Array.IndexOf(image.PropertyIdList, orientation) < 0) return;
            byte[] v = image.GetPropertyItem(orientation).Value;
            if (v == null || v.Length == 0) return;
            if (v[0] == 3) image.RotateFlip(RotateFlipType.Rotate180FlipNone);
            else if (v[0] == 6) image.RotateFlip(RotateFlipType.Rotate90FlipNone);
            else if (v[0] == 8) image.RotateFlip(RotateFlipType.Rotate270FlipNone);
        }

        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItemImageFactory
        {
            [PreserveSig]
            int GetImage(Size size, int flags, out IntPtr bitmap);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHCreateItemFromParsingName(string path, IntPtr ctx, [MarshalAs(UnmanagedType.LPStruct)] Guid iid,
            [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory item);

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAP
        {
            public int Type, Width, Height, WidthBytes;
            public ushort Planes, BitsPixel;
            public IntPtr Bits;
        }

        [DllImport("gdi32.dll")]
        private static extern int GetObject(IntPtr obj, int size, out BITMAP bitmap);

        private static Bitmap Icon(string path, int size)
        {
            IntPtr h = IntPtr.Zero;
            IShellItemImageFactory item = null;
            try
            {
                const int iconOnly = 4;
                if (SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out item) != 0) return null;
                if (item.GetImage(new Size(size, size), iconOnly, out h) != 0) return null;
                BITMAP info;
                GetObject(h, Marshal.SizeOf(typeof(BITMAP)), out info);
                if (info.Bits == IntPtr.Zero || info.BitsPixel != 32) return Image.FromHbitmap(h);
                // Shell icons are bottom-up 32 bit pictures with premultiplied alpha.
                using (Bitmap raw = new Bitmap(info.Width, info.Height, info.WidthBytes, PixelFormat.Format32bppPArgb, info.Bits))
                {
                    Bitmap copy = new Bitmap(info.Width, info.Height, PixelFormat.Format32bppPArgb);
                    using (Graphics g = Graphics.FromImage(copy)) g.DrawImageUnscaled(raw, 0, 0);
                    copy.RotateFlip(RotateFlipType.RotateNoneFlipY);
                    return copy;
                }
            }
            catch (Exception) { return null; }
            finally
            {
                if (h != IntPtr.Zero) Native.DeleteObject(h);
                if (item != null) Marshal.ReleaseComObject(item);
            }
        }
    }
}
