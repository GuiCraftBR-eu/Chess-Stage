using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace ChessStage
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainWindow(args));
        }
    }

    internal sealed class MainWindow : Form
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        private const string EventsUrl = "https://www.chess.com/events";
        private readonly Color background = Color.FromArgb(18, 23, 20);
        private readonly Color panelColor = Color.FromArgb(22, 29, 25);
        private readonly Color accent = Color.FromArgb(182, 211, 158);
        private readonly TableLayoutPanel toolbar;
        private readonly TextBox address;
        private readonly Button tabletButton;
        private readonly Button fullScreenButton;
        private readonly WebView2 browser;
        private readonly string initialUrl;
        private readonly string settingsPath;
        private readonly bool startFullScreen;
        private readonly AudioVolume audioVolume = new AudioVolume();
        private readonly Timer audioTimer;
        private int broadcastVolume = 100;
        private CoreWebView2Environment environment;
        private bool tabletEnabled = true;
        private bool fullScreen;
        private FormBorderStyle previousBorder;
        private FormWindowState previousWindowState;
        private Rectangle previousBounds;
        private Rectangle fullScreenBounds;
        private string lastScreenName;

        public MainWindow(string[] args)
        {
            Text = "Chess Stage";
            BackColor = background;
            MinimumSize = new Size(1050, 650);
            string dataDirectory = Environment.GetEnvironmentVariable("CHESSSTAGE_DATA_DIR");
            if (String.IsNullOrWhiteSpace(dataDirectory))
                dataDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ChessStage");
            settingsPath = Path.Combine(dataDirectory, "window.json");
            Screen initialScreen = GetLaunchScreen(args, GetSavedScreen());
            lastScreenName = initialScreen.DeviceName;
            StartPosition = FormStartPosition.Manual;
            Rectangle workArea = initialScreen.WorkingArea;
            Bounds = new Rectangle(workArea.Left + 20, workArea.Top + 20,
                Math.Max(1050, Math.Min(1200, workArea.Width - 40)),
                Math.Max(650, Math.Min(800, workArea.Height - 40)));
            WindowState = FormWindowState.Maximized;
            KeyPreview = true;

            initialUrl = EventsUrl;
            foreach (string argument in args)
            {
                if (String.Equals(argument, "--fullscreen", StringComparison.OrdinalIgnoreCase)) { startFullScreen = true; continue; }
                Uri requested;
                if (TryChessUri(argument, out requested)) initialUrl = requested.AbsoluteUri;
            }

            toolbar = new TableLayoutPanel();
            toolbar.BackColor = panelColor;
            toolbar.Dock = DockStyle.Top;
            toolbar.Height = 70;
            toolbar.Padding = new Padding(14, 9, 14, 9);
            toolbar.ColumnCount = 10;
            toolbar.RowCount = 1;
            toolbar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            foreach (int width in new[] { 174, 44, 44, 90, 96 }) toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, width));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (int width in new[] { 54, 125, 104, 50 }) toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, width));

            Control brand = new BrandMark();
            brand.Dock = DockStyle.Fill;
            brand.AccessibleName = "Chess Stage";
            brand.AccessibleDescription = "Independent event display for Chess.com";
            toolbar.Controls.Add(brand, 0, 0);

            Button back = MakeButton("‹", "Go back", false);
            back.Font = new Font("Segoe UI", 22f, FontStyle.Regular);
            back.Click += delegate { if (browser.CoreWebView2 != null && browser.CanGoBack) browser.GoBack(); };
            toolbar.Controls.Add(back, 1, 0);

            Button reload = MakeButton("↻", "Reload the current page", false);
            reload.Font = new Font("Segoe UI", 17f, FontStyle.Regular);
            reload.Click += delegate { if (browser.CoreWebView2 != null) browser.Reload(); };
            toolbar.Controls.Add(reload, 2, 0);

            Button eventsButton = MakeButton("EVENTS", "Browse Chess.com events", false);
            eventsButton.Click += delegate { Navigate(EventsUrl); };
            toolbar.Controls.Add(eventsButton, 3, 0);

            Button accountButton = MakeButton("SIGN IN", "Sign in to Chess.com in this app", false);
            accountButton.Click += delegate { OpenSignIn(); };
            toolbar.Controls.Add(accountButton, 4, 0);

            address = new TextBox();
            address.BorderStyle = BorderStyle.FixedSingle;
            address.BackColor = Color.FromArgb(28, 38, 31);
            address.ForeColor = Color.FromArgb(235, 239, 232);
            address.Font = new Font("Segoe UI", 11f);
            address.Dock = DockStyle.Fill;
            address.Margin = new Padding(6, 8, 6, 0);
            address.AccessibleName = "Chess.com link";
            address.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; OpenAddress(); }
            };
            toolbar.Controls.Add(address, 5, 0);

            Button go = MakeButton("GO", "Open the Chess.com link", false);
            go.Click += delegate { OpenAddress(); };
            toolbar.Controls.Add(go, 6, 0);

            tabletButton = MakeButton("TABLET: ON", "Toggle the large-screen event view", true);
            tabletButton.Click += async delegate { tabletEnabled = !tabletEnabled; UpdateTabletButton(); await ApplyTabletState(); };
            toolbar.Controls.Add(tabletButton, 7, 0);

            fullScreenButton = MakeButton("FULL SCREEN", "Full screen (F11). Press Escape or F11 to return.", false);
            fullScreenButton.Click += delegate { ToggleFullScreen(); };
            toolbar.Controls.Add(fullScreenButton, 8, 0);

            Button help = MakeButton("?", "Help and keyboard shortcuts", false);
            help.Font = new Font("Segoe UI", 14f, FontStyle.Bold);
            help.Click += delegate { ShowHelp(); };
            toolbar.Controls.Add(help, 9, 0);

            browser = new WebView2();
            browser.Dock = DockStyle.Fill;
            browser.DefaultBackgroundColor = background;
            Controls.Add(browser);
            Controls.Add(toolbar);
            audioTimer = new Timer { Interval = 2000 };
            audioTimer.Tick += delegate { ApplyAudioVolume(); };
            Move += delegate { RememberCurrentScreen(); };
            Resize += delegate { RememberCurrentScreen(); };
            FormClosing += delegate { audioTimer.Stop(); SaveCurrentScreen(); };
