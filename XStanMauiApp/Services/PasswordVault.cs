using System.Security.Cryptography;
using System.Text;

namespace XStanMauiApp.Services
{
    /// <summary>
    /// Stores the FTP password encrypted with Windows DPAPI (current-user scope, plus an app-specific entropy).
    /// Only the same Windows user on the same machine can decrypt the file.
    /// </summary>
    public sealed class PasswordVault
    {
        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("XStanMauiApp.FtpPassword.v1");

        private readonly string _path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "XStanMauiApp", "ftp.pwd");

        public bool HasPassword => File.Exists(_path);

        public void Save(string password)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var cipher = ProtectedData.Protect(Encoding.UTF8.GetBytes(password), Entropy, DataProtectionScope.CurrentUser);
            File.WriteAllBytes(_path, cipher);
        }

        public string Load()
        {
            var plain = ProtectedData.Unprotect(File.ReadAllBytes(_path), Entropy, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(plain);
        }
    }
}
