using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace GuideOverlay
{
    static class Program
    {
        // Identifies this data folder, so copies using different folders stay independent.
        public static string Instance;
        public static uint ShowMessage;

        [STAThread]
        static void Main(string[] args)
        {
            Settings.Dir = args.Length == 2 && args[0] == "--data-dir"
                ? Path.GetFullPath(args[1])
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PoE2GuideOverlay");
            uint hash = 2166136261;
            foreach (char c in Settings.Dir.ToLowerInvariant()) hash = unchecked((hash ^ c) * 16777619);
            Instance = hash.ToString("x8");
            ShowMessage = Native.RegisterWindowMessage("PoE2GuideOverlay.ShowLibrary." + Instance);
            bool first;
            using (Mutex m = new Mutex(true, "PoE2GuideOverlay.Single." + Instance, out first))
            {
                if (!first)
                {
                    Native.PostMessage(Native.Broadcast, ShowMessage, IntPtr.Zero, IntPtr.Zero);
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new LibraryForm());
            }
        }
    }

    class LibraryForm : Form
    {
        static readonly Color Back = Color.FromArgb(24, 22, 20), Field = Color.FromArgb(38, 35, 32),
            Fore = Color.FromArgb(232, 224, 210), Muted = Color.FromArgb(160, 150, 135), Accent = Color.FromArgb(176, 122, 58);

        readonly Settings settings = Settings.Load();
        readonly Guide guide;
        readonly ListBox list = new ListBox();
        readonly TextBox url = new TextBox(), name = new TextBox();
        readonly TextBox toggleKey = new TextBox(), libraryKey = new TextBox();
        readonly TrackBar opacity = new TrackBar();
        readonly ComboBox browser = new ComboBox();
        readonly Label status = new Label();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly System.Collections.Generic.List<string> modes = new System.Collections.Generic.List<string>();
        bool exiting, loading;

        public LibraryForm()
        {
            Text = "PoE2 Guide Overlay";
            Font = new Font("Segoe UI", 10F);
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Back; ForeColor = Fore;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            TopMost = true;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(560, 562);
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            guide = new Guide(settings);
            guide.Failed += Report;

            Label("Paste a build link", 20, 16);
            Box(url, 20, 40, 410);
            Button("Add", 440, 39, 100, Accent, delegate { AddBuild(); });
            url.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; AddBuild(); }
            };

            Label("Your builds", 20, 82);
            list.SetBounds(20, 106, 520, 190);
            list.BackColor = Field; list.ForeColor = Fore; list.BorderStyle = BorderStyle.None;
            list.DrawMode = DrawMode.OwnerDrawFixed; list.ItemHeight = 34; list.IntegralHeight = false;
            list.DrawItem += DrawBuild;
            list.DoubleClick += delegate { OpenSelected(); };
            list.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) OpenSelected(); };
            list.SelectedIndexChanged += delegate
            {
                loading = true; name.Text = Selected == null ? "" : Selected.Name; loading = false;
            };
            Controls.Add(list);

            Label("Name", 20, 312);
            Box(name, 80, 308, 250);
            name.TextChanged += delegate { Rename(); };
            Button("Remove", 340, 307, 90, Field, delegate { RemoveSelected(); });
            Button("Open guide", 440, 307, 100, Accent, delegate { OpenSelected(); });

            Label("Show / hide guide", 20, 362);
            Box(toggleKey, 170, 358, 160);
            Label("Open this library", 20, 398);
            Box(libraryKey, 170, 394, 160);
            Label("Click a box, press a key", 340, 362).ForeColor = Muted;
            HotkeyBox(toggleKey, 1);
            HotkeyBox(libraryKey, 2);

            Label("Opacity", 20, 436);
            opacity.SetBounds(164, 430, 376, 34);
            opacity.AutoSize = false; opacity.TickStyle = TickStyle.None;
            opacity.Minimum = 30; opacity.Maximum = 100; opacity.Value = settings.Opacity;
            opacity.AccessibleName = "Guide opacity";
            // Windows sends the wheel to whatever is under the pointer; do not let that move the slider.
            opacity.MouseWheel += delegate(object s, MouseEventArgs e) { ((HandledMouseEventArgs)e).Handled = true; };
            opacity.ValueChanged += delegate { settings.Opacity = opacity.Value; guide.ApplyOpacity(); Save(); };
            Controls.Add(opacity);

            Label("Open guides in", 20, 476);
            browser.SetBounds(170, 472, 370, 28);
            browser.DropDownStyle = ComboBoxStyle.DropDownList; browser.FlatStyle = FlatStyle.Flat;
            browser.BackColor = Field; browser.ForeColor = Fore;
            browser.AccessibleName = "Browser";
            if (Guide.FindBrowser("edge") != null) { browser.Items.Add("My Edge, with my extensions"); modes.Add("edge"); }
            if (Guide.FindBrowser("chrome") != null) { browser.Items.Add("My Chrome, with my extensions"); modes.Add("chrome"); }
            browser.Items.Add("Separate clean profile"); modes.Add("separate");
            browser.SelectedIndex = modes.IndexOf(Guide.ResolveMode(settings.Browser));
            browser.MouseWheel += delegate(object s, MouseEventArgs e) { ((HandledMouseEventArgs)e).Handled = true; };
            browser.SelectedIndexChanged += delegate
            {
                settings.Browser = modes[browser.SelectedIndex];
                Save();
                status.ForeColor = Muted;
                status.Text = "Click Open guide to reopen the page in this browser.";
            };
            Controls.Add(browser);

            status.SetBounds(20, 514, 520, 42);
            status.ForeColor = Muted;
            Controls.Add(status);

            foreach (Build b in settings.Builds) list.Items.Add(b);
            list.SelectedIndex = settings.Builds.FindIndex(b => b.Url == settings.ActiveUrl);

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("Show / hide guide", null, delegate { guide.Toggle(); });
            menu.Items.Add("Library", null, delegate { ShowLibrary(); });
            menu.Items.Add("Exit", null, delegate { exiting = true; Close(); });
            tray.Icon = Icon; tray.Text = Text; tray.ContextMenuStrip = menu; tray.Visible = true;
            tray.DoubleClick += delegate { ShowLibrary(); };
        }

        Build Selected { get { return list.SelectedItem as Build; } }

        // ---- small UI helpers ----
        Label Label(string text, int x, int y)
        {
            Label l = new Label { Text = text, AutoSize = true, Location = new Point(x, y) };
            Controls.Add(l);
            return l;
        }
        void Box(TextBox t, int x, int y, int w)
        {
            t.SetBounds(x, y, w, 27);
            t.BackColor = Field; t.ForeColor = Fore; t.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(t);
        }
        void Button(string text, int x, int y, int w, Color back, EventHandler click)
        {
            Button b = new Button { Text = text, BackColor = back, ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            b.FlatAppearance.BorderSize = 0;
            b.SetBounds(x, y, w, 28);
            b.Click += click;
            Controls.Add(b);
        }
        void DrawBuild(object s, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool sel = (e.State & DrawItemState.Selected) != 0;
            using (SolidBrush b = new SolidBrush(sel ? Accent : Field)) e.Graphics.FillRectangle(b, e.Bounds);
            Rectangle r = e.Bounds; r.Inflate(-10, 0);
            TextRenderer.DrawText(e.Graphics, list.Items[e.Index].ToString(), Font, r, sel ? Color.White : Fore,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
        void Report(string message)
        {
            status.ForeColor = Color.FromArgb(235, 140, 110);
            status.Text = message;
            ShowLibrary();
        }
        void Hint()
        {
            status.ForeColor = Muted;
            if (settings.Builds.Count == 0) { status.Text = "Paste a link to any build guide above and click Add to get started."; return; }
            status.Text = "In game, press " + KeyName((Keys)settings.ToggleKey) + " to show or hide the guide. Closing this window keeps it running in the tray.";
        }
        void Save()
        {
            try { settings.Save(); }
            catch (Exception e) { status.Text = "Could not save: " + e.Message; }
        }

        // ---- library ----
        void AddBuild()
        {
            Uri u = Settings.ParseUrl(url.Text);
            if (u == null) { Report("That does not look like a web link."); return; }
            int i = settings.Builds.FindIndex(b => b.Url == u.AbsoluteUri);
            if (i < 0)
            {
                Build b = new Build { Name = Settings.NameFromUrl(u), Url = u.AbsoluteUri };
                settings.Builds.Add(b);
                i = list.Items.Add(b);
                Save();
            }
            list.SelectedIndex = i;
            url.Clear();
            Hint();
        }
        void Rename()
        {
            if (loading || Selected == null || name.Text.Trim().Length == 0) return;
            Selected.Name = name.Text.Trim();
            list.Invalidate();
            Save();
        }
        void RemoveSelected()
        {
            Build b = Selected;
            if (b == null) return;
            if (MessageBox.Show(this, "Remove \"" + b.Name + "\" from your library?", Text, MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            settings.Builds.Remove(b);
            if (settings.ActiveUrl == b.Url) settings.ActiveUrl = null;
            list.Items.Remove(b);
            Save();
        }
        void OpenSelected()
        {
            if (Selected == null) { Report("Pick a build in the list first."); return; }
            settings.ActiveUrl = Selected.Url;
            Save();
            Hint();
            guide.Open(Selected.Url);
            Hide();
        }
        void HideLibrary()
        {
            ActiveControl = list; // leaves a hotkey box, which re-registers its key
            Hide();
            guide.ReturnToGame();
        }
        void ShowLibrary()
        {
            guide.Remember();
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
            Native.SetForegroundWindow(Handle);
        }

        // ---- hotkeys ----
        void HotkeyBox(TextBox box, int id)
        {
            box.ReadOnly = true;
            box.ShortcutsEnabled = false;
            box.Text = KeyName(GetKey(id));
            // While choosing, release the current key so it can be pressed again.
            box.Enter += delegate { Native.UnregisterHotKey(Handle, id); };
            box.Leave += delegate { Register(id); };
            box.KeyDown += delegate(object s, KeyEventArgs e)
            {
                e.SuppressKeyPress = true;
                Keys k = e.KeyCode;
                if (k == Keys.ControlKey || k == Keys.ShiftKey || k == Keys.Menu || k == Keys.LWin || k == Keys.RWin) return;
                bool function = k >= Keys.F1 && k <= Keys.F24;
                if (!function && !e.Control && !e.Alt) { Report("Use a function key, or combine the key with Ctrl or Alt."); return; }
                Keys old = GetKey(id);
                if (e.KeyData == GetKey(3 - id)) { Report("That key is already used by the other shortcut."); return; }
                SetKey(id, e.KeyData);
                if (!Register(id)) { SetKey(id, old); return; }
                Native.UnregisterHotKey(Handle, id);
                box.Text = KeyName(e.KeyData);
                Save();
                Hint();
            };
        }
        Keys GetKey(int id) { return (Keys)(id == 1 ? settings.ToggleKey : settings.LibraryKey); }
        void SetKey(int id, Keys k) { if (id == 1) settings.ToggleKey = (int)k; else settings.LibraryKey = (int)k; }
        static string KeyName(Keys k)
        {
            return ((k & Keys.Control) != 0 ? "Ctrl + " : "") + ((k & Keys.Alt) != 0 ? "Alt + " : "") +
                ((k & Keys.Shift) != 0 ? "Shift + " : "") + (k & Keys.KeyCode);
        }
        bool Register(int id)
        {
            Keys k = GetKey(id);
            uint mods = 0x4000u | ((k & Keys.Alt) != 0 ? 1u : 0) | ((k & Keys.Control) != 0 ? 2u : 0) | ((k & Keys.Shift) != 0 ? 4u : 0);
            Native.UnregisterHotKey(Handle, id);
            if (Native.RegisterHotKey(Handle, id, mods, (uint)(k & Keys.KeyCode))) return true;
            status.ForeColor = Color.FromArgb(235, 140, 110);
            status.Text = KeyName(k) + " is taken by another program. Choose a different key.";
            return false;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int dark = 1;
            Native.DwmSetWindowAttribute(Handle, 20, ref dark, 4);
        }
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Native.SendMessage(url.Handle, 0x1501, new IntPtr(1), "https://mobalytics.gg/poe-2/...");
            Hint();
            Register(1);
            Register(2);
            ActiveControl = list;
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x312)
            {
                if (m.WParam.ToInt32() == 1) guide.Toggle();
                else if (Visible && ContainsFocus) HideLibrary();
                else ShowLibrary();
            }
            else if (m.Msg == (int)Program.ShowMessage) ShowLibrary();
            base.WndProc(ref m);
        }
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                HideLibrary();
                return;
            }
            Native.UnregisterHotKey(Handle, 1);
            Native.UnregisterHotKey(Handle, 2);
            tray.Visible = false;
            guide.Dispose();
            base.OnFormClosing(e);
        }
    }
}
