using Renci.SshNet;

namespace XStanMauiApp.Services
{
    /// <summary>Uploads the selected file to the remote server over SFTP (SSH, port 22) with verbose logging.</summary>
    public sealed class SftpFileUploadService : IFileUploadService
    {
        private readonly UploadSettingsStore _settings;
        private readonly PasswordVault _vault;
        private readonly FtpLogger _log;

        private readonly string _hostKeyPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "XStanMauiApp", "sftp.hostkey");

        public SftpFileUploadService(UploadSettingsStore settings, PasswordVault vault, FtpLogger log)
        {
            _settings = settings;
            _vault = vault;
            _log = log;
        }

        public async Task UploadAsync(string filePath, IProgress<double> progress, CancellationToken cancellationToken = default)
        {
            _log.Info($"=== SFTP upload started: '{filePath}' ===");
            try
            {
                var problem = MenuFileValidator.Validate(filePath);
                if (problem is not null)
                {
                    _log.Error($"Validation failed: {problem}");
                    throw new InvalidOperationException(problem);
                }
                var size = new FileInfo(filePath).Length;
                _log.Info($"Validation OK: name '{Path.GetFileName(filePath)}', PDF header present, {size} bytes.");

                if (!_vault.HasPassword) throw new InvalidOperationException("Password is not stored.");
                var password = _vault.Load();
                _log.Info("Password loaded from encrypted store.");

                var settings = _settings.Load(); // re-read from disk on every upload
                await Task.Run(() => Upload(settings, filePath, size, password, progress, cancellationToken), cancellationToken);

                progress.Report(1);
                _log.Info("RESULT: OK");
            }
            catch (Exception ex)
            {
                _log.Error($"{ex.GetType().Name}: {ex.Message}");
                _log.Error($"Stack: {ex.StackTrace}");
                _log.Info("RESULT: NOK");
                throw;
            }
            finally
            {
                _log.Info("=== SFTP upload finished ===");
            }
        }

        private void Upload(UploadSettings cfg, string filePath, long size, string password, IProgress<double> progress, CancellationToken ct)
        {
            _log.Info($"Connecting to {cfg.Host}:{cfg.SftpPort} as '{cfg.UserName}'...");

            using var client = new SftpClient(cfg.Host, cfg.SftpPort, cfg.UserName, password) { OperationTimeout = TimeSpan.FromSeconds(60) };
            client.ConnectionInfo.Timeout = TimeSpan.FromSeconds(30);
            client.HostKeyReceived += (_, e) =>
            {
                var current = $"{e.HostKeyName} {e.FingerPrintSHA256}";
                _log.Info($"Server host key: {current}");
                e.CanTrust = CheckHostKey(current);
            };
            client.ErrorOccurred += (_, e) => _log.Error($"SSH error event: {e.Exception.Message}");

            client.Connect();
            _log.Info($"Connected. Server version: {client.ConnectionInfo.ServerVersion}; encryption: {client.ConnectionInfo.CurrentServerEncryption}.");
            _log.Info($"Working directory on server: {client.WorkingDirectory}");

            try
            {
                var targetDir = ResolveRemoteDirectory(client, cfg);
                var remotePath = targetDir.TrimEnd('/') + "/" + MenuFileValidator.RequiredName;

                using var local = File.OpenRead(filePath);
                int lastQuarter = -1;
                _log.Info($"Uploading to '{remotePath}' (overwrite allowed)...");
                client.UploadFile(local, remotePath, true, sent =>
                {
                    ct.ThrowIfCancellationRequested();
                    progress.Report((double)sent / size);
                    var quarter = (int)((long)sent * 4 / size);
                    if (quarter != lastQuarter) { lastQuarter = quarter; _log.Info($"Sent {sent}/{size} bytes."); }
                });

                var remote = client.Get(remotePath);
                _log.Info($"Verify: remote size {remote.Length} bytes (local {size}).");
                if (remote.Length != size)
                    throw new InvalidOperationException($"Remote size {remote.Length} differs from local size {size}.");
            }
            finally
            {
                client.Disconnect();
                _log.Info("Disconnected.");
            }
        }

        /// <summary>
        /// Walks the configured directory chain (e.g. portstanley.cz, www, img, denni_nabidka) one level at a time,
        /// listing each level and requiring the next directory to be present. Returns the absolute path of the last one.
        /// </summary>
        private string ResolveRemoteDirectory(SftpClient client, UploadSettings cfg)
        {
            var current = client.WorkingDirectory;
            foreach (var name in cfg.RemoteDirectorySegments())
            {
                _log.Info($"Listing directories in '{current}'...");
                var dirs = client.ListDirectory(current)
                    .Where(f => f.IsDirectory && f.Name is not ("." or ".."))
                    .Select(f => f.Name)
                    .ToList();
                _log.Info($"Found {dirs.Count} directories: {(dirs.Count == 0 ? "(none)" : string.Join(", ", dirs))}");

                if (!dirs.Contains(name, StringComparer.Ordinal))
                {
                    _log.Error($"Directory '{name}' not found in '{current}'.");
                    throw new RemoteDirectoryNotFoundException(name, current);
                }

                current = current.TrimEnd('/') + "/" + name;
                _log.Info($"Directory '{name}' found; now at '{current}'.");
            }
            _log.Info($"Target directory reached: '{current}'. Starting upload.");
            return current;
        }

        /// <summary>Trust-on-first-use: pin the first host key, reject any later change.</summary>
        private bool CheckHostKey(string current)
        {
            if (!File.Exists(_hostKeyPath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_hostKeyPath)!);
                File.WriteAllText(_hostKeyPath, current);
                _log.Info("First connection: host key pinned.");
                return true;
            }
            var ok = File.ReadAllText(_hostKeyPath).Trim() == current;
            _log.Info(ok ? "Host key matches pinned key." : "HOST KEY MISMATCH - connection refused (delete sftp.hostkey if the server was legitimately changed).");
            return ok;
        }
    }
}
