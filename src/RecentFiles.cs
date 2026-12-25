using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace Handi
{
    internal sealed class RecentFile
    {
        public string Path;
        public string Name;
        public DateTime When;
        public bool OnlineOnly;
        public System.Drawing.Bitmap Picture;

        public string Age(DateTime nowUtc)
        {
            TimeSpan t = nowUtc - When;
            if (t.TotalMinutes < 1) return "just now";
            if (t.TotalHours < 1) return (int)t.TotalMinutes + " min ago";
            if (t.TotalDays < 1) return (int)t.TotalHours + " h ago";
            if (t.TotalDays < 2) return "yesterday";
            if (t.TotalDays < 60) return (int)t.TotalDays + " days ago";
            return When.ToLocalTime().ToString("d MMM yyyy");
        }
    }

    internal static class RecentFiles
    {
        public const int Max = 6;
        private static readonly string[] Unfinished = { ".crdownload", ".part", ".partial", ".download", ".tmp" };

        public static List<string> DefaultFolders()
        {
            List<string> folders = new List<string>();
            string downloads = Native.KnownFolder("374DE290-123F-4565-9164-39C4925E467B");
            string shots = Native.KnownFolder("B7BEDE81-DF94-4682-A7D8-57A52620B86F");
            if (string.IsNullOrEmpty(shots) || !Directory.Exists(shots))
            {
                string pictures = Native.KnownFolder("33E28130-4E1E-4676-835A-98395C3BC3BB");
                if (!string.IsNullOrEmpty(pictures)) shots = Path.Combine(pictures, "Screenshots");
            }
            if (!string.IsNullOrEmpty(downloads)) folders.Add(downloads);
            if (!string.IsNullOrEmpty(shots)) folders.Add(shots);
            return folders;
        }

        public static List<RecentFile> Find(IEnumerable<string> folders, string filterText)
        {
            Regex filter = ParseFilter(filterText);
            List<RecentFile> found = new List<RecentFile>();
            foreach (string folder in folders)
            {
                try
                {
                    if (!Directory.Exists(folder)) continue;
                    foreach (FileInfo f in new DirectoryInfo(folder).EnumerateFiles())
                    {
                        if ((f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                        if (Array.IndexOf(Unfinished, f.Extension.ToLowerInvariant()) >= 0) continue;
                        if (filter != null && !filter.IsMatch(f.Name)) continue;
                        RecentFile r = new RecentFile();
                        r.Path = f.FullName;
                        r.Name = f.Name;
                        r.When = f.CreationTimeUtc > f.LastWriteTimeUtc ? f.CreationTimeUtc : f.LastWriteTimeUtc;
                        const int offline = 0x1000, recallOnOpen = 0x40000, recallOnData = 0x400000;
                        r.OnlineOnly = ((int)f.Attributes & (offline | recallOnOpen | recallOnData)) != 0;
                        found.Add(r);
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            found.Sort(delegate(RecentFile a, RecentFile b)
            {
                int c = b.When.CompareTo(a.When);
                return c != 0 ? c : string.CompareOrdinal(a.Path, b.Path);
            });
            if (found.Count > Max) found.RemoveRange(Max, found.Count - Max);
            return found;
        }

        // Reads patterns such as "Images (*.png;*.jpg)". Null means show everything.
        public static Regex ParseFilter(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Contains("...") || text.Contains("\u2026")) return null;
            string list = null;
            foreach (Match m in Regex.Matches(text, @"\(([^()]*\*[^()]*)\)")) list = m.Groups[1].Value;
            if (list == null)
            {
                if (!text.TrimStart().StartsWith("*")) return null;
                list = text;
            }
            List<string> parts = new List<string>();
            foreach (string raw in list.Split(';', ','))
            {
                string p = raw.Trim();
                if (p.Length == 0) continue;
                if (p == "*" || p == "*.*") return null;
                if (!Regex.IsMatch(p, @"^[^\s\\/:<>|""]*\*[^\\/:<>|""]*$")) return null;
                parts.Add("^" + Regex.Escape(p).Replace("\\*", ".*").Replace("\\?", ".") + "$");
            }
            return parts.Count == 0 ? null : new Regex(string.Join("|", parts.ToArray()), RegexOptions.IgnoreCase);
        }
    }
}
