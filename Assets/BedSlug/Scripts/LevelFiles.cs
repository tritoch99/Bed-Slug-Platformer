using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace BedSlug
{
    /// <summary>
    /// Saves and loads custom levels as plain text files, so they can be made in the Level Editor
    /// or typed by hand in any text editor. Format:
    /// <code>
    /// title: My Level
    /// theme: Indoor          (Indoor, Outdoor, Night or Clinic)
    /// ---
    /// ===========
    /// =S.......B=
    /// ###########
    /// </code>
    /// The map uses the same characters as Levels.cs (see the legend there).
    /// </summary>
    public static class LevelFiles
    {
        public struct Entry
        {
            public string Path;      // null for built-in story levels
            public LevelData Data;
        }

        public static string Folder
        {
            get
            {
                string f = Path.Combine(Application.persistentDataPath, "MyLevels");
                Directory.CreateDirectory(f);
                return f;
            }
        }

        public static string ToText(LevelData d)
        {
            var sb = new StringBuilder();
            sb.Append("title: ").Append(d.Title).Append('\n');
            sb.Append("theme: ").Append(d.Theme).Append('\n');
            sb.Append("---\n");
            foreach (var r in d.Rows) sb.Append(r).Append('\n');
            return sb.ToString();
        }

        public static LevelData FromText(string text, string fallbackTitle = "My Level")
        {
            var d = new LevelData { Title = fallbackTitle, Theme = LevelTheme.Indoor };
            var lines = text.Replace("\r", "").Split('\n');
            int start = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].Trim() == "---") { start = i + 1; break; }
            }
            for (int i = 0; i < start; i++)
            {
                string l = lines[i];
                int colon = l.IndexOf(':');
                if (colon < 0) continue;
                string key = l.Substring(0, colon).Trim().ToLowerInvariant(), val = l.Substring(colon + 1).Trim();
                if (key == "title" && val.Length > 0) d.Title = val;
                else if (key == "theme" && System.Enum.TryParse(val, true, out LevelTheme th)) d.Theme = th;
            }
            var rows = new List<string>();
            for (int i = start; i < lines.Length; i++) rows.Add(lines[i].TrimEnd().Replace(' ', '.').Replace('\t', '.'));
            while (rows.Count > 0 && rows[^1].Length == 0) rows.RemoveAt(rows.Count - 1);
            while (rows.Count > 0 && rows[0].Length == 0) rows.RemoveAt(0);
            int w = 1;
            foreach (var r in rows) w = Mathf.Max(w, r.Length);
            for (int i = 0; i < rows.Count; i++) rows[i] = rows[i].PadRight(w, '.');
            if (rows.Count == 0) rows.Add(".");
            d.Rows = rows.ToArray();
            return d;
        }

        public static LevelData Load(string path) =>
            FromText(File.ReadAllText(path), Path.GetFileNameWithoutExtension(path));

        /// <summary>Writes the level. With no path, picks a new file name from the title. Returns the path used.</summary>
        public static string Save(LevelData d, string path = null)
        {
            if (string.IsNullOrEmpty(path))
            {
                string name = SafeName(d.Title);
                path = Path.Combine(Folder, name + ".txt");
                for (int n = 2; File.Exists(path); n++) path = Path.Combine(Folder, $"{name} {n}.txt");
            }
            File.WriteAllText(path, ToText(d));
            return path;
        }

        public static void Delete(string path)
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path)) File.Delete(path);
        }

        /// <summary>Custom levels, newest first.</summary>
        public static List<Entry> ListCustom()
        {
            var list = new List<Entry>();
            var files = new List<FileInfo>(new DirectoryInfo(Folder).GetFiles("*.txt"));
            files.Sort((a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
            foreach (var f in files)
            {
                try { list.Add(new Entry { Path = f.FullName, Data = Load(f.FullName) }); }
                catch (System.Exception e) { Debug.LogWarning($"Couldn't read level {f.Name}: {e.Message}"); }
            }
            return list;
        }

        static string SafeName(string title)
        {
            var sb = new StringBuilder();
            foreach (char c in title ?? "")
                sb.Append(char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_' ? c : '_');
            string s = sb.ToString().Trim();
            return s.Length == 0 ? "My Level" : s;
        }

        /// <summary>A small starter level: floor, side walls, a start and a bed.</summary>
        public static LevelData NewLevel(int w = 60, int h = 16)
        {
            var rows = new string[h];
            for (int r = 0; r < h; r++)
            {
                var row = new char[w];
                for (int x = 0; x < w; x++)
                {
                    char c = '.';
                    if (r >= h - 2) c = '#';
                    else if (x == 0 || x == w - 1 || r == 0) c = '=';
                    row[x] = c;
                }
                if (r == h - 3) { row[3] = 'S'; row[w - 6] = 'B'; row[w / 2] = 't'; }
                rows[r] = new string(row);
            }
            return new LevelData { Title = "My Level", Theme = LevelTheme.Indoor, Rows = rows };
        }
    }
}
