using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Handi;

// Everything that needs no window: the file list, the type filter and the age text.
internal static class UnitTests
{
    static int passed, failed;
    static void Check(string name, bool ok)
    {
        if (ok) passed++; else failed++;
        Console.WriteLine((ok ? "PASS " : "FAIL ") + name);
    }

    static bool Shows(string filter, string file)
    {
        Regex r = RecentFiles.ParseFilter(filter);
        return r == null || r.IsMatch(file);
    }

    static void Filters()
    {
        Check("no filter text shows everything", RecentFiles.ParseFilter("") == null && RecentFiles.ParseFilter(null) == null);
        Check("*.* shows everything", RecentFiles.ParseFilter("All files (*.*)") == null);
        Check("a name without patterns shows everything", RecentFiles.ParseFilter("Custom Files") == null);
        Check("a shortened list shows everything", RecentFiles.ParseFilter("Images (*.png;*.jpg;...)") == null);
        Check("patterns in brackets", Shows("Images (*.png;*.jpg)", "a.png") && Shows("Images (*.png;*.jpg)", "A.JPG") && !Shows("Images (*.png;*.jpg)", "a.pdf"));
        Check("bare patterns", Shows("*.txt;*.md", "a.md") && !Shows("*.txt;*.md", "a.mdx"));
        Check("last brackets win", Shows("Text (old) (*.txt)", "a.txt") && !Shows("Text (old) (*.txt)", "a.png"));
        Check("the dot is a dot", !Shows("*.txt", "atxt"));
    }

    static void Files()
    {
        string dir = Path.Combine(Path.GetTempPath(), "handi-unit-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            DateTime now = DateTime.UtcNow;
            for (int i = 0; i < 9; i++) Make(dir, "file " + i + (i % 2 == 0 ? ".txt" : ".png"), now.AddMinutes(-10 - i));
            foreach (string s in new[] { "a.crdownload", "a.part", "a.partial", "a.download", "a.TMP" }) Make(dir, s, now);
            Make(dir, "hidden.txt", now);
            File.SetAttributes(Path.Combine(dir, "hidden.txt"), FileAttributes.Hidden);
            List<RecentFile> all = RecentFiles.Find(new[] { dir, Path.Combine(dir, "missing") }, "");
            Check("six newest, newest first, no unfinished or hidden files",
                all.Select(f => f.Name).SequenceEqual(new[] { "file 0.txt", "file 1.png", "file 2.txt", "file 3.png", "file 4.txt", "file 5.png" }));
            Check("the filter applies before the limit", RecentFiles.Find(new[] { dir }, "*.png").Select(f => f.Name).SequenceEqual(new[] { "file 1.png", "file 3.png", "file 5.png", "file 7.png" }));
            // Moved or copied files keep an old write time, so the newer of the two times counts.
            File.SetCreationTimeUtc(Path.Combine(dir, "file 8.txt"), now);
            Check("an old file that just arrived is first", RecentFiles.Find(new[] { dir }, "")[0].Name == "file 8.txt");
        }
        finally { Directory.Delete(dir, true); }
    }

    static void Make(string dir, string name, DateTime when)
    {
        string p = Path.Combine(dir, name);
        File.WriteAllText(p, "x");
        File.SetCreationTimeUtc(p, when);
        File.SetLastWriteTimeUtc(p, when);
    }

    static void Ages()
    {
        DateTime now = new DateTime(2026, 1, 10, 12, 0, 0, DateTimeKind.Utc);
        Func<double, string> age = minutes => new RecentFile { When = now.AddMinutes(-minutes) }.Age(now);
        Check("ages", age(0.5) == "just now" && age(5) == "5 min ago" && age(180) == "3 h ago" && age(60 * 30) == "yesterday" && age(60 * 24 * 5) == "5 days ago");
        Check("a clock that went back is still just now", age(-30) == "just now");
    }

    static int Main()
    {
        Filters();
        Files();
        Ages();
        Console.WriteLine("{0} passed, {1} failed", passed, failed);
        return failed == 0 ? 0 : 1;
    }
}
