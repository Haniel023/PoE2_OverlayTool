using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace GuideOverlay
{
    public class Build
    {
        public string Name { get; set; }
        public string Url { get; set; }
        public override string ToString() { return Name; }
    }

    public class Settings
    {
        public List<Build> Builds { get; set; }
        public string ActiveUrl { get; set; }
        public int ToggleKey { get; set; }   // System.Windows.Forms.Keys, modifiers included
        public int LibraryKey { get; set; }
        public int Opacity { get; set; }     // percent
        public string Browser { get; set; }  // "edge", "chrome", "separate"; null = decide from the default browser
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }       // 0 = not placed yet
        public int Height { get; set; }

        public static string Dir;
        static string FilePath { get { return Path.Combine(Dir, "settings.json"); } }

        public Settings()
        {
            Builds = new List<Build>();
            ToggleKey = (int)Keys.F9;
            LibraryKey = (int)(Keys.F9 | Keys.Shift);
            Opacity = 100;
        }

        public static Settings Load()
        {
            Directory.CreateDirectory(Dir);
            if (File.Exists(FilePath))
            {
                try
                {
                    Settings s = new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(FilePath));
                    if (s != null && s.Builds != null)
                    {
                        s.Opacity = Math.Max(30, Math.Min(100, s.Opacity));
                        return s;
                    }
                }
                catch (Exception) { }
                // Unreadable: keep the old file rather than overwriting the user's list.
                File.Copy(FilePath, FilePath + ".broken", true);
            }
            return new Settings();
        }

        public void Save()
        {
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, new JavaScriptSerializer().Serialize(this));
            if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath);
        }

        public static Uri ParseUrl(string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0) return null;
            if (text.IndexOf("://", StringComparison.Ordinal) < 0) text = "https://" + text;
            Uri u;
            if (!Uri.TryCreate(text, UriKind.Absolute, out u)) return null;
            if (u.Scheme != Uri.UriSchemeHttps && u.Scheme != Uri.UriSchemeHttp) return null;
            return u.Host.IndexOf('.') > 0 || u.IsLoopback ? u : null;
        }

        public static string NameFromUrl(Uri u)
        {
            string[] parts = u.AbsolutePath.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return u.Host;
            string slug = Uri.UnescapeDataString(parts[parts.Length - 1]).Replace('-', ' ').Replace('_', ' ');
            slug = System.Text.RegularExpressions.Regex.Replace(slug, @"^(\d+) (\d+)\b", "$1.$2"); // "1 0 poison" -> "1.0 poison"
            return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(slug);
        }
    }
}
