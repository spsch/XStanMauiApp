using System.Globalization;
using System.Text;

namespace XStanMauiApp.Services
{
    /// <summary>
    /// Appends verbose, timestamped entries to FTPLOG.txt in the working directory.
    /// One application run is one session. On start-up only the last <see cref="MaxSessions"/> sessions
    /// (including the new one) are kept, and sessions older than <see cref="MaxAgeDays"/> days are removed.
    /// Every removal is recorded in the log with a timestamp.
    /// </summary>
    public sealed class FtpLogger
    {
        public const string FileName = "FTPLOG.txt";
        public const int MaxSessions = 3;
        public const int MaxAgeDays = 14;

        private const string SessionMarker = "===== SESSION START ";
        private const string TimeFormat = "yyyy-MM-dd HH:mm:ss.fff";
        private static readonly object Gate = new();

        public string LogPath { get; } = Path.Combine(Environment.CurrentDirectory, FileName);

        public FtpLogger()
        {
            var removed = Prune();
            Write($"{SessionMarker}{DateTime.Now.ToString(TimeFormat, CultureInfo.InvariantCulture)} =====");
            foreach (var message in removed) Info(message);
        }

        public void Log(string level, string message) =>
            Write($"{DateTime.Now.ToString(TimeFormat, CultureInfo.InvariantCulture)} [{level}] {message}");

        public void Info(string message) => Log("INFO", message);
        public void Error(string message) => Log("ERROR", message);

        /// <summary>Rewrites the file without the sessions that must go; returns the messages describing what was deleted.</summary>
        private List<string> Prune()
        {
            var removed = new List<string>();
            try
            {
                lock (Gate)
                {
                    if (!File.Exists(LogPath)) return removed;

                    var sessions = SplitSessions(File.ReadAllLines(LogPath, Encoding.UTF8));
                    var cutoff = DateTime.Now.AddDays(-MaxAgeDays);
                    var keep = new List<Session>();

                    // The new session takes one slot, so at most MaxSessions - 1 old ones survive.
                    for (int i = sessions.Count - 1; i >= 0; i--)
                    {
                        var s = sessions[i];
                        if (s.Start is { } start && start < cutoff)
                            removed.Add($"Deleted log session from {start.ToString(TimeFormat, CultureInfo.InvariantCulture)}: older than {MaxAgeDays} days.");
                        else if (keep.Count >= MaxSessions - 1)
                            removed.Add($"Deleted log session from {s.Start?.ToString(TimeFormat, CultureInfo.InvariantCulture) ?? "unknown time"}: only the last {MaxSessions} sessions are kept.");
                        else
                            keep.Insert(0, s);
                    }

                    if (removed.Count > 0)
                        File.WriteAllLines(LogPath, keep.SelectMany(s => s.Lines), Encoding.UTF8);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"FTPLOG prune failed: {ex.Message}");
            }
            return removed;
        }

        private static List<Session> SplitSessions(string[] lines)
        {
            var sessions = new List<Session>();
            Session? current = null;
            foreach (var line in lines)
            {
                if (line.StartsWith(SessionMarker, StringComparison.Ordinal))
                {
                    var text = line[SessionMarker.Length..].Replace("=====", "").Trim();
                    DateTime? start = DateTime.TryParseExact(text, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
                    current = new Session(start);
                    sessions.Add(current);
                }
                else
                {
                    // Text before the first marker (e.g. a log from an older version) forms an "unknown" session.
                    if (current is null) { current = new Session(null); sessions.Add(current); }
                    current.Lines.Add(line);
                }
            }
            return sessions;
        }

        private void Write(string line)
        {
            try
            {
                lock (Gate) File.AppendAllText(LogPath, line + Environment.NewLine, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"FTPLOG write failed: {ex.Message}");
            }
        }

        private sealed class Session
        {
            public DateTime? Start { get; }
            public List<string> Lines { get; } = new();

            public Session(DateTime? start)
            {
                Start = start;
                if (start is not null) Lines.Add($"{SessionMarker}{start.Value.ToString(TimeFormat, CultureInfo.InvariantCulture)} =====");
            }
        }
    }
}
