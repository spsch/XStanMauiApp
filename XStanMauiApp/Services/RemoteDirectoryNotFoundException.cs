namespace XStanMauiApp.Services
{
    /// <summary>A directory on the configured remote path does not exist on the server.</summary>
    public sealed class RemoteDirectoryNotFoundException : Exception
    {
        public const string UserMessage = "Remote directory not found";

        public string DirectoryName { get; }

        public RemoteDirectoryNotFoundException(string directoryName, string parentPath)
            : base($"{UserMessage}: '{directoryName}' in '{parentPath}'") => DirectoryName = directoryName;
    }
}
