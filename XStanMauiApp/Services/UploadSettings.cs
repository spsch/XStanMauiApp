namespace XStanMauiApp.Services
{
    /// <summary>Non-secret connection settings stored in ftpsettings.json (the password lives in <see cref="PasswordVault"/>).</summary>
    public sealed class UploadSettings
    {
        /// <summary>Server IP address or host name.</summary>
        public string Host { get; set; } = "37.9.175.165";

        public string UserName { get; set; } = "portstanle1.portstanley.cz";

        public int FtpPort { get; set; } = 21;

        public int SftpPort { get; set; } = 22;

        /// <summary>Remote directory, relative to the login's start directory.</summary>
        public string RemoteDirectory { get; set; } = "/portstanley.cz/www/img/denni_nabidka";

        /// <summary>Returns null when valid, otherwise the first problem found.</summary>
        public string? Validate()
        {
            if (string.IsNullOrWhiteSpace(Host)) return "Host is empty.";
            if (string.IsNullOrWhiteSpace(UserName)) return "UserName is empty.";
            if (FtpPort is < 1 or > 65535) return $"FtpPort {FtpPort} is out of range.";
            if (SftpPort is < 1 or > 65535) return $"SftpPort {SftpPort} is out of range.";
            if (string.IsNullOrWhiteSpace(RemoteDirectory)) return "RemoteDirectory is empty.";
            if (RemoteDirectory.Split('/', '\\').Contains("..")) return "RemoteDirectory must not contain '..'.";
            return null;
        }

        /// <summary>The directory names of <see cref="RemoteDirectory"/>, outermost first.</summary>
        public string[] RemoteDirectorySegments() =>
            RemoteDirectory.Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        /// <summary>Full remote file path relative to the login directory, using forward slashes.</summary>
        public string RemoteFilePath(string fileName) =>
            RemoteDirectory.Replace('\\', '/').Trim('/') + "/" + fileName;
    }
}
