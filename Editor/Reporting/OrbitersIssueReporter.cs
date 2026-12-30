using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace Orbiters.Toolkit.Editor
{
    /// <summary>How a tool's <see cref="OrbitersIssueReporter"/> works: who it is, which code is its own and where its choices are kept.</summary>
    public sealed class IssueReporterOptions
    {
        /// <summary>The tool's name on the server ("My Avatar", "ReFit", "MCB").</summary>
        public string ToolName;

        /// <summary>
        /// The start of its EditorPrefs keys: "MyAvatar" keeps "MyAvatar_ShareIssueLogs" and
        /// "MyAvatar_MinIssueSeverity".
        /// </summary>
        public string SettingsKey;

        /// <summary>Its package ("orbiters.myavatar"): each report says its version.</summary>
        public string PackageName;

        /// <summary>
        /// The namespaces of its code ("Orbiters.MyAvatar."): a Console entry is the tool's when the code that logged it
        /// (for an exception, the first code it was thrown from outside .NET and Unity) is in one of them. Orbiters
        /// Toolkit's code counts as its caller's.
        /// </summary>
        public string[] Namespaces = Array.Empty<string>();

        /// <summary>Namespaces of its tests: never reported (types named "…Tests" never are either).</summary>
        public string[] TestNamespaces = Array.Empty<string>();

        /// <summary>
        /// The tool's own messages that are results or notes for the person (what a fit measured, an avatar's rig that is
        /// unusual) rather than something going wrong in the tool: they join its trail and are never reports of their own,
        /// whatever their level. Called from any thread; none when null.
        /// </summary>
        public Func<string, LogType, bool> IsOutcome;

        /// <summary>
        /// Takes the names only this tool can recognise (an object's, a branch's, where its messages put them) out of each of
        /// its messages, before it is kept or sent; the shared masking still follows. Called from any thread; a message it
        /// throws on is kept without its text. Not used when null.
        /// </summary>
        public Func<string, string> Clean;

        /// <summary>
        /// For a tool whose own logger hands its logs to <see cref="OrbitersIssueReporter.Submit"/> (and those below the
        /// level sent to <see cref="OrbitersIssueReporter.Note"/>) instead of the Console being read: called on the main
        /// thread with true when sharing starts and false when it stops, to connect and disconnect that logger.
        /// </summary>
        public Action<OrbitersIssueReporter, bool> Feed;

        /// <summary>Where reports go; Orbiters' "bugs" route on the server in use when null.</summary>
        public Func<string> Endpoint;

        /// <summary>
        /// Whether reports may be sent now (e.g. not while the tool knows the server is unreachable); always when null.
        /// Nothing is ever sent before the person answered (<see cref="OrbitersIssueReporter.HasChoice"/>).
        /// </summary>
        public Func<bool> CanSend;
    }

    /// <summary>
    /// A tool's reporting of its own warnings and errors to Orbiters, one service for every tool. On until the person turns
    /// it off, per computer (EditorPrefs; Enzo, 2026-12-02: the whole ecosystem is in beta, and opt-in diagnostics brought
    /// no report at all), and nothing leaves before they answered (<see cref="DiagnosticsNotice"/> or the tool's switch,
    /// <see cref="HasChoice"/>; Enzo, 2026-12-30): until then reports wait in this editor's memory. The lowest level sent on its own is the tool's choice (Warning by default). A log is the
    /// tool's when its stack trace says so (<see cref="IssueReporterOptions.Namespaces"/>), or when the tool hands it over
    /// (<see cref="Submit"/>, <see cref="Note"/>, <see cref="Shown"/>); each log belongs to one tool at most, tests' logs to
    /// none. Every log of the tool, of any level, joins its trail (<see cref="IssueTrail"/>), whose latest entries go with
    /// the next report; milestones the tool records (<see cref="Event"/>) join the trail and are sent as reports of their
    /// own. Reports wait in a bounded queue (<see cref="IssueReportQueue"/>); per editor session at most
    /// <see cref="SessionLimit"/> logs and, on a budget of their own, <see cref="EventLimit"/> events go (the limits are each
    /// tool's), and each is masked (<see cref="IssueRedactor"/>), trail included, on the main thread right before it is
    /// sent, with the signed-in token when there is one.
    /// </summary>
    public sealed class OrbitersIssueReporter
    {
        /// <summary>
        /// The levels as <see cref="MinSeverityLevel"/> 1 to 4 numbers them. A "send from" setting offers
        /// <see cref="SendLevelNames"/>: Info is never sent on its own (this list stays for tools older than that).
        /// </summary>
        public static readonly string[] LevelNames = { "Info", "Warning", "Error", "Exception" };

        /// <summary>The choices of a "send from" setting, for <see cref="SendLevel"/>.</summary>
        public static readonly string[] SendLevelNames = { "Warning", "Error", "Exception" };

        // An exception a tool logs is an error it met, not a crash: the server's FATAL is not used.
        private static readonly string[] SeverityNames = { "INFO", "WARN", "ERROR", "ERROR" };
        // Logs and events have budgets of their own: events never use what warnings and errors need.
        internal const int MessageLimit = 4000, StackLimit = 12000, SessionLimit = 60, EventLimit = 40;
        internal const string ShownPrefix = "Shown: ";
        private static readonly TimeSpan OfflinePause = TimeSpan.FromMinutes(2);
        private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(15);
        private static readonly char[] Whitespace = { ' ', '\n', '\r', '\t' };

        private readonly IssueReporterOptions options;
        private readonly string[] namespaces;
        private readonly string[] testNamespaces;
        private readonly string shareKey;
        private readonly string levelKey;
        private readonly string sentKey;
        private readonly string eventsKey;
        private readonly string signaturesKey;
        private readonly string trailKey;
        internal readonly IssueReportQueue Queue = new IssueReportQueue();
        internal readonly IssueTrail Trail = new IssueTrail();
        private volatile bool sharing;
        private volatile int minSeverity = 2;
        private bool fed;
        private bool sending;
        private DateTime offlineUntil;
        private CancellationTokenSource activeRequest;
        // The report being sent: not remembered as reported if a script reload cancels it.
        private IssueReport inFlight;
        // Events sent this session, read once (Event may be called from any thread; SessionState is the main thread's).
        private volatile int eventsSent;

        /// <summary>Sends a report: tests replace it.</summary>
        internal Func<string, string, IssuePayload, CancellationToken, Task> Transport = (url, token, payload, cancel) =>
            OrbitersHttp.JsonAsync<object>(System.Net.Http.HttpMethod.Post, url, payload, token, cancel);

        /// <summary>The masking of a report: tests replace it.</summary>
        internal Func<IssueRedactor> Redactor = IssueRedactor.ForThisEditor;

        /// <summary>The signed-in account's token, sent with reports (main thread): tests replace it.</summary>
        internal Func<string> Token = () => AuthenticationService.GetAuth()?.token;

        /// <summary>Whether reporting is paused (a test logged lately), and what pauses it: tests replace them.</summary>
        internal Func<DateTime, bool> IsQuiet = IssueReporting.Quiet;
        internal Action<DateTime> TestsSeen = IssueReporting.TestsSeen;

        internal OrbitersIssueReporter(IssueReporterOptions options)
        {
            if (options == null || string.IsNullOrEmpty(options.ToolName) || string.IsNullOrEmpty(options.SettingsKey))
            {
                throw new ArgumentException("An issue reporter needs a tool name and a settings key.", nameof(options));
            }

            this.options = options;
            namespaces = Copy(options.Namespaces);
            testNamespaces = Copy(options.TestNamespaces);
            shareKey = options.SettingsKey + "_ShareIssueLogs";
            levelKey = options.SettingsKey + "_MinIssueSeverity";
            sentKey = "Orbiters.IssueReports." + options.SettingsKey + ".Sent";
            eventsKey = "Orbiters.IssueReports." + options.SettingsKey + ".Events";
            signaturesKey = "Orbiters.IssueReports." + options.SettingsKey + ".Signatures";
            trailKey = "Orbiters.IssueReports." + options.SettingsKey + ".Trail";
            // What was reported before a script reload or Play mode is not reported again within the hour, and what was
            // logged before it still goes with the next report (an install that compiles scripts reloads them).
            Queue.LoadSignatures(SessionState.GetString(signaturesKey, string.Empty));
            SessionState.EraseString(signaturesKey);
            Trail.Load(SessionState.GetString(trailKey, string.Empty));
            SessionState.EraseString(trailKey);
            eventsSent = SessionState.GetInt(eventsKey, 0);
        }

        /// <summary>The reporter of a tool, created once at load ([InitializeOnLoad]); a second one with the same tool name replaces the first.</summary>
        public static OrbitersIssueReporter Register(IssueReporterOptions options)
        {
            var reporter = new OrbitersIssueReporter(options);
            IssueReporting.Add(reporter);
            reporter.Refresh();
            return reporter;
        }

        public string ToolName => options.ToolName;

        /// <summary>The settings changed (sharing turned on or off, the notice answered): main thread.</summary>
        public event Action Changed;

        /// <summary>
        /// Whether the tool's diagnostics are collected, and sent once the person answered (<see cref="HasChoice"/>): their
        /// choice, kept for every project on this computer; on until they make one.
        /// </summary>
        public bool ShareIssueLogs
        {
            get => EditorPrefs.GetBool(shareKey, true);
            set
            {
                EditorPrefs.SetBool(shareKey, value);
                Refresh();
            }
        }

        /// <summary>
        /// The least severe entry sent on its own: 2 Warning (the default), 3 Error, 4 Exception. An Info entry is what the tool
        /// did, not a fault: it only joins the trail, also on a computer where Info was chosen while it could be.
        /// </summary>
        public int MinSeverityLevel
        {
            get => Mathf.Clamp(EditorPrefs.GetInt(levelKey, 2), 2, 4);
            set
            {
                EditorPrefs.SetInt(levelKey, Mathf.Clamp(value, 2, 4));
                minSeverity = MinSeverityLevel;
            }
        }

        /// <summary>The choice among <see cref="SendLevelNames"/>.</summary>
        public int SendLevel { get => MinSeverityLevel - 2; set => MinSeverityLevel = value + 2; }

        /// <summary>
        /// Whether the person answered on this computer (in any project): Got it or Turn off on the notice, or the tool's
        /// switch. Nothing is sent before.
        /// </summary>
        public bool HasChoice => EditorPrefs.HasKey(shareKey);

        /// <summary>
        /// Changes nothing: a notice that was only seen lets nothing go. It stays because MCB up to 1.15.14 installs its tests
        /// with it, and they name it: without it, those projects would not compile.
        /// </summary>
        public bool NoticeShown { get; set; }

        /// <summary>Whether the tool still shows its notice: until the person answers it, or chooses with the switch.</summary>
        public bool NoticeNeeded => !HasChoice;

        /// <summary>What the tool's switch must say: what is sent, with what, where it applies and what is removed first.</summary>
        public string ConsentText =>
            "Sends " + ToolName + "'s own warnings and errors, also those it shows you in its window, to Orbiters with their stack traces, so " +
            "they can be fixed. Each report also carries " + ToolName + "'s latest log lines before it (at most 40, of any level), the versions of " +
            ToolName + ", Unity, your operating system and the Orbiters, VRChat SDK, VRCFury, Burst, shader and avatar build packages in the project, and a " +
            "random id that groups the reports of one Unity session. It can also send a short note when something you asked for ends, such as an " +
            "install or a fit: what was done, with counts and durations, never file, item or avatar names. On until you turn it off, but nothing is " +
            "sent before you answered " + ToolName + "'s card about it or used its switch; your choice applies to every Unity project on this computer. While you are signed in, reports are linked to your Orbiters account. Before anything is " +
            "sent, tokens, keys, passwords, cookies, e-mail addresses, web links (Orbiters' own aside), VRChat ids and account names, your user and " +
            "computer names and folder paths are removed. Repeats are folded and reports are rate limited; Unity's and other packages' logs are never sent.";

        /// <summary>Reads the settings again (another editor may have changed them). Main thread.</summary>
        public void Refresh()
        {
            minSeverity = MinSeverityLevel;
            sharing = ShareIssueLogs;
            if (!sharing)
            {
                Queue.Clear();
                Trail.Clear();
                // Turned off: a report on its way stops too.
                CancelRequest();
            }

            if (options.Feed != null && fed != sharing)
            {
                fed = sharing;
                try
                {
                    options.Feed(this, sharing);
                }
                catch (Exception)
                {
                    // A tool's logger that cannot be connected leaves only the Console.
                }
            }

            IssueReporting.Update();
            Changed?.Invoke();
        }

        /// <summary>Whether code of the tool is in <paramref name="stack"/>. Any thread.</summary>
        internal bool CalledIn(string stack) => namespaces.Any(n => stack.IndexOf(n, StringComparison.Ordinal) >= 0);

        /// <summary>A log from the tool's own logger, with the stack trace of the code that logged it. Any thread.</summary>
        public void Submit(string message, string stack, LogType type) => Accept(message, stack, type, DateTime.UtcNow);

        /// <summary>
        /// A log from the tool's own logger below the level sent: it only joins the trail, so no stack trace is needed (a
        /// logger takes none for it). Any thread.
        /// </summary>
        public void Note(string message, LogType type) => Note(message, type, DateTime.UtcNow);

        /// <summary>
        /// A milestone the tool records on purpose, with counts and outcome and never file, item or avatar names, e.g.
        /// "Gallery install: done in 4.2 s, 3 parts": it joins the trail and is sent as an INFO report of its own whatever
        /// the level sent (masked, rate limited, on its own session budget, only while sharing). Any thread.
        /// </summary>
        public void Event(string text)
        {
            var now = DateTime.UtcNow;
            if (!sharing || string.IsNullOrEmpty(text) || IsQuiet(now))
            {
                return;
            }

            // An event that would not be sent only joins the trail: no stack trace is taken for it.
            if (eventsSent >= EventLimit || Queue.EventsFull)
            {
                Note(text, LogType.Log, now);
                return;
            }

            Event(text, now, new StackTrace(1, false).ToString());
        }

        /// <summary>
        /// A failure or warning the tool shows the person in its window without logging it to the Console (successes are
        /// <see cref="Event"/>s with counts; an Info <paramref name="type"/> is ignored). It is the tool's log like any other
        /// ("Shown: " before it), sent from the level chosen, else kept in the trail. <paramref name="text"/> is what the
        /// window says with every item, file, avatar and object name left out (the masking cannot recognise them): the call
        /// site writes that version, or uses <see cref="WithoutNames"/> with the names it knows. With
        /// <paramref name="exception"/>, it is sent as that exception (its type after the text) with its stack trace. The
        /// stack trace is only taken for what will be queued. Any thread.
        /// </summary>
        public void Shown(string text, LogType type = LogType.Warning, Exception exception = null)
        {
            if (exception != null)
            {
                type = LogType.Exception;
            }

            int level = LevelOf(type);
            var now = DateTime.UtcNow;
            if (level < 2 || string.IsNullOrEmpty(text) || !sharing || IsQuiet(now))
            {
                return;
            }

            string message = ShownPrefix + text + (exception != null ? " (" + exception.GetType().FullName + ")" : string.Empty);
            if (level < minSeverity || Queue.WouldFold(SeverityNames[level - 1], Cleaned(message), now))
            {
                Note(message, type, now);
                return;
            }

            string caller = new StackTrace(1, false).ToString();
            string stack = exception?.StackTrace is string thrown && thrown.Length > 0 ? thrown + "\n" + caller : caller;
            Accept(message, stack, type, now);
        }

        /// <summary>
        /// <paramref name="text"/> with each of <paramref name="names"/> (an item's, avatar's, object's or file's, at least two
        /// characters) replaced by "[name]" where it stands as a word of its own (not inside a longer word), longest first,
        /// ignoring case: the version of a shown text a call site gives <see cref="Shown"/> when it knows the names in it.
        /// </summary>
        public static string WithoutNames(string text, IEnumerable<string> names)
        {
            if (string.IsNullOrEmpty(text) || names == null)
            {
                return text;
            }

            foreach (string name in names.Where(n => n != null && n.Trim().Length >= 2).Select(n => n.Trim())
                         .Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(n => n.Length))
            {
                int from = 0, at;
                while (from < text.Length && (at = text.IndexOf(name, from, StringComparison.OrdinalIgnoreCase)) >= 0)
                {
                    int end = at + name.Length;
                    bool word = (at == 0 || !char.IsLetterOrDigit(text[at - 1])) && (end == text.Length || !char.IsLetterOrDigit(text[end]));
                    if (!word)
                    {
                        from = at + 1;
                        continue;
                    }

                    text = text.Substring(0, at) + IssueRedactor.HiddenName + text.Substring(end);
                    from = at + IssueRedactor.HiddenName.Length;
                }
            }

            return text;
        }

        /// <inheritdoc cref="WithoutNames(string, IEnumerable{string})"/>
        public static string WithoutNames(string text, params string[] names) => WithoutNames(text, (IEnumerable<string>)names);

        /// <summary>Whether a Console entry with this stack trace would be reported as this tool's (whatever the settings).</summary>
        public bool IsOwnLog(string stack, LogType type) => IsOwnLog(null, stack, type);

        /// <summary>Whether a Console entry with this message and stack trace would be reported as this tool's (whatever the settings).</summary>
        public bool IsOwnLog(string message, string stack, LogType type) =>
            !IssueStackTrace.HasTestFrame(stack) && !TrailOnly(message, stack, type) && !Outcome(message, type) &&
            Owns(IssueStackTrace.Culprit(stack, type == LogType.Exception));

        private string Cleaned(string message)
        {
            if (options.Clean == null || string.IsNullOrEmpty(message)) return message;
            try { return options.Clean(message); }
            catch (Exception) { return ToolName + ": a message whose names could not be removed"; }
        }

        private bool Outcome(string message, LogType type)
        {
            if (options.IsOutcome == null || type == LogType.Exception || string.IsNullOrEmpty(message)) return false;
            // A tool's predicate that throws hides nothing.
            try { return options.IsOutcome(message, type); }
            catch (Exception) { return false; }
        }

        /// <summary>
        /// Unity's own message made while a tool's code called Unity, that goes to the tool's trail rather than being a
        /// report: its warnings and notes (an FBX import, an asset's validation), and its errors only when they describe the
        /// person's asset (<see cref="IssueStackTrace.AboutTheAsset"/>). Its other errors mean the tool called Unity wrongly
        /// and are the tool's reports; an exception always is.
        /// </summary>
        internal static bool TrailOnly(string message, string stack, LogType type) =>
            IssueStackTrace.FromUnity(stack, type == LogType.Exception) && (LevelOf(type) < 3 || IssueStackTrace.AboutTheAsset(message));

        /// <summary>
        /// What stands for Unity's own message made inside one of this tool's calls (<see cref="IssueStackTrace.FromUnity"/>),
        /// in the trail and in a report: its level, the tool's method that called Unity and what kind of thing the message is
        /// about where that is known (<see cref="IssueStackTrace.Kind"/>), never Unity's words, e.g.
        /// "Unity's own warning during Orbiters.MyAvatar.Editor.Optimization.OptimizationEstimate:Kept (its text is not sent)".
        /// </summary>
        internal string UnitysOwn(string message, string stack, LogType type)
        {
            string method = null;
            foreach (string frame in IssueStackTrace.Frames(stack))
            {
                if (Claim(frame) > 0)
                {
                    int cut = frame.IndexOf(" (", StringComparison.Ordinal);
                    method = cut > 0 ? frame.Substring(0, cut) : frame;
                    break;
                }
            }

            string level = type == LogType.Error || type == LogType.Assert ? "error" : type == LogType.Warning ? "warning" : "message";
            string kind = IssueStackTrace.Kind(message);
            return "Unity's own " + level + " during " + (method ?? ToolName + "'s call") + " (" + (kind != null ? kind + "; " : string.Empty) + "its text is not sent)";
        }

        /// <summary>1 Info, 2 Warning, 3 Error and Assert, 4 Exception.</summary>
        public static int LevelOf(LogType type) =>
            type == LogType.Exception ? 4 : type == LogType.Error || type == LogType.Assert ? 3 : type == LogType.Warning ? 2 : 1;

        internal bool Sharing => sharing;
        internal bool ReadsConsole => namespaces.Length > 0;

        /// <summary>The length of the namespace of this tool <paramref name="frame"/> is in (the longest wins between tools), 0 when not.</summary>
        internal int Claim(string frame)
        {
            if (string.IsNullOrEmpty(frame))
            {
                return 0;
            }

            foreach (string test in testNamespaces)
            {
                if (frame.StartsWith(test, StringComparison.Ordinal))
                {
                    return 0;
                }
            }

            int best = 0;
            foreach (string own in namespaces)
            {
                if (own.Length > best && frame.StartsWith(own, StringComparison.Ordinal))
                {
                    best = own.Length;
                }
            }

            return best;
        }

        private bool Owns(string frame) => Claim(frame) > 0;

        /// <summary>
        /// Adds a log of this tool's to the trail when sharing is on and no test logged it (<paramref name="testsChecked"/>:
        /// the caller looked already), and queues it when its level is sent. Any thread.
        /// </summary>
        internal bool Accept(string message, string stack, LogType type, DateTime now, bool testsChecked = false)
        {
            int level = LevelOf(type);
            if (!sharing || string.IsNullOrEmpty(message) || IsQuiet(now))
            {
                return false;
            }

            if (!testsChecked && IssueStackTrace.HasTestFrame(stack))
            {
                TestsSeen(now);
                return false;
            }

            string kept = Cleaned(message);
            long entry = Trail.Add(now, SeverityNames[level - 1], kept);
            if (level < minSeverity || Outcome(message, type))
            {
                return false;
            }

            return Queue.Enqueue(new IssueReport
            {
                Message = Keep(kept, IssueReportQueue.MessageKeep),
                Stack = Keep(stack, IssueReportQueue.StackKeep),
                Type = type,
                Severity = SeverityNames[level - 1],
                Trail = Trail.Before(entry, IssueTrail.SentLimit)
            }, now);
        }

        internal void Note(string message, LogType type, DateTime now)
        {
            if (sharing && !string.IsNullOrEmpty(message) && !IsQuiet(now))
            {
                Trail.Add(now, SeverityNames[LevelOf(type) - 1], Cleaned(message));
            }
        }

        /// <summary><see cref="Event(string)"/> recorded at <paramref name="now"/> by the code of <paramref name="stack"/> (a test's is never sent).</summary>
        internal bool Event(string text, DateTime now, string stack)
        {
            if (!sharing || string.IsNullOrEmpty(text) || IsQuiet(now))
            {
                return false;
            }

            if (IssueStackTrace.HasTestFrame(stack))
            {
                TestsSeen(now);
                return false;
            }

            text = Cleaned(text);
            long entry = Trail.Add(now, SeverityNames[0], text);
            return Queue.Enqueue(new IssueReport
            {
                Message = Keep(text, IssueReportQueue.MessageKeep),
                Stack = string.Empty,
                Type = LogType.Log,
                Severity = SeverityNames[0],
                Event = true,
                Trail = Trail.Before(entry, IssueTrail.SentLimit)
            }, now);
        }

        /// <summary>Sends the next report when one may go. Main thread.</summary>
        internal void Pump(DateTime now)
        {
            if (!sharing || sending || now < offlineUntil || Queue.PendingCount == 0 || !MaySend())
            {
                return;
            }

            if (SessionState.GetInt(sentKey, 0) >= SessionLimit)
            {
                Queue.DropLogs();
            }

            eventsSent = SessionState.GetInt(eventsKey, 0);
            if (eventsSent >= EventLimit)
            {
                Queue.DropEvents();
            }

            if (Queue.TryTake(now, out var report))
            {
                // Sharing may have been turned off in another editor meanwhile: the choice is kept for the whole computer.
                if (!ShareIssueLogs)
                {
                    Refresh();
                    return;
                }

                _ = SendAsync(report);
            }
        }

        /// <summary>Masks and sends one report. Main thread until the request goes.</summary>
        internal async Task SendAsync(IssueReport report)
        {
            sending = true;
            inFlight = report;
            var cancel = new CancellationTokenSource(RequestTimeout);
            activeRequest = cancel;
            try
            {
                var redactor = Redactor();
                string message = redactor.Redact(report.Message, MessageLimit);
                string stack = redactor.Redact(report.Stack, StackLimit);
                // A report that could not be masked in time is never sent.
                if (string.IsNullOrEmpty(message) || stack == null || !sharing)
                {
                    return;
                }

                var payload = new IssuePayload
                {
                    message = message,
                    severity = report.Severity,
                    errorType = report.Event ? "Event" : report.Type.ToString(),
                    tool = ToolName,
                    stackTrace = stack,
                    userAgent = "Unity " + Application.unityVersion,
                    browserInfo = new IssuePayload.EditorInfo
                    {
                        toolVersion = string.IsNullOrEmpty(options.PackageName) ? null : IssueContext.VersionOf(options.PackageName),
                        unityVersion = Application.unityVersion,
                        platform = Application.platform.ToString(),
                        os = SystemInfo.operatingSystem,
                        session = IssueContext.Session,
                        kind = report.Event ? "event" : "log",
                        packages = IssueContext.Packages(),
                        trail = MaskTrail(redactor, report.Trail)
                    }
                };
                string url = options.Endpoint?.Invoke() ?? OrbitersEnvironment.ApiUrl("bugs");
                // Turned off while it was being masked (here or in another editor): it never goes.
                if (!sharing || cancel.IsCancellationRequested || !ShareIssueLogs)
                {
                    return;
                }

                string budget = report.Event ? eventsKey : sentKey;
                SessionState.SetInt(budget, SessionState.GetInt(budget, 0) + 1);
                if (report.Event)
                {
                    eventsSent = SessionState.GetInt(eventsKey, 0);
                }

                await Transport(url, Token(), payload, cancel.Token);
            }
            // The server could not be reached: wait before the next report instead of trying each one.
            catch (HttpRequestException)
            {
                offlineUntil = DateTime.UtcNow + OfflinePause;
            }
            catch (OrbitersHttpException error) when (error.Offline)
            {
                offlineUntil = DateTime.UtcNow + OfflinePause;
            }
            catch (OperationCanceledException)
            {
                if (sharing)
                {
                    offlineUntil = DateTime.UtcNow + OfflinePause;
                }
            }
            catch (Exception)
            {
                // Reporting failures must not make more reports.
            }
            finally
            {
                if (activeRequest == cancel)
                {
                    activeRequest = null;
                }

                if (inFlight == report)
                {
                    inFlight = null;
                }

                cancel.Dispose();
                sending = false;
            }
        }

        /// <summary>
        /// The trail entries taken with a report, oldest first, each masked like its report and its file names and
        /// single-quoted names hidden too (<see cref="IssueRedactor.RedactTrail"/>), cut to <see cref="IssueTrail.TextLimit"/>
        /// (one that could not be masked in time is left out).
        /// </summary>
        private static List<IssuePayload.TrailEntry> MaskTrail(IssueRedactor redactor, List<IssueTrail.Entry> entries)
        {
            var masked = new List<IssuePayload.TrailEntry>();
            foreach (var entry in entries ?? new List<IssueTrail.Entry>())
            {
                string text = redactor.RedactTrail(entry.Shown, IssueTrail.TextLimit);
                if (!string.IsNullOrEmpty(text))
                {
                    masked.Add(new IssuePayload.TrailEntry { at = IssueTrail.Time(entry.At), level = entry.Level, text = text });
                }
            }

            return masked;
        }

        /// <summary>Script reload or quitting: nothing waits and nothing is in flight; what was reported and the trail are remembered for the session.</summary>
        internal void Stop()
        {
            if (sharing)
            {
                // Only what went is remembered: a warning still waiting is reported again after the reload.
                SessionState.SetString(signaturesKey, Queue.SaveSignatures(inFlight?.Signature));
                SessionState.SetString(trailKey, Trail.Save());
            }

            Queue.Clear();
            CancelRequest();
        }

        private void CancelRequest()
        {
            try
            {
                activeRequest?.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // It ended meanwhile.
            }
        }

        // Never before the person answered; then when the tool allows it.
        private bool MaySend()
        {
            try
            {
                return HasChoice && (options.CanSend == null || options.CanSend());
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// The start of <paramref name="text"/> kept until it is masked, cut at a space or a line end, else at a character no
        /// token holds (quotes, commas, brackets), else before the run of token characters the cut falls in: a secret is
        /// never cut in half (half of one is no longer recognised).
        /// </summary>
        internal static string Keep(string text, int length)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            if (text.Length <= length)
            {
                return text;
            }

            int window = Math.Min(length, 400);
            int cut = text.LastIndexOfAny(Whitespace, length - 1, window);
            for (int i = length - 1; cut <= 0 && i >= length - window; i--)
            {
                if (!IsTokenCharacter(text[i]))
                {
                    cut = i;
                }
            }

            if (cut <= 0)
            {
                cut = length;
                while (cut > 0 && IsTokenCharacter(text[cut - 1]))
                {
                    cut--;
                }
            }

            return text.Substring(0, cut);
        }

        // What tokens, keys, JSON web tokens, base64 and e-mails are made of.
        private static bool IsTokenCharacter(char c) => char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.' || c == '+' || c == '/' ||
                                                        c == '=' || c == '%' || c == '@' || c == '~';

        private static string[] Copy(string[] values)
        {
            var list = new List<string>();
            foreach (string value in values ?? Array.Empty<string>())
            {
                if (!string.IsNullOrEmpty(value))
                {
                    list.Add(value);
                }
            }

            return list.ToArray();
        }
    }

    /// <summary>What the server's "bugs" route takes.</summary>
    internal sealed class IssuePayload
    {
        public string message;
        public string severity;
        public string errorType;
        public string tool;
        public string stackTrace;
        public string userAgent;
        public EditorInfo browserInfo;

        /// <summary>The route's free "browserInfo" object; the same fields as the desktop app's and the admin page's.</summary>
        internal sealed class EditorInfo
        {
            public string toolVersion;
            public string unityVersion;
            public string platform;
            public string os;
            public string session;
            /// <summary>"log", or "event" for a milestone the tool recorded on purpose.</summary>
            public string kind;
            public Dictionary<string, string> packages;
            /// <summary>The tool's latest entries before the report, oldest first.</summary>
            public List<TrailEntry> trail;
        }

        internal sealed class TrailEntry
        {
            /// <summary>ISO 8601, UTC.</summary>
            public string at;
            /// <summary>"INFO", "WARN" or "ERROR".</summary>
            public string level;
            public string text;
        }
    }

    /// <summary>
    /// The one Console listener behind every tool's reporter. A log goes to one tool at most: the one whose namespace the
    /// code that logged it is in (<see cref="IssueStackTrace.Culprit"/>), never a test's. It listens from the editor's
    /// start, so what tools log while they load is not missed, then only while a tool shares; it stays quiet for two
    /// minutes after a test logged and while Unity's Test Runner runs (tests log their deliberate failures).
    /// </summary>
    [InitializeOnLoad]
    internal static class IssueReporting
    {
        private const int StartupLimit = 32;
        private static readonly TimeSpan QuietAfterTests = TimeSpan.FromMinutes(2);
        private static readonly object gate = new object();
        private static OrbitersIssueReporter[] reporters = Array.Empty<OrbitersIssueReporter>();
        private static List<(string Message, string Stack, LogType Type, DateTime Time)> startup =
            new List<(string, string, LogType, DateTime)>();
        private static bool listening;
        private static bool pumping;
        private static long quietUntil;
        private static double nextTestCheck;
        private static MethodInfo isRunActive;
        private static bool testRunnerLooked;
        private static bool runActive;

        static IssueReporting()
        {
            Application.logMessageReceivedThreaded += OnLog;
            listening = true;
            EditorApplication.update += EndStartup;
            AssemblyReloadEvents.beforeAssemblyReload += Stop;
            EditorApplication.quitting += Stop;
            Orbiters.Toolkit.Meshes.BurstEntries.Unavailable += BurstUnavailable;
        }

        // Burst could not compile a loop and it runs managed: nothing the person sees or can act on, a note for its tool.
        private static void BurstUnavailable(string entry)
        {
            string stack = Environment.StackTrace;
            var sharing = reporters.Where(r => r.Sharing).ToArray();
            (sharing.FirstOrDefault(r => r.CalledIn(stack)) ?? sharing.FirstOrDefault())
                ?.Event("Burst could not compile " + entry + ": the same code runs without Burst, more slowly.");
        }

        internal static void Add(OrbitersIssueReporter reporter)
        {
            lock (gate)
            {
                var list = new List<OrbitersIssueReporter>(reporters);
                list.RemoveAll(r => r.ToolName == reporter.ToolName);
                list.Add(reporter);
                reporters = list.ToArray();
            }
        }

        // Set by the Test Runner's own run started and finished callbacks (IssueTestRuns): quiet for the whole run, from
        // its first test on, not from the first poll after it.
        private static volatile bool testRunning;

        internal static bool Quiet(DateTime now) => testRunning || now.Ticks < Interlocked.Read(ref quietUntil);

        /// <summary>The Test Runner started a run: nothing is kept or sent until it finished (and for a while after).</summary>
        internal static void TestRunStarted()
        {
            testRunning = true;
            TestsSeen(DateTime.UtcNow);
        }

        /// <summary>The Test Runner finished a run: quiet a while more, as after any test's log.</summary>
        internal static void TestRunFinished()
        {
            testRunning = false;
            TestsSeen(DateTime.UtcNow);
        }

        internal static bool TestRunning => testRunning;

        /// <summary>A test logged: nothing is reported for a while, and what waits is dropped.</summary>
        internal static void TestsSeen(DateTime now)
        {
            Interlocked.Exchange(ref quietUntil, (now + QuietAfterTests).Ticks);
            foreach (var reporter in reporters)
            {
                reporter.Queue.Clear();
                reporter.Trail.Clear();
            }
        }

        /// <summary>Listens to the Console while a tool reads it and shares, and sends while any tool shares. Main thread.</summary>
        internal static void Update()
        {
            bool any = false, console = false;
            foreach (var reporter in reporters)
            {
                any |= reporter.Sharing;
                console |= reporter.Sharing && reporter.ReadsConsole;
            }

            bool starting;
            lock (gate)
            {
                starting = startup != null;
            }

            if (!starting && console != listening)
            {
                listening = console;
                if (console)
                {
                    Application.logMessageReceivedThreaded += OnLog;
                }
                else
                {
                    Application.logMessageReceivedThreaded -= OnLog;
                }
            }

            if (any != pumping)
            {
                pumping = any;
                if (any)
                {
                    EditorApplication.update += Pump;
                }
                else
                {
                    EditorApplication.update -= Pump;
                }
            }
        }

        // Every package's start-up code has run: what Orbiters code logged meanwhile goes to its tool.
        private static void EndStartup()
        {
            EditorApplication.update -= EndStartup;
            List<(string Message, string Stack, LogType Type, DateTime Time)> held;
            lock (gate)
            {
                held = startup;
                startup = null;
            }

            foreach (var log in held ?? new List<(string, string, LogType, DateTime)>())
            {
                Route(log.Message, log.Stack, log.Type, log.Time);
            }

            Update();
        }

        private static void OnLog(string message, string stack, LogType type)
        {
            // Only Orbiters code can be a tool's; no Unity API here (any thread).
            if (string.IsNullOrEmpty(stack) || stack.IndexOf("Orbiters.", StringComparison.Ordinal) < 0)
            {
                return;
            }

            var now = DateTime.UtcNow;
            lock (gate)
            {
                if (startup != null)
                {
                    if (startup.Count < StartupLimit)
                    {
                        startup.Add((OrbitersIssueReporter.Keep(message, IssueReportQueue.MessageKeep), OrbitersIssueReporter.Keep(stack, IssueReportQueue.StackKeep), type, now));
                    }

                    return;
                }
            }

            Route(message, stack, type, now);
        }

        internal static void Route(string message, string stack, LogType type, DateTime now) => Route(reporters, message, stack, type, now);

        /// <summary>Hands a Console entry to the one reporter among <paramref name="all"/> it belongs to, if any.</summary>
        internal static void Route(IReadOnlyList<OrbitersIssueReporter> all, string message, string stack, LogType type, DateTime now)
        {
            if (all == null || all.Count == 0)
            {
                return;
            }

            if (IssueStackTrace.HasTestFrame(stack))
            {
                TestsSeen(now);
                return;
            }

            var owner = OwnerOf(all, stack, type);
            if (owner == null)
            {
                return;
            }

            // Unity's own message, made while a tool's code called Unity: its words are Unity's log, which the notice says is
            // never sent, and they name the person's assets (controllers, states, parameters, meshes). Only that Unity spoke,
            // at which level and in which of the tool's methods goes on (UnitysOwn). About the person's assets, it joins the
            // tool's trail (what happened before a report of its own), never a report of its own; Unity's errors about the call
            // itself stay reports (TrailOnly).
            if (IssueStackTrace.FromUnity(stack, type == LogType.Exception))
            {
                string standIn = owner.UnitysOwn(message, stack, type);
                if (OrbitersIssueReporter.TrailOnly(message, stack, type))
                {
                    owner.Note(standIn, type, now);
                }
                else
                {
                    owner.Accept(standIn, stack, type, now, testsChecked: true);
                }

                return;
            }

            owner.Accept(message, stack, type, now, testsChecked: true);
        }

        /// <summary>The one reporter among <paramref name="all"/> a Console entry belongs to, or null; a test's entry is no one's, which callers check first.</summary>
        internal static OrbitersIssueReporter OwnerOf(IReadOnlyList<OrbitersIssueReporter> all, string stack, LogType type)
        {
            string culprit = IssueStackTrace.Culprit(stack, type == LogType.Exception);
            OrbitersIssueReporter owner = null;
            int best = 0;
            foreach (var reporter in all)
            {
                int claim = reporter.ReadsConsole ? reporter.Claim(culprit) : 0;
                if (claim > best)
                {
                    best = claim;
                    owner = reporter;
                }
            }

            return owner;
        }

        private static void Pump()
        {
            var now = DateTime.UtcNow;
            if (TestRunActive())
            {
                TestsSeen(now);
            }

            if (Quiet(now))
            {
                return;
            }

            foreach (var reporter in reporters)
            {
                reporter.Pump(now);
            }
        }

        // The fallback when the Test Runner's callbacks are not there (IssueTestRuns): its internal "is a run going on",
        // looked up once and asked at most once a second (its last answer holds meanwhile). Without either, tests are
        // still recognised by their stack traces.
        private static bool TestRunActive()
        {
            double time = EditorApplication.timeSinceStartup;
            if (time < nextTestCheck)
            {
                return runActive;
            }

            nextTestCheck = time + 1d;
            try
            {
                if (!testRunnerLooked)
                {
                    testRunnerLooked = true;
                    var api = Type.GetType("UnityEditor.TestTools.TestRunner.Api.TestRunnerApi, UnityEditor.TestRunner");
                    isRunActive = api?.GetMethod("IsRunActive", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                    if (isRunActive != null && isRunActive.ReturnType != typeof(bool))
                    {
                        isRunActive = null;
                    }
                }

                return runActive = isRunActive != null && (bool)isRunActive.Invoke(null, null);
            }
            catch (Exception)
            {
                isRunActive = null;
                return runActive = false;
            }
        }

        private static void Stop()
        {
            Application.logMessageReceivedThreaded -= OnLog;
            EditorApplication.update -= Pump;
            EditorApplication.update -= EndStartup;
            listening = pumping = false;
            lock (gate)
            {
                startup = null;
            }

            foreach (var reporter in reporters)
            {
                reporter.Stop();
            }
        }
    }
}
