using Renci.SshNet;

namespace XStanMauiApp.Services
{
    /// <summary>Uploads the selected file to the remote server over SFTP (SSH, port 22) with verbose logging.</summary>
    public sealed class SftpFileUploadService : IFileUploadService
    {
        public const string Host = "37.9.175.165";
        public const int Port = 22;
        public const string UserName = "portstanle1.portstanley.cz";

        private readonly PasswordVault _vault;
        private readonly FtpLogger _log;

        private readonly string _hostKeyPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "XStanMauiApp", "sftp.hostkey");

        public SftpFileUploadService(PasswordVault vault, FtpLogger log)
        {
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

                await Task.Run(() => Upload(filePath, size, password, progress, cancellationToken), cancellationToken);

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

        private void Upload(string filePath, long size, string password, IProgress<double> progress, CancellationToken ct)
        {
            var remotePath = Path.GetFileName(filePath);
            _log.Info($"Connecting to {Host}:{Port} as '{UserName}'...");

            using var client = new SftpClient(Host, Port, UserName, password) { OperationTimeout = TimeSpan.FromSeconds(60) };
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
