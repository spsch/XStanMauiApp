using System.Text.Json;

namespace XStanMauiApp.Services
{
    /// <summary>Creates ftpsettings.json with the known defaults when missing, and re-reads it on every <see cref="Load"/>.</summary>
    public sealed class UploadSettingsStore
    {
        public const string FileName = "ftpsettings.json";

        private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
        private readonly FtpLogger _log;

        public string SettingsPath { get; } = Path.Combine(Environment.CurrentDirectory, FileName);

        public UploadSettingsStore(FtpLogger log) => _log = log;

        /// <summary>Called at application start: creates the file with default values if it does not exist.</summary>
        public void EnsureExists()
        {
            _log.Info($"Checking configuration file '{SettingsPath}'...");
            if (File.Exists(SettingsPath))
            {
                _log.Info("Configuration file exists.");
                return;
            }

            _log.Info("Configuration file not found; creating it with default values.");
            try
            {
                File.WriteAllText(SettingsPath, JsonSerializer.Serialize(new UploadSettings(), Json));
                _log.Info("Configuration file created.");
            }
            catch (Exception ex)
            {
                _log.Error($"Could not create configuration file: {ex.Message}");
            }
        }

        /// <summary>Reads and validates the file from disk (never cached) and logs the event.</summary>
        public UploadSettings Load()
        {
            _log.Info($"Reading configuration file '{SettingsPath}'...");
            try
            {
                if (!File.Exists(SettingsPath))
                {
                    _log.Info("Configuration file is missing; re-creating it with default values.");
                    EnsureExists();
                }

                var settings = JsonSerializer.Deserialize<UploadSettings>(File.ReadAllText(SettingsPath))
                               ?? throw new InvalidDataException("File is empty.");
                var problem = settings.Validate();
                if (problem is not null) throw new InvalidDataException(problem);

                _log.Info($"Configuration loaded: Host={settings.Host}, UserName={settings.UserName}, " +
                          $"FtpPort={settings.FtpPort}, SftpPort={settings.SftpPort}, RemoteDirectory={settings.RemoteDirectory}");
                return settings;
            }
            catch (Exception ex)
            {
                _log.Error($"Configuration file is invalid or unreadable: {ex.Message}");
                throw new InvalidOperationException($"Configuration file {FileName} is invalid: {ex.Message}", ex);
            }
        }
    }
}
