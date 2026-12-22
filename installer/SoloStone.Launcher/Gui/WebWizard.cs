using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SoloStone
{
    // What the setup page is told after every change.
    [DataContract] internal sealed class WebWizardState
    {
        [DataMember(Name = "screen")] public string Screen;          // home, run or done
        [DataMember(Name = "version")] public string Version;
        [DataMember(Name = "source")] public string Source;
        [DataMember(Name = "sourceState")] public string SourceState; // none, checking, ok, warning or bad
        [DataMember(Name = "sourceText")] public string SourceText;
        [DataMember(Name = "accepted")] public bool Accepted;
        [DataMember(Name = "target")] public string Target;
        [DataMember(Name = "targetState")] public string TargetState; // checking, ok or bad
        [DataMember(Name = "targetText")] public string TargetText;
        [DataMember(Name = "canInstall")] public bool CanInstall;
        [DataMember(Name = "phase")] public string Phase;
        [DataMember(Name = "permission")] public bool Permission;     // Windows is asking right now
        [DataMember(Name = "rows")] public string[] Rows;
        [DataMember(Name = "message")] public string Message;
        [DataMember(Name = "stopping")] public bool Stopping;
        [DataMember(Name = "removing")] public bool Removing;
        [DataMember(Name = "done")] public long Done;
        [DataMember(Name = "total")] public long Total;
        [DataMember(Name = "canCancel")] public bool CanCancel;
        [DataMember(Name = "canRetry")] public bool CanRetry;
        [DataMember(Name = "retry")] public string Retry;
        [DataMember(Name = "canRemove")] public bool CanRemove;
        [DataMember(Name = "canLog")] public bool CanLog;
    }

    // ChronoClash's setup window: the page remix/launcher/install.html, with the look of the launcher. WizardModel decides and WizardRunner
    // works, as in the classic window; the two folders are chosen on one screen, so INSTALL walks the model through its pages at once.
    internal sealed class WebWizardForm : WebPageForm
    {
        readonly IWizardOps ops; readonly WizardModel model; readonly WizardRunner runner; readonly string version;
        readonly System.Windows.Forms.Timer again = new System.Windows.Forms.Timer { Interval = 2000 };
        CancellationTokenSource cts;
        bool removing;
        internal int ExitCode => model.ExitCode;
        internal bool OpenLauncher => model.OpenLauncherAfter;

        internal WebWizardForm(IWizardOps ops, InstallState startState, string root, string version) : base(root, "install.html", "wizard", PublicNames.Product + " setup") {
            this.ops = ops; this.version = version;
            model = new WizardModel(ops.DefaultTarget, ops.UpdatesConfigured);
            runner = new WizardRunner(model, ops, a => Ui.Post(this, () => { a(); Render(); }));
            if (startState == InstallState.Pending)
                model.StartRecovery("An earlier setup stopped before it finished. Try again to finish it, or remove the partial copy and start over.", startState);
            // The game or Battle.net was open: look again until it is closed.
            again.Tick += (s, e) => { again.Stop(); if (model.Page != WizardPage.Run && model.Verdict?.RetryRunning == true && !model.Checking) CheckSource(model.Source); };
            FormClosing += (s, e) => {
                if (Classic) return;
                if (model.Phase == RunPhase.Running || removing) {
                    // A running copy stops through its token, never by killing the window.
                    e.Cancel = true; Stop(); return;
                }
                if (model.Page != WizardPage.Run && !model.Closed) model.CancelWizard();
            };
        }

        protected override void Do(string message) {
            switch (message) {
                case "ready":
                    if (started) { Render(); return; }
                    started = true; patience.Stop(); Home(); Render(); break;
                case "source": if (AtHome) Browse(model.Source, false, "Choose the folder where Hearthstone is installed.", CheckSource); break;
                case "target": if (AtHome) Browse(model.Target, true, "Choose or create the folder for the offline copy.", CheckTarget); break;
                case "accept": model.AcceptWarning(!model.WarningAccepted); Render(); break;
                case "install": Install(); break;
                case "retry": if (model.CanRetry && !removing) StartRun(); break;
                case "remove": Remove(); break;
                case "log": OpenLog(); break;
                case "cancel": Stop(); break;
                case "open": if (model.CanOpenSoloStone) { model.RequestOpenLauncher(); Close(); } break;
                case "minimize": WindowState = FormWindowState.Minimized; break;
                case "close": Close(); break;
            }
        }
        bool AtHome => model.Page != WizardPage.Run;

        // ---- The two folders ----
        void Home() {
            if (!AtHome || model.Source.Length != 0) return;
            CheckTarget(model.Target);
            int generation = model.BeginSourceCheck("");
            looking = true;
            Task.Run(() => {
                string[] found = new string[0]; string failure = null;
                try { found = ops.FindClients(); } catch (Exception e) { failure = Messages.Friendly(e); }
                Ui.Post(this, () => {
                    looking = false;
                    if (!model.FinishSourceCheck(generation, null)) return;
                    if (failure != null) ops.Log("Looking for Hearthstone failed: " + failure);
                    string selected = Discovery.Prefill("", found);
                    if (selected.Length != 0) CheckSource(selected); else Render();
                });
            });
        }
        bool looking;
        void CheckSource(string path) {
            again.Stop();
            int generation = model.BeginSourceCheck(path);
            Render();
            Task.Run(() => {
                Verdict verdict = null; string failure = null;
                try { verdict = ops.CheckClient(path); } catch (Exception e) { failure = Messages.Friendly(e); }
                Ui.Post(this, () => {
                    if (!(failure != null ? model.FailSourceCheck(generation, failure) : model.FinishSourceCheck(generation, verdict))) return;
                    if (model.Verdict?.RetryRunning == true) again.Start();
                    CheckTarget(model.Target);   // how much space it needs depends on the source
                });
            });
        }
        void CheckTarget(string path) {
            int generation = model.BeginTargetCheck(path);
            string source = model.Source;
            Render();
            Task.Run(() => {
                TargetResult result = null; string failure = null;
                try { result = ops.CheckTarget(path, source); } catch (Exception e) { failure = Messages.Friendly(e); }
                Ui.Post(this, () => { if (failure != null) model.FailTargetCheck(generation, failure); else model.FinishTargetCheck(generation, result); Render(); });
            });
        }
        void Browse(string current, bool create, string description, Action<string> chosen) {
            using (var picker = new FolderBrowserDialog { Description = description, ShowNewFolderButton = create, SelectedPath = Directory.Exists(current) ? current : "" })
                if (picker.ShowDialog(this) == DialogResult.OK && AtHome) chosen(picker.SelectedPath);
        }

        // ---- The installation ----
        bool CanInstall => AtHome && model.SourceOk && model.TargetOk;
        void Install() {
            if (!CanInstall) return;
            while (AtHome && model.Next()) { }
            if (!AtHome) StartRun();
        }
        void StartRun() {
            cts?.Dispose(); cts = new CancellationTokenSource();
            var args = model.Args(); var token = cts.Token;
            model.RunStarted();
            Render();
            Task.Run(() => runner.Run(args, token));
        }
        void Stop() { if (model.RequestCancel()) cts?.Cancel(); Render(); }
        void Remove() {
            if (!model.CanRemovePartial || removing) return;
            removing = true; Render();
            Task.Run(() => { runner.RemovePartial(); Ui.Post(this, () => { removing = false; Home(); Render(); }); });
        }
        void OpenLog() {
            if (!File.Exists(ops.LogPath)) return;
            try { Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "notepad.exe"), FirewallPlan.Quote(ops.LogPath)) { UseShellExecute = false })?.Dispose(); }
            catch (Exception e) when (e is InvalidOperationException || e is System.ComponentModel.Win32Exception) { }
        }

        // The classic window takes over from what is on the disk, so nothing may be running.
        protected override void ToClassic(string problem) {
            if (model.Phase == RunPhase.Running || removing) return;
            InstallerLog.Write(root, "The " + PublicNames.Product + " setup window gave way to the classic one: " + problem);
            Classic = true; Close();
        }

        // ---- What the page shows ----
        // The rules speak of SoloStone; paths and file names stay as they are.
        static string Named(string text) => Regex.Replace(text ?? "", @"(?<![\w\\/.])SoloStone(?![\w\\/.-]\w)", PublicNames.Product);
        static string Short(string v) => string.IsNullOrEmpty(v) ? "" : v.EndsWith(".0", StringComparison.Ordinal) && v.Count(c => c == '.') > 1 ? v.Substring(0, v.Length - 2) : v;
        static string Gb(long bytes) { double gb = Math.Max(0, bytes) / (1024.0 * 1024 * 1024); return gb.ToString(gb < 100 ? "0.0" : "0", System.Globalization.CultureInfo.InvariantCulture) + " GB"; }
        internal static bool NoGame(string folder) {
            try { return !string.IsNullOrEmpty(folder) && !File.Exists(Path.Combine(folder, "Hearthstone.exe")); }
            catch (ArgumentException) { return true; }
        }
        internal WebWizardState State() {
            var v = model.Verdict;
            var state = new WebWizardState {
                Screen = AtHome ? "home" : model.Phase == RunPhase.Done ? "done" : "run", Version = version, Source = model.Source, Accepted = model.WarningAccepted, Target = model.Target, CanInstall = CanInstall,
                Phase = model.Phase.ToString(), Permission = model.FirewallActive, Rows = model.Rows.Select(r => r.State.ToString()).ToArray(), Message = Named(model.Message), Stopping = model.CancelRequested, Removing = removing,
                Done = model.ProgressDone, Total = model.ProgressTotal, CanCancel = !AtHome && model.CanCancel, CanRetry = model.CanRetry, Retry = model.RetryText, CanRemove = model.CanRemovePartial, CanLog = model.CanOpenLog && File.Exists(ops.LogPath),
            };
            if (looking || model.Checking) { state.SourceState = "checking"; state.SourceText = looking ? "Looking for Hearthstone" : "Checking this folder"; }
            else if (v == null) { state.SourceState = "none"; state.SourceText = "Not found. Install Hearthstone from Battle.net, or choose its folder"; }
            else if (v.Kind == VerdictKind.Allow) { state.SourceState = "ok"; state.SourceText = "Found. Version " + Short(v.FoundVersion) + " works"; }
            else if (v.Kind == VerdictKind.Warning) { state.SourceState = "warning"; state.SourceText = "Version " + Short(v.FoundVersion) + " was not tested with " + PublicNames.Product + ". It may not work"; }
            else if (NoGame(model.Source)) { state.SourceState = "bad"; state.SourceText = "Hearthstone is not in this folder. Choose the one with Hearthstone.exe"; }
            else { state.SourceState = "bad"; state.SourceText = Named(Texts.Headline(v)); }
            if (model.TargetChecking || !model.TargetKnown) { state.TargetState = "checking"; state.TargetText = "Checking this folder"; }
            else if (model.TargetProblem != null) { state.TargetState = "bad"; state.TargetText = Named(model.TargetProblem); }
            else { state.TargetState = "ok"; state.TargetText = (model.Required > 0 && v != null && v.Kind != VerdictKind.Block ? "Needs " + Gb(model.Required) + ". " : "") + Gb(model.Free) + " free"; }
            return state;
        }
        protected override void Render() {
            if (IsDisposed || Classic) return;
            if (broken) { ToClassic("the page stopped"); return; }
            Send(State());
        }
        protected override void Dispose(bool disposing) {
            if (disposing && !IsDisposed) { again.Dispose(); cts?.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
