using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace SoloStone
{
    // Remix 9.5: the ChronoClash launcher. The window is a page (remix/launcher/index.html) in Windows' own WebView2; what it may do is still
    // decided by LauncherModel and done by LauncherRunner, as in the classic window. It opens only when the installation has a "launcher" folder
    // beside "app" with the page, its media and Microsoft's WebView2 libraries. Without it, on any failure, or with Shift held, the
    // classic window opens instead.
    internal static class WebLauncher
    {
        static string folder;
        // An update can only change the app folder, so a newer page comes whole (page, media and libraries) in app\media\launcher.
        internal static string Folder(string root) {
            string updated = Path.Combine(root, "app", "media", "launcher");
            return File.Exists(Path.Combine(updated, "index.html")) && File.Exists(Path.Combine(updated, "WebView2Loader.dll")) ? updated : Path.Combine(root, "launcher");
        }
        internal static bool Wanted(string root) {
            folder = Folder(root);
            return (Control.ModifierKeys & Keys.Shift) == 0 && File.Exists(Path.Combine(folder, "index.html")) && File.Exists(Path.Combine(folder, "WebView2Loader.dll"));
        }
        // The libraries are not in the app folder, whose files a release fixes.
        internal static string Library(string name) {
            if (folder == null || !name.StartsWith("Microsoft.Web.WebView2.", StringComparison.Ordinal) || name.IndexOfAny(new[] { '/', '\\', ':' }) >= 0) return null;
            string file = Path.Combine(folder, name + ".dll");
            return File.Exists(file) ? file : null;
        }
        // False: open the classic window.
        internal static bool Run(Options options, out int code) {
            code = 0;
            try { return Open(options, out code); }
            catch (Exception e) when (e is IOException || e is BadImageFormatException || e is TypeLoadException || e is InvalidOperationException || e is ExternalException) {
                InstallerLog.Write(options.Root, "The ChronoClash window did not open: " + e.Message); return false;
            }
        }
        internal static bool WizardWanted(string root) => Wanted(root) && File.Exists(Path.Combine(folder, "install.html"));
        // False: open the classic setup window, from what is on the disk by then.
        internal static bool RunWizard(IWizardOps ops, InstallState state, string root, out int code, out bool open) {
            code = 0; open = false;
            try { return OpenWizard(ops, state, root, out code, out open); }
            catch (Exception e) when (e is IOException || e is BadImageFormatException || e is TypeLoadException || e is InvalidOperationException || e is ExternalException) {
                InstallerLog.Write(root, "The setup page did not open: " + e.Message); return false;
            }
        }
        [MethodImpl(MethodImplOptions.NoInlining)] static bool OpenWizard(IWizardOps ops, InstallState state, string root, out int code, out bool open) {
            using (var form = new WebWizardForm(ops, state, root, ReleaseInfo.TryRead(AppDomain.CurrentDomain.BaseDirectory)?.Version)) {
                Application.Run(form);
                code = form.ExitCode; open = form.OpenLauncher;
                return !form.Classic;
            }
        }
        [MethodImpl(MethodImplOptions.NoInlining)] static bool Open(Options options, out int code) {
            using (var form = new WebLauncherForm(new WindowsLauncherOps(options.Root, options.AfterHelper), options.Root, options.AcceptWarning)) {
                Application.Run(form);
                code = form.ExitCode; options.ContinueUpdate = form.ContinueUpdate;
                return !form.Classic;
            }
        }
    }

    // While the new version takes the app folder's place no launcher can run from it, so the helper stands in with the picture the launcher
    // left as it closed: the same window, at the same place, with its bar moving. It must need nothing from WebView2, which the helper has not.
    [DataContract] internal sealed class UpdateCover
    {
        [DataMember(Name = "track")] public int[] Track = null;    // the bar inside the picture, in its pixels
        [DataMember(Name = "a")] public string From = null;
        [DataMember(Name = "b")] public string To = null;
        [DataMember(Name = "bounds")] public int[] Bounds;
        [DataMember(Name = "pid")] public int Pid;          // the launcher that left it: an older picture is never shown
        Form window; Image image; PictureBox strip; System.Windows.Forms.Timer moving; Control[] under; Size size;
        static string Folder(string root) => Path.Combine(root, "cache", "launcher");
        static string Facts(string root) => Path.Combine(Folder(root), "update.json");
        static string Picture(string root) => Path.Combine(Folder(root), "update.jpg");
        internal static void Clear(string root) { File.Delete(Facts(root)); File.Delete(Picture(root)); }
        internal static void Leave(string root, string look, Rectangle bounds, byte[] picture) {
            var cover = JsonBytes.Parse<UpdateCover>(System.Text.Encoding.UTF8.GetBytes(look));
            cover.Bounds = new[] { bounds.X, bounds.Y, bounds.Width, bounds.Height }; cover.Pid = Process.GetCurrentProcess().Id;
            File.WriteAllBytes(Picture(root), picture);
            Atomic.Save(Facts(root), cover);
        }
        // Null, and the window as it is, when there is no picture to show.
        internal static UpdateCover Put(Form window, string root, int pid) {
            try {
                var cover = Atomic.TryRead<UpdateCover>(Facts(root));
                if (cover == null || cover.Pid != pid || cover.Bounds?.Length != 4 || cover.Track?.Length != 4) return null;
                var bounds = new Rectangle(cover.Bounds[0], cover.Bounds[1], cover.Bounds[2], cover.Bounds[3]);
                if (!Screen.FromRectangle(bounds).Bounds.IntersectsWith(bounds)) return null;
                var image = Image.FromStream(new MemoryStream(File.ReadAllBytes(Picture(root))));
                Color from = ColorTranslator.FromHtml(cover.From), to = ColorTranslator.FromHtml(cover.To);
                Clear(root);
                cover.Show(window, root, bounds, image, from, to);
                return cover;
            } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidOperationException || e is ArgumentException || e is SerializationException || e is FormatException || e is ExternalException || e is OutOfMemoryException) {
                InstallerLog.Write(root, "The window's picture could not be shown: " + e.GetType().Name); return null;
            }
        }
        void Show(Form owner, string root, Rectangle bounds, Image picture, Color from, Color to) {
            window = owner; image = picture; size = owner.Size;
            under = new Control[owner.Controls.Count]; owner.Controls.CopyTo(under, 0);
            foreach (var control in under) control.Visible = false;
            string icon = Path.Combine(root, "chronoclash.ico");
            if (File.Exists(icon)) owner.Icon = new Icon(icon);
            owner.TopMost = false; owner.FormBorderStyle = FormBorderStyle.None; owner.StartPosition = FormStartPosition.Manual; owner.Bounds = bounds;
            owner.BackgroundImageLayout = ImageLayout.Stretch; owner.BackgroundImage = image;
            owner.HandleCreated += (s, e) => { if (window != null) Round(owner.Handle); };
            var track = new Rectangle(Track[0], Track[1], Math.Max(40, Track[2]), Math.Max(2, Track[3]));
            // The page's own moving bar: there and back, 1.2 s each way. Drawn in one buffered strip, so it leaves no trail.
            var clock = Stopwatch.StartNew();
            strip = new PictureBox { Bounds = track };
            strip.Paint += (s, e) => {
                e.Graphics.DrawImage(image, strip.ClientRectangle, track, GraphicsUnit.Pixel);
                int width = track.Width * 26 / 100;
                var bar = new Rectangle((int)((track.Width - width) * (1 - Math.Cos(Math.PI * clock.ElapsedMilliseconds / 1200)) / 2), 0, width, track.Height);
                using (var brush = new System.Drawing.Drawing2D.LinearGradientBrush(bar, from, to, 0f)) e.Graphics.FillRectangle(brush, bar);
            };
            owner.Controls.Add(strip);
            moving = new System.Windows.Forms.Timer { Interval = 15 };
            moving.Tick += (s, e) => strip.Invalidate();
            moving.Start();
            owner.Shown += (s, e) => owner.Activate();
        }
        // Something went wrong: back to the plain window, which says what.
        internal void Remove() {
            moving.Dispose(); strip.Dispose();
            window.BackgroundImage = null; image.Dispose();
            window.FormBorderStyle = FormBorderStyle.FixedDialog; window.Size = size; window.TopMost = true;
            var area = Screen.FromControl(window).WorkingArea;
            window.Location = new Point(area.X + (area.Width - size.Width) / 2, area.Y + (area.Height - size.Height) / 2);
            foreach (var control in under) control.Visible = true;
            window = null;
        }
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
        internal static void Round(IntPtr handle) {
            int round = 2;
            try { DwmSetWindowAttribute(handle, 33, ref round, sizeof(int)); } catch (Exception error) when (error is DllNotFoundException || error is EntryPointNotFoundException) { }
        }
    }

    // A window that is one page of the "launcher" folder.
    internal abstract class WebPageForm : Form
    {
        const string Host = "https://launcher.solostone/";
        static bool loaded;
        readonly string page;
        protected readonly string root;
        protected readonly WebView2 web = new WebView2 { Dock = DockStyle.Fill };
        protected readonly System.Windows.Forms.Timer patience = new System.Windows.Forms.Timer { Interval = 20000 };
        protected bool started, broken;
        internal bool Classic { get; private protected set; }
        protected abstract void Do(string message);
        protected abstract void Render();
        protected abstract void ToClassic(string problem);

        protected WebPageForm(string root, string page, string name, string title, int pageWidth = 1280) {
            this.root = root; this.page = page;
            Name = name; Text = title; FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None;
            BackColor = web.DefaultBackgroundColor = Color.FromArgb(13, 11, 20);
            string icon = Path.Combine(root, "chronoclash.ico");
            try { Icon = File.Exists(icon) ? new Icon(icon) : Ui.AppIcon(); } catch (Exception e) when (e is ArgumentException || e is IOException) { Icon = Ui.AppIcon(); }
            var area = Screen.FromPoint(Cursor.Position).WorkingArea;
            int width = (int)Math.Min(pageWidth * DeviceDpi / 96.0, Math.Min(area.Width * 0.94, area.Height * 0.94 * pageWidth / 720)), height = width * 720 / pageWidth;
            Bounds = new Rectangle(area.X + (area.Width - width) / 2, area.Y + (area.Height - height) / 2, width, height);
            Controls.Add(web);
            patience.Tick += (s, e) => { patience.Stop(); if (!started) ToClassic("the page did not answer"); };
            Shown += async (s, e) => {
                Activate(); patience.Start();
                try { await LoadPage(); } catch (Exception error) { ToClassic(error.Message); }
            };
            // Nothing is drawn or played behind a minimized window: the game needs the machine.
            Resize += (s, e) => Sleep(WindowState == FormWindowState.Minimized);
        }

        // A borderless window that the taskbar can still minimize, with Windows 11's rounded corners.
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.Style |= 0x20000 | 0x80000; return p; } }
        protected override void OnHandleCreated(EventArgs e) {
            base.OnHandleCreated(e);
            UpdateCover.Round(Handle);
        }

        async Task LoadPage() {
            string folder = WebLauncher.Folder(root);
            // Setup and the launcher can open one after the other in one process, and the library is loaded once.
            if (!loaded) { CoreWebView2Environment.SetLoaderDllFolderPath(folder); loaded = true; }
            // Its music may start by itself, and the browser part has no business of its own on the network.
            var environment = await CoreWebView2Environment.CreateAsync(null, Path.Combine(root, "cache", "launcher"),
                new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required --disable-background-networking --disable-component-update"));
            await web.EnsureCoreWebView2Async(environment);
            var core = web.CoreWebView2; var settings = core.Settings;
            settings.AreDefaultContextMenusEnabled = settings.AreDevToolsEnabled = settings.IsZoomControlEnabled = settings.IsStatusBarEnabled = false;
            settings.AreBrowserAcceleratorKeysEnabled = settings.IsPinchZoomEnabled = settings.IsPasswordAutosaveEnabled = settings.IsGeneralAutofillEnabled = false;
            settings.IsReputationCheckingRequired = false;
            settings.IsNonClientRegionSupportEnabled = true;   // the page says where the window is dragged from
            core.SetVirtualHostNameToFolderMapping("launcher.solostone", folder, CoreWebView2HostResourceAccessKind.DenyCors);
            core.NavigationStarting += (s, e) => { if (!e.Uri.StartsWith(Host, StringComparison.Ordinal)) e.Cancel = true; };
            core.NewWindowRequested += (s, e) => { e.Handled = true; OpenLink(e.Uri); };
            core.WebMessageReceived += (s, e) => { if (e.Source.StartsWith(Host, StringComparison.Ordinal)) Do(e.TryGetWebMessageAsString()); };
            core.ProcessFailed += (s, e) => { if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited || e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) { broken = true; Ui.Post(this, Render); } };
            core.Navigate(Host + page);
        }

        protected void Send<T>(T state) where T : class {
            if (started && web.CoreWebView2 != null) web.CoreWebView2.PostWebMessageAsJson(System.Text.Encoding.UTF8.GetString(JsonBytes.ToBytes(state)));
        }

        static void OpenLink(string address) {
            if (!Uri.TryCreate(address, UriKind.Absolute, out Uri link) || link.Scheme != Uri.UriSchemeHttps) return;
            try { Process.Start(new ProcessStartInfo(link.AbsoluteUri) { UseShellExecute = true })?.Dispose(); } catch (System.ComponentModel.Win32Exception) { }
        }

        async void Sleep(bool asleep) {
            if (web.CoreWebView2 == null || broken) return;
            try {
                web.Visible = !asleep;
                if (asleep) { await Task.Delay(700); if (WindowState == FormWindowState.Minimized) await web.CoreWebView2.TrySuspendAsync(); }
                else if (web.CoreWebView2.IsSuspended) web.CoreWebView2.Resume();
                if (!asleep) Render();
            } catch (Exception e) when (e is InvalidOperationException || e is COMException) { }
        }

        protected override void Dispose(bool disposing) {
            if (disposing && !IsDisposed) patience.Dispose();
            base.Dispose(disposing);
        }
    }

    // What the page is told after every change.
    [DataContract] internal sealed class WebLauncherState
    {
        [DataMember(Name = "version")] public string Version;
        [DataMember(Name = "original")] public string Original;      // the SoloStone release installed on its own, or null
        [DataMember(Name = "mode")] public string Mode;              // the page's side: "chrono" or "balance"
        [DataMember(Name = "phase")] public string Phase;
        [DataMember(Name = "update")] public string Update;
        [DataMember(Name = "updateText")] public string UpdateText;
        [DataMember(Name = "offered")] public string Offered;
        [DataMember(Name = "updating")] public string Updating;      // "download" or "install" while the chosen update runs, or null
        [DataMember(Name = "canSkip")] public bool CanSkip;
        [DataMember(Name = "notice")] public string Notice;
        [DataMember(Name = "problem")] public bool Problem;
        [DataMember(Name = "canPlay")] public bool CanPlay;
        [DataMember(Name = "classic")] public bool Classic;          // something only the classic window can settle
    }

    internal sealed class WebLauncherForm : WebPageForm
    {
        readonly WindowsLauncherOps ops; readonly LauncherModel model; readonly LauncherRunner runner;
        readonly CancellationTokenSource skipUpdate = new CancellationTokenSource();
        CancellationTokenSource applying;
        internal string ContinueUpdate { get; private set; }
        // Remix 9.7: from START to the game's first window.
        readonly System.Windows.Forms.Timer game = new System.Windows.Forms.Timer { Interval = 100 };
        readonly string original;
        bool balance;
        internal int ExitCode => model.ExitCode;

        internal WebLauncherForm(WindowsLauncherOps ops, string root, bool warningPreAccepted) : base(root, "index.html", "launcher", "ChronoClash", 1504) {
            this.ops = ops;
            model = new LauncherModel(warningPreAccepted);
            runner = new LauncherRunner(model, ops, a => Ui.Post(this, () => { a(); Render(); }));
            original = OriginalVersion();
            balance = Balanced(root);
            game.Tick += (s, e) => { if (GameShown()) { game.Stop(); WindowState = FormWindowState.Minimized; } };
            FormClosing += (s, e) => {
                if (Classic || model.CanClose && model.Phase != LauncherPhase.Running) return;
                e.Cancel = true;
                if (model.Phase == LauncherPhase.Running) WindowState = FormWindowState.Minimized;
            };
        }

        protected override void Do(string message) {
            switch (message) {
                case "ready":
                    if (started) { Render(); return; }
                    started = true; patience.Stop(); Render();
                    Background(() => { runner.Start(skipUpdate.Token); });
                    break;
                case "play": Play(); break;
                case "update": StartUpdate(); break;
                case "skip": if (model.CanOffer) runner.Later(); else if (CanSkip) { Skipping.Cancel(); Render(); } break;
                case "classic": ToClassic(null); break;
                case "original": OpenOriginal(); break;
                case "mode:chrono": case "mode:balance": SetMode(message == "mode:balance"); break;
                case "minimize": WindowState = FormWindowState.Minimized; break;
                case "close": Close(); break;
            }
        }

        void Background(Action work) {
            Task.Run(() => {
                try { work(); }
                catch (Exception e) { string message = Messages.Friendly(e); Ui.Post(this, () => { model.Failure(message); model.Ready(); Render(); }); }
            });
        }

        // The next START opens the game in this mode; a game already open keeps its own.
        void SetMode(bool on) {
            if (!model.CanChangeMode) { Render(); return; }
            try { Settings.SaveMode(root, on); }
            catch (Exception e) when (Messages.Expected(e)) { InstallerLog.Write(root, "The mode was not saved: " + e.Message); }
            balance = Balanced(root); Render();
        }
        static bool Balanced(string root) {
            try { return Settings.Load(root).Mode == Settings.Balance; } catch (Exception e) when (Messages.Expected(e)) { return false; }
        }

        CancellationTokenSource Skipping => model.Update == UpdateUi.Applying && applying != null ? applying : skipUpdate;
        bool CanSkip => model.CanSkip && !Skipping.IsCancellationRequested;
        // The whole update, here: only its question, if it has one, goes to the classic window, which opens on it.
        void StartUpdate() {
            if (!model.ChooseUpdate()) return;
            applying?.Dispose(); applying = new CancellationTokenSource();
            var token = applying.Token; Render();
            Background(() => {
                runner.UpdateNow(token, () => {
                    // Close the cancellation window on the UI thread before the helper can take over.
                    Invoke(new Action(() => { if (!token.IsCancellationRequested) { model.UpdateCommitting(); Render(); } }));
                    if (!token.IsCancellationRequested) LeavePicture();
                });
                Ui.Post(this, () => { if (model.UpdateNeedsClassic) { ContinueUpdate = model.ChosenUpdate; ToClassic(null); } });
            });
        }
        // This window closes for the swap; the helper shows its picture meanwhile. Only looks: without it the helper has a small window.
        void LeavePicture() {
            try { ((Task)Invoke(new Func<Task>(TakePicture))).Wait(3000); }
            catch (Exception e) when (e is AggregateException || e is InvalidOperationException || e is ExternalException || e is IOException || e is UnauthorizedAccessException) { InstallerLog.Write(root, "The window's picture was not kept: " + e.GetType().Name); }
        }
        const string Look = "(()=>{const f=document.getElementById('fill'),t=document.getElementById('track'),r=t.getBoundingClientRect(),c=getComputedStyle(t),d=devicePixelRatio;f.style.visibility='hidden';"
            + "return{track:[r.x*d,r.y*d,r.width*d,r.height*d].map(Math.round),a:c.getPropertyValue('--a').trim(),b:c.getPropertyValue('--b').trim()}})()";
        async Task TakePicture() {
            UpdateCover.Clear(root);
            if (broken || web.CoreWebView2 == null || WindowState == FormWindowState.Minimized) return;
            await Task.Delay(120);   // the page draws its last words
            string look = await web.CoreWebView2.ExecuteScriptAsync(Look);
            await Task.Delay(60);
            using (var image = new MemoryStream()) {
                await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Jpeg, image);
                UpdateCover.Leave(root, look, Bounds, image.ToArray());
            }
            await web.CoreWebView2.ExecuteScriptAsync("document.getElementById('fill').style.visibility=''");
        }

        void Play() {
            if (!model.CanPlay) return;
            bool acceptWarning = model.WarningConfirmed;
            Background(() => {
                runner.Play(acceptWarning);
                Ui.Post(this, () => { if (model.Phase == LauncherPhase.Closing) Close(); });
            });
        }

        // The classic window starts over (it checks the installation again), so this one must be at rest first.
        protected override void ToClassic(string problem) {
            if (problem != null) InstallerLog.Write(root, "The ChronoClash window gave way to the classic one: " + problem);
            else if (!model.Idle && model.Phase != LauncherPhase.NotInstalled) return;
            Classic = true; Close();
        }

        static string OriginalRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SoloStone");
        string OriginalVersion() {
            try {
                if (Safety.Same(Path.GetFullPath(root), OriginalRoot) || !File.Exists(Path.Combine(OriginalRoot, "app", "SoloStone.exe"))) return null;
                return InstallRecord.Load(OriginalRoot).ReleaseVersion;
            } catch (Exception e) when (Messages.Expected(e) || e is SerializationException) { return null; }
        }
        // SoloStone itself is another installation: its own launcher opens and decides everything there.
        void OpenOriginal() {
            if (original == null || !model.Idle) return;
            string app = Path.Combine(OriginalRoot, "app");
            try { Process.Start(new ProcessStartInfo(Path.Combine(app, "SoloStone.exe")) { UseShellExecute = false, WorkingDirectory = app })?.Dispose(); Close(); }
            catch (System.ComponentModel.Win32Exception e) { model.Failure("SoloStone did not open. " + e.Message); Render(); }
        }

        // The launcher steps aside as the game's window appears, not when the plugin reports seconds later. No other Hearthstone can be
        // running: a launch refuses to start beside one.
        static bool GameShown() {
            bool shown = false;
            foreach (var process in Process.GetProcessesByName("Hearthstone"))
                using (process) try { shown |= process.MainWindowHandle != IntPtr.Zero; } catch (InvalidOperationException) { }
            return shown;
        }

        LauncherPhase last = LauncherPhase.Starting;
        protected override void Render() {
            if (IsDisposed || Classic) return;
            if (last != model.Phase) {
                if (model.Phase == LauncherPhase.Running) WindowState = FormWindowState.Minimized;
                else if ((last == LauncherPhase.Running || last == LauncherPhase.Launching) && model.Phase == LauncherPhase.Ready) { WindowState = FormWindowState.Normal; Activate(); }
                game.Enabled = model.Phase == LauncherPhase.Launching;
                last = model.Phase;
            }
            if (broken) { if (model.Idle) ToClassic("the page stopped"); return; }
            if (!started || web.CoreWebView2 == null) return;
            var state = new WebLauncherState {
                Version = model.Report?.ReleaseVersion, Original = original, Mode = balance ? "balance" : "chrono", Phase = model.Phase.ToString(), Update = model.Update.ToString(), UpdateText = model.UpdateText, Offered = model.UpdateRunning ? model.ChosenUpdate : model.OfferedVersion,
                Updating = !model.UpdateRunning ? null : model.Update == UpdateUi.Committing || model.Update == UpdateUi.Swapped ? "install" : "download", CanSkip = CanSkip,
                Notice = model.UpdateProblem ?? model.Notice, Problem = model.NoticeIsProblem || model.UpdateProblem != null, CanPlay = model.CanPlay,
                Classic = model.Phase == LauncherPhase.NotInstalled || model.Idle && !model.CanPlay || model.FirewallProblem || model.OffersBackup,
            };
            if (state.Classic && state.Notice.Length == 0) state.Notice = model.Headline;
            Send(state);
        }

        protected override void Dispose(bool disposing) {
            if (disposing && !IsDisposed) { game.Dispose(); skipUpdate.Cancel(); applying?.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
