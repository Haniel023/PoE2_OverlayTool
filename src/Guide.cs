using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GuideOverlay
{
    // Opens guide pages in a real browser window and shows/hides that window.
    // With the user's own profile (extensions, logins) the browser also has other
    // windows, so in that mode only the guide window itself is ever touched.
    // It never touches the game: no memory, files, screen reading or simulated input.
    class Guide : IDisposable
    {
        const int OwnProfile = 1, UserProfile = 2;
        static readonly string HiddenMark = "PoE2GuideOverlay.Hidden." + Program.Instance;
        static readonly string OwnedMark = "PoE2GuideOverlay.Owned." + Program.Instance;

        readonly Settings settings;
        readonly Timer timer = new Timer { Interval = 200 };
        uint pid;                 // browser process that owns the guide window
        bool shared;              // guide is in the user's own browser profile
        Process launched;
        string launchedName;
        IntPtr main;              // the guide window itself
        IntPtr previous;          // window to go back to when hiding (the game)
        DateTime launchDeadline;
        HashSet<IntPtr> before;   // browser windows that existed before a launch

        public event Action<string> Failed;

        public Guide(Settings s)
        {
            settings = s;
            // Pick up a guide left behind by an earlier run that ended abnormally.
            foreach (IntPtr h in Native.BrowserWindows())
            {
                int mark = Native.GetProp(h, OwnedMark).ToInt32();
                if (mark != 0) { main = h; pid = Native.Pid(h); shared = mark == UserProfile; }
            }
            timer.Tick += delegate { Tick(); };
            timer.Start();
        }

        bool Launching { get { return before != null; } }
        bool Alive { get { return main != IntPtr.Zero && Native.IsWindow(main) && Native.Pid(main) == pid; } }
        List<IntPtr> Windows()
        {
            if (!Alive) return new List<IntPtr>();
            if (shared) return new List<IntPtr> { main };
            return Native.BrowserWindows().Where(h => Native.Pid(h) == pid).ToList();
        }
        // Includes small popups (permission prompts, first-run bubbles) opened by the guide.
        bool BelongsToGuide(IntPtr h)
        {
            if (!Alive || h == IntPtr.Zero) return false;
            return h == main || Native.GetAncestor(h, 3) == main || (!shared && Native.Pid(h) == pid);
        }
        public bool Visible { get { return Alive && Native.IsWindowVisible(main) && !Native.IsIconic(main); } }

        public void Toggle()
        {
            if (Launching) return;
            if (Visible) Hide();
            else if (Alive) Show();
            else Open(settings.ActiveUrl);
        }

        public void Remember()
        {
            IntPtr fg = Native.GetForegroundWindow();
            if (fg != IntPtr.Zero && !BelongsToGuide(fg) && Native.Pid(fg) != (uint)Process.GetCurrentProcess().Id) previous = fg;
        }

        public void ReturnToGame()
        {
            if (previous != IntPtr.Zero && Native.IsWindow(previous)) Native.SetForegroundWindow(previous);
        }

        public void Open(string url)
        {
            Uri u = Settings.ParseUrl(url);
            if (u == null) { Fail("Pick a build in the library first."); return; }
            if (Launching) return;
            string mode = ResolveMode(settings.Browser);
            bool separate = mode == "separate";
            string exe = separate ? (FindBrowser("edge") ?? FindBrowser("chrome")) : FindBrowser(mode);
            if (exe == null) { Fail("Could not find Microsoft Edge or Google Chrome."); return; }

            Remember();
            SaveBounds();
            List<IntPtr> old = Windows();
            HashSet<IntPtr> existing = new HashSet<IntPtr>(Native.BrowserWindows());
            string profile = Path.Combine(Settings.Dir, "browser-" + Path.GetFileNameWithoutExtension(exe));
            string arguments = "--app=\"" + u.AbsoluteUri + "\"";
            if (separate)
                arguments += " --user-data-dir=\"" + profile + "\"" +
                    " --no-first-run --no-default-browser-check --disable-background-mode";
            ProcessStartInfo info = new ProcessStartInfo(exe, arguments);
            info.UseShellExecute = false;
            try
            {
                if (launched != null) launched.Dispose();
                launched = Process.Start(info);
            }
            catch (Exception e) { Fail("The browser would not start: " + e.Message); return; }
            launchedName = Path.GetFileNameWithoutExtension(exe);
            shared = !separate;
            before = existing;
            launchDeadline = DateTime.UtcNow.AddSeconds(20);
            main = IntPtr.Zero;
            closeAfterLaunch = old;
        }
        List<IntPtr> closeAfterLaunch;

        void Tick()
        {
            if (Launching) { FinishLaunch(); return; }
            if (!Visible) return;
            // Links that open a second window should also sit above the game.
            foreach (IntPtr h in Windows())
                if (Native.IsWindowVisible(h) && !Native.IsTopMost(h)) Raise(h);
        }

        void FinishLaunch()
        {
            IntPtr h = Native.BrowserWindows().FirstOrDefault(IsLaunchedWindow);
            if (h == IntPtr.Zero)
            {
                if (DateTime.UtcNow > launchDeadline)
                {
                    before = null;
                    Fail("The browser window did not appear. Close any leftover guide window and try again.");
                }
                return;
            }
            before = null;
            main = h;
            pid = Native.Pid(h);
            Native.SetProp(h, OwnedMark, new IntPtr(shared ? UserProfile : OwnProfile));
            Rectangle r = Bounds();
            if (Native.IsZoomed(h)) Native.ShowWindow(h, 9);
            Native.SetWindowPos(h, Native.TopMost, r.X, r.Y, r.Width, r.Height, 0);
            Raise(h);
            foreach (IntPtr o in closeAfterLaunch) Native.PostMessage(o, 0x10, IntPtr.Zero, IntPtr.Zero);
            Native.SetForegroundWindow(h);
        }

        bool IsLaunchedWindow(IntPtr h)
        {
            if (before.Contains(h) || !Native.IsWindowVisible(h)) return false;
            uint owner = Native.Pid(h);
            if (!launched.HasExited) return owner == (uint)launched.Id;
            // A browser that was already running took over the request and opened the window.
            try { using (Process p = Process.GetProcessById((int)owner)) return string.Equals(p.ProcessName, launchedName, StringComparison.OrdinalIgnoreCase); }
            catch (ArgumentException) { return false; }
        }

        void Raise(IntPtr h)
        {
            Native.SetOpacity(h, settings.Opacity);
            Native.SetWindowPos(h, Native.TopMost, 0, 0, 0, 0, Native.NoMove | Native.NoSize | Native.NoActivate);
        }

        public void ApplyOpacity()
        {
            foreach (IntPtr h in Windows()) Native.SetOpacity(h, settings.Opacity);
        }

        void Show()
        {
            Remember();
            foreach (IntPtr h in Windows())
                if (Native.RemoveProp(h, HiddenMark) != IntPtr.Zero) { Native.ShowWindow(h, 8); Raise(h); }
            Native.ShowWindow(main, Native.IsIconic(main) ? 9 : 5);
            Raise(main);
            Native.SetForegroundWindow(main);
        }

        public void Hide()
        {
            SaveBounds();
            bool hadFocus = BelongsToGuide(Native.GetForegroundWindow());
            // Give focus back first, while we still hold the right to do so.
            if (hadFocus) ReturnToGame();
            foreach (IntPtr h in Windows().Where(w => Native.IsWindowVisible(w)).ToList())
            {
                Native.SetProp(h, HiddenMark, new IntPtr(1));
                Native.ShowWindow(h, 0);
            }
        }

        void SaveBounds()
        {
            if (!Visible || Native.IsZoomed(main)) return;
            Native.RECT r;
            if (!Native.GetWindowRect(main, out r)) return;
            settings.X = r.Left; settings.Y = r.Top;
            settings.Width = r.Right - r.Left; settings.Height = r.Bottom - r.Top;
            settings.Save();
        }

        Rectangle Bounds()
        {
            Rectangle saved = new Rectangle(settings.X, settings.Y, settings.Width, settings.Height);
            if (saved.Width >= 200 && saved.Height >= 150)
                foreach (Screen s in Screen.AllScreens)
                {
                    Rectangle seen = Rectangle.Intersect(s.WorkingArea, saved);
                    if (seen.Width >= 150 && seen.Height >= 100) return saved;
                }
            Rectangle a = (previous != IntPtr.Zero ? Screen.FromHandle(previous) : Screen.PrimaryScreen).WorkingArea;
            int w = Math.Min(a.Width, Math.Max(900, a.Width * 45 / 100)), hgt = a.Height * 90 / 100;
            return new Rectangle(a.Right - w - 20, a.Top + (a.Height - hgt) / 2, w, hgt);
        }

        // "edge" or "chrome" use the user's own profile; "separate" uses a clean one.
        public static string ResolveMode(string mode)
        {
            if (mode == "separate" || (mode != null && FindBrowser(mode) != null)) return mode;
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice"))
            {
                string id = (k == null ? null : k.GetValue("ProgId") as string) ?? "";
                if (id.StartsWith("MSEdge", StringComparison.OrdinalIgnoreCase) && FindBrowser("edge") != null) return "edge";
                if (id.StartsWith("Chrome", StringComparison.OrdinalIgnoreCase) && FindBrowser("chrome") != null) return "chrome";
            }
            return "separate";
        }

        public static string FindBrowser(string which)
        {
            string name = which == "edge" ? "msedge.exe" : which == "chrome" ? "chrome.exe" : null;
            if (name == null) return null;
            foreach (RegistryKey root in new[] { Registry.LocalMachine, Registry.CurrentUser })
                using (RegistryKey k = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + name))
                {
                    string path = k == null ? null : k.GetValue("") as string;
                    if (path != null && File.Exists(path.Trim('"'))) return path.Trim('"');
                }
            return null;
        }

        void Fail(string message) { if (Failed != null) Failed(message); }

        public void Dispose()
        {
            timer.Dispose();
            SaveBounds();
            // Also closes hidden windows, so nothing invisible is left running.
            if (Launching && main == IntPtr.Zero)
            {
                main = Native.BrowserWindows().FirstOrDefault(IsLaunchedWindow);
                pid = Native.Pid(main);
            }
            foreach (IntPtr h in Windows()) Native.PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero);
        }
    }
}
