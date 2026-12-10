namespace XStanMauiApp.Services
{
    public interface IFileUploadService
    {
        Task UploadAsync(string filePath, IProgress<double> progress, CancellationToken cancellationToken = default);
    }
}
