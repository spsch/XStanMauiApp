using System.Text;

namespace XStanMauiApp.Services
{
    /// <summary>Appends verbose, timestamped entries to FTPLOG.txt in the working directory.</summary>
    public sealed class FtpLogger
    {
        public const string FileName = "FTPLOG.txt";
        private static readonly object Gate = new();

        public string LogPath { get; } = Path.Combine(Environment.CurrentDirectory, FileName);

        public void Log(string level, string message)
        {
            var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}";
            try
            {
                lock (Gate) File.AppendAllText(LogPath, line, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"FTPLOG write failed: {ex.Message}");
            }
        }

        public void Info(string message) => Log("INFO", message);
        public void Error(string message) => Log("ERROR", message);
    }
}