#if !WINDOW_TEST
            Shown += async delegate { await InitializeBrowser(); if (startFullScreen && !IsDisposed) ToggleFullScreen(); };
#endif
        }

        public sealed class WindowSettings
        {
            public string Monitor { get; set; }
            public int? Volume { get; set; }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // Windows 11 supports explicit caption and text colors. Earlier Windows
            // versions can still honor immersive dark mode; unsupported attributes
            // are simply ignored by DWM.
            try
            {
                int dark = 1;
                if (DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int)) != 0)
                    DwmSetWindowAttribute(Handle, 19, ref dark, sizeof(int));
                int black = 0x000000;
                int white = 0xFFFFFF;
                DwmSetWindowAttribute(Handle, 35, ref black, sizeof(int));
                DwmSetWindowAttribute(Handle, 36, ref white, sizeof(int));
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        }

        private Screen GetSavedScreen()
        {
            try
            {
                if (File.Exists(settingsPath))
                {
                    WindowSettings settings = new JavaScriptSerializer().Deserialize<WindowSettings>(File.ReadAllText(settingsPath));
                    if (settings != null && settings.Volume.HasValue)
                        broadcastVolume = Math.Max(0, Math.Min(100, settings.Volume.Value));
                    if (settings != null && !String.IsNullOrWhiteSpace(settings.Monitor))
                        foreach (Screen screen in Screen.AllScreens)
                            if (String.Equals(screen.DeviceName, settings.Monitor, StringComparison.OrdinalIgnoreCase)) return screen;
                }
            }
            catch (Exception exception)
            {
                if (!(exception is IOException) && !(exception is UnauthorizedAccessException) &&
                    !(exception is ArgumentException) && !(exception is InvalidOperationException)) throw;
            }
            return Screen.PrimaryScreen;
        }

        private static Screen GetLaunchScreen(string[] args, Screen fallback)
        {
            const string prefix = "--monitor=";
            foreach (string argument in args)
            {
                if (!argument.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                int number;
                if (!Int32.TryParse(argument.Substring(prefix.Length), out number) || number < 1) return fallback;
                string deviceName = @"\\.\DISPLAY" + number;
                foreach (Screen screen in Screen.AllScreens)
                    if (String.Equals(screen.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase)) return screen;
                return fallback;
            }
            return fallback;
        }

        private void RememberCurrentScreen()
        {
            if (IsHandleCreated && WindowState != FormWindowState.Minimized)
                lastScreenName = Screen.FromControl(this).DeviceName;
        }

        private void SaveCurrentScreen()
        {
            try
            {
                RememberCurrentScreen();
                if (String.IsNullOrWhiteSpace(lastScreenName)) return;
                Directory.CreateDirectory(Path.GetDirectoryName(settingsPath));
                string json = new JavaScriptSerializer().Serialize(new WindowSettings { Monitor = lastScreenName, Volume = broadcastVolume });
                File.WriteAllText(settingsPath, json, Encoding.UTF8);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private Button MakeButton(string text, string description, bool highlighted)
        {
            Button button = new StageButton();
            button.Text = text;
            button.Dock = DockStyle.Fill;
            button.Margin = new Padding(3, 2, 3, 2);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = highlighted ? 1 : 0;
            button.FlatAppearance.BorderColor = accent;
            button.BackColor = highlighted ? Color.FromArgb(48, 71, 48) : Color.FromArgb(35, 46, 38);
            button.ForeColor = Color.FromArgb(239, 244, 237);
            button.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            button.Cursor = Cursors.Hand;
            button.AccessibleName = description;
            new ToolTip().SetToolTip(button, description);
            return button;
        }

        private async Task InitializeBrowser()
        {
            try
            {
                string profile = Environment.GetEnvironmentVariable("CHESSSTAGE_PROFILE_DIR");
                if (String.IsNullOrWhiteSpace(profile))
                    profile = Path.Combine(Path.GetDirectoryName(settingsPath), "BrowserProfile");
                Directory.CreateDirectory(profile);
                CoreWebView2EnvironmentOptions options = new CoreWebView2EnvironmentOptions();
                options.Language = "en-US";
                environment = await CoreWebView2Environment.CreateAsync(null, profile, options);
                await browser.EnsureCoreWebView2Async(environment);
                browser.CoreWebView2.Settings.AreDevToolsEnabled = false;
                browser.CoreWebView2.Settings.IsStatusBarEnabled = true;
                browser.CoreWebView2.NewWindowRequested += BrowserNewWindowRequested;
                browser.CoreWebView2.SourceChanged += delegate { UpdateAddress(); };
                browser.CoreWebView2.NavigationCompleted += async delegate
                {
                    UpdateAddress();
                    await ApplyTabletState();
                };
                browser.CoreWebView2.WebMessageReceived += BrowserWebMessageReceived;

                string css = ReadResource("ChessStage.tablet.css");
                string script = ReadResource("ChessStage.bootstrap.js");
                script = script.Replace("__TABLET_CSS__", new JavaScriptSerializer().Serialize(css));
                script = script.Replace("__TABLET_ENABLED__", "true");
                script = script.Replace("__INITIAL_VOLUME__", broadcastVolume.ToString(System.Globalization.CultureInfo.InvariantCulture));
                await browser.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(script);
                string timer = ReadResource("ChessStage.desktop-timer.js");
                timer = timer.Replace("__TIMER_CSS__", new JavaScriptSerializer().Serialize(ReadResource("ChessStage.desktop-timer.css")));
                await browser.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(timer);
                audioTimer.Start();
                Navigate(initialUrl);
            }
            catch (Exception exception)
            {
                MessageBox.Show(this, "The browser could not start. Make sure the Microsoft Edge WebView2 Runtime is installed.\n\n" + exception.Message,
                    "Chess Stage", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static string ReadResource(string name)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                if (stream == null) throw new InvalidOperationException("Missing application resource: " + name);
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8)) return reader.ReadToEnd();
            }
        }

        private async Task ApplyTabletState()
        {
            if (browser.CoreWebView2 == null) return;
            try
            {
                string value = tabletEnabled ? "true" : "false";
                string fullscreenValue = fullScreen ? "true" : "false";
                await browser.CoreWebView2.ExecuteScriptAsync("if (document.documentElement) { document.documentElement.classList.toggle('chess-stage-tablet', " + value + "); document.documentElement.classList.toggle('chess-stage-fullscreen', " + fullscreenValue + "); } if (window.__chessStageSetVolume) window.__chessStageSetVolume(" + broadcastVolume + ");");
            }
            catch (InvalidOperationException) { }
            catch (System.Runtime.InteropServices.COMException) { }
        }

        private void UpdateTabletButton()
        {
            tabletButton.Text = tabletEnabled ? "TABLET: ON" : "TABLET: OFF";
            tabletButton.BackColor = tabletEnabled ? Color.FromArgb(48, 71, 48) : Color.FromArgb(35, 46, 38);
            tabletButton.FlatAppearance.BorderSize = tabletEnabled ? 1 : 0;
        }

        private static bool TryChessUri(string input, out Uri uri)
        {
            uri = null;
            if (String.IsNullOrWhiteSpace(input)) return false;
            string value = input.Trim();
            if (value.StartsWith("/", StringComparison.Ordinal)) value = "https://www.chess.com" + value;
            else if (!value.Contains("://")) value = "https://" + value;
            Uri candidate;
            if (!Uri.TryCreate(value, UriKind.Absolute, out candidate)) return false;
            if (candidate.Scheme != Uri.UriSchemeHttps || !candidate.IsDefaultPort || !String.IsNullOrEmpty(candidate.UserInfo)) return false;
            if (!String.Equals(candidate.Host, "chess.com", StringComparison.OrdinalIgnoreCase) &&
                !String.Equals(candidate.Host, "www.chess.com", StringComparison.OrdinalIgnoreCase)) return false;
            uri = candidate;
            return true;
        }

        private void OpenAddress()
        {
            Uri uri;
            if (!TryChessUri(address.Text, out uri))
            {
                MessageBox.Show(this, "Enter a secure Chess.com link, for example:\nhttps://www.chess.com/events", "Open an event", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Navigate(uri.AbsoluteUri);
        }

        private void Navigate(string uri)
        {
            if (browser.CoreWebView2 == null) return;
            browser.CoreWebView2.Navigate(uri);
        }

        private void OpenSignIn()
        {
            string returnTo = EventsUrl;
            Uri current;
            if (browser.Source != null && TryChessUri(browser.Source.AbsoluteUri, out current) &&
                current.AbsolutePath.StartsWith("/events", StringComparison.OrdinalIgnoreCase)) returnTo = current.AbsoluteUri;
            Navigate("https://www.chess.com/login_and_go?returnUrl=" + Uri.EscapeDataString(returnTo));
        }

        private void UpdateAddress()
        {
            if (browser.Source != null && !address.Focused) address.Text = browser.Source.AbsoluteUri;
        }

        private void BrowserWebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            Uri source;
            if (!TryChessUri(e.Source, out source)) return;
            string message;
            try { message = e.TryGetWebMessageAsString(); }
            catch (ArgumentException) { return; }
            if (message == "chess-stage-key-f11" || (fullScreen && message == "chess-stage-key-escape")) ToggleFullScreen();
            const string volumePrefix = "chess-stage-volume:";
            int value;
            if (message.StartsWith(volumePrefix, StringComparison.Ordinal) && Int32.TryParse(message.Substring(volumePrefix.Length), out value) && value >= 0 && value <= 100)
            {
                broadcastVolume = value;
                ApplyAudioVolume();
            }
        }

        private void ApplyAudioVolume()
        {
            if (browser.CoreWebView2 == null) return;
            try { audioVolume.Apply(browser.CoreWebView2.BrowserProcessId, broadcastVolume); }
            catch (COMException) { }
            catch (UnauthorizedAccessException) { }
            catch (InvalidOperationException) { }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F11 || (fullScreen && keyData == Keys.Escape)) { ToggleFullScreen(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private async void ToggleFullScreen()
        {
            if (!fullScreen)
            {
                previousBorder = FormBorderStyle;
                previousWindowState = WindowState;
                previousBounds = Bounds;
                fullScreenBounds = Screen.FromControl(this).Bounds;
                WindowState = FormWindowState.Normal;
                FormBorderStyle = FormBorderStyle.None;
                Bounds = fullScreenBounds;
                toolbar.Visible = false;
                fullScreen = true;
            }
            else
            {
                FormBorderStyle = previousBorder;
                Bounds = previousWindowState == FormWindowState.Maximized ? fullScreenBounds : previousBounds;
                WindowState = previousWindowState;
                toolbar.Visible = true;
                fullScreen = false;
            }
            browser.Focus();
            await ApplyTabletState();
        }

        private async void BrowserNewWindowRequested(object sender, CoreWebView2NewWindowRequestedEventArgs e)
        {
            CoreWebView2Deferral deferral = e.GetDeferral();
            try
            {
                Uri uri;
                if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out uri) ||
                    (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
                {
                    e.Handled = true;
                    return;
                }
                BrowserPopup popup = new BrowserPopup(environment);
                await popup.InitializeAsync();
                e.NewWindow = popup.View.CoreWebView2;
                e.Handled = true;
                popup.Show(this);
            }
            catch (Exception exception)
            {
                e.Handled = true;
                MessageBox.Show(this, "The new browser window could not be opened.\n\n" + exception.Message, "Chess Stage", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally { deferral.Complete(); }
        }

        private void ShowHelp()
        {
            MessageBox.Show(this,
                "1. Choose EVENTS or paste a Chess.com event or game link.\n" +
                "2. Choose SIGN IN to use your Chess.com account in this app.\n" +
                "3. Open a game. TABLET enlarges its board, clocks and moves.\n" +
                "4. Press F11 for full screen; press Esc or F11 to return.\n\n" +
                "Chess.com provides the games, clocks, analysis and classifications. Their availability depends on the event and your account.\n\n" +
                "The app reopens on the monitor where it was closed. It uses its own browser profile, separate from Firefox and other browsers. You can hide a broadcast video using Chess.com's video button.\n\n" +
                "Chess Stage is an independent app and is not affiliated with Chess.com.",
                "Using Chess Stage", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    internal sealed class BrandMark : Control
    {
        public BrandMark()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (Brush light = new SolidBrush(Color.FromArgb(182, 211, 158)))
            using (Brush dark = new SolidBrush(Color.FromArgb(74, 96, 76)))
            using (Font title = new Font("Segoe UI", 10.5f, FontStyle.Bold))
            using (Font subtitle = new Font("Segoe UI", 7.5f, FontStyle.Bold))
            {
                int y = Math.Max(4, (Height - 29) / 2);
                e.Graphics.FillRectangle(light, 2, y, 12, 12);
                e.Graphics.FillRectangle(dark, 16, y, 12, 12);
                e.Graphics.FillRectangle(dark, 2, y + 14, 12, 12);
                e.Graphics.FillRectangle(light, 16, y + 14, 12, 12);
                TextRenderer.DrawText(e.Graphics, "CHESS STAGE", title, new Rectangle(38, y - 2, Width - 38, 20),
                    Color.FromArgb(237, 243, 231), TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                TextRenderer.DrawText(e.Graphics, "EVENT DISPLAY", subtitle, new Rectangle(39, y + 17, Width - 39, 15),
                    Color.FromArgb(151, 171, 151), TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            }
        }
    }

    internal sealed class StageButton : Button
    {
        private bool hovered;
        private bool pressed;

        public StageButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent == null ? BackColor : Parent.BackColor);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle bounds = new Rectangle(1, 1, Math.Max(1, Width - 3), Math.Max(1, Height - 3));
            Color fill = pressed ? ControlPaint.Dark(BackColor, 0.15f) : hovered ? ControlPaint.Light(BackColor, 0.12f) : BackColor;
            using (GraphicsPath shape = RoundedRectangle(bounds, 8))
            using (Brush brush = new SolidBrush(fill))
            {
                e.Graphics.FillPath(brush, shape);
                if (FlatAppearance.BorderSize > 0 || (Focused && ShowFocusCues))
                    using (Pen border = new Pen(FlatAppearance.BorderColor)) e.Graphics.DrawPath(border, shape);
            }
            TextRenderer.DrawText(e.Graphics, Text, Font, bounds, Enabled ? ForeColor : SystemColors.GrayText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private static GraphicsPath RoundedRectangle(Rectangle rect, int radius)
        {
            int diameter = Math.Max(2, Math.Min(radius * 2, Math.Min(rect.Width, rect.Height)));
            var path = new GraphicsPath();
            path.AddArc(rect.Left, rect.Top, diameter, diameter, 180, 90);
            path.AddArc(rect.Right - diameter, rect.Top, diameter, diameter, 270, 90);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(rect.Left, rect.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    }

    internal sealed class BrowserPopup : Form
    {
        private readonly CoreWebView2Environment environment;
        private readonly TextBox location;
        public WebView2 View { get; private set; }

        public BrowserPopup(CoreWebView2Environment environment)
        {
            this.environment = environment;
            Text = "Chess Stage — browser window";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(900, 750);
            MinimumSize = new Size(500, 450);
            location = new TextBox { Dock = DockStyle.Top, ReadOnly = true, Height = 32, Font = new Font("Segoe UI", 10f) };
            View = new WebView2 { Dock = DockStyle.Fill };
            Controls.Add(View);
            Controls.Add(location);
        }

        public async Task InitializeAsync()
        {
            await View.EnsureCoreWebView2Async(environment);
            View.CoreWebView2.SourceChanged += delegate { if (View.Source != null) location.Text = View.Source.AbsoluteUri; };
        }
    }
}
