using System.Net.Http.Headers;

namespace XStanMauiApp.Services
{
    /// <summary>Uploads a file as multipart/form-data to a configurable HTTP endpoint, reporting progress 0..1.</summary>
    public sealed class HttpFileUploadService : IFileUploadService
    {
        // Replace with the real upload endpoint.
        public static readonly Uri DefaultEndpoint = new("https://httpbin.org/post");

        private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromMinutes(10) };
        private readonly Uri _endpoint = DefaultEndpoint;

        public async Task UploadAsync(string filePath, IProgress<double> progress, CancellationToken cancellationToken = default)
        {
            await using var file = File.OpenRead(filePath);
            using var content = new MultipartFormDataContent();
            var fileContent = new ProgressStreamContent(file, progress);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            content.Add(fileContent, "file", Path.GetFileName(filePath));

            using var response = await Client.PostAsync(_endpoint, content, cancellationToken);
            response.EnsureSuccessStatusCode();
            progress.Report(1);
        }

        private sealed class ProgressStreamContent : HttpContent
        {
            private const int BufferSize = 81920;
            private readonly Stream _source;
            private readonly IProgress<double> _progress;

            public ProgressStreamContent(Stream source, IProgress<double> progress)
            {
                _source = source;
                _progress = progress;
            }

            protected override async Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context)
            {
                var buffer = new byte[BufferSize];
                long total = _source.Length, sent = 0;
                int read;
                while ((read = await _source.ReadAsync(buffer)) > 0)
                {
                    await stream.WriteAsync(buffer.AsMemory(0, read));
                    sent += read;
                    if (total > 0) _progress.Report((double)sent / total);
                }
            }

            protected override bool TryComputeLength(out long length)
            {
                length = _source.Length;
                return true;
            }
        }
    }
}
