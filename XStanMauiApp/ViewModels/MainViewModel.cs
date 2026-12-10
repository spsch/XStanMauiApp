using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using XStanMauiApp.Services;

namespace XStanMauiApp.ViewModels
{
    public sealed class MainViewModel : INotifyPropertyChanged
    {
        private readonly IFileUploadService _uploader;
        private string? _filePath;
        private string _status = "Ready. Add a file to begin.";
        private double _progress;
        private bool _isBusy;
        private bool _lastUploadFailed;

        private readonly PasswordVault _vault;

        public MainViewModel(IFileUploadService uploader, PasswordVault vault)
        {
            _uploader = uploader;
            _vault = vault;
            AddFileCommand = new Command(async () => await AddFileAsync(), () => !IsBusy);
            UploadCommand = new Command(async () => await UploadAsync(), () => !IsBusy && HasFile);
            TryAgainCommand = new Command(async () => await UploadAsync(), () => !IsBusy && HasFile && _lastUploadFailed);
        }

        public string AppName => "XStan Uploader";
        public string FooterText => $"{AppName} © {DateTime.Now.Year}";

        public ICommand AddFileCommand { get; }
        public ICommand UploadCommand { get; }
        public ICommand TryAgainCommand { get; }

        public bool HasFile => !string.IsNullOrEmpty(_filePath);
        public string FileText => HasFile ? _filePath! : "No file selected";

        public string Status { get => _status; private set => Set(ref _status, value); }
        public double Progress { get => _progress; private set => Set(ref _progress, value); }

        public bool IsBusy
        {
            get => _isBusy;
            private set { if (Set(ref _isBusy, value)) RefreshCommands(); }
        }

        private async Task AddFileAsync()
        {
            var page = Application.Current?.Windows.FirstOrDefault()?.Page;
            if (page is null) return;

            // Menu of ways to add a file.
            var choice = await page.DisplayActionSheetAsync("Add File", "Cancel", HasFile ? "Remove current file" : null,
                "Browse for a file…", "Browse for an image…");
            switch (choice)
            {
                case "Browse for a file…":
                    await PickAsync(PickOptions.Default);
                    break;
                case "Browse for an image…":
                    await PickAsync(PickOptions.Images);
                    break;
                case "Remove current file":
                    SetFile(null);
                    Status = "File removed.";
                    break;
            }
        }

        private async Task PickAsync(PickOptions options)
        {
            try
            {
                var result = await FilePicker.Default.PickAsync(options);
                if (result is null) { Status = "No file selected."; return; }
                var problem = MenuFileValidator.Validate(result.FullPath);
                if (problem is not null)
                {
                    Status = $"Rejected: {problem}";
                    await ShowResultAsync("NOK", problem);
                    return;
                }
                SetFile(result.FullPath);
                Status = $"Added {result.FileName}.";
            }
            catch (Exception ex)
            {
                Status = $"Could not add file: {ex.Message}";
            }
        }

        private async Task UploadAsync()
        {
            if (!HasFile) return;
            if (!await EnsurePasswordAsync()) { Status = "Upload cancelled: no server password."; return; }

            IsBusy = true;
            Progress = 0;
            Status = "Uploading…";
            var ok = false;
            string detail;
            try
            {
                var progress = new Progress<double>(p =>
                {
                    Progress = p;
                    Status = $"Uploading… {p:P0}";
                });
                await _uploader.UploadAsync(_filePath!, progress);
                _lastUploadFailed = false;
                Progress = 1;
                Status = "Upload completed.";
                ok = true;
                detail = "File uploaded to the server over SFTP.";
            }
            catch (Exception ex)
            {
                _lastUploadFailed = true;
                Status = $"Upload failed: {ex.Message} Press Try Again.";
                detail = ex.Message;
            }
            finally
            {
                IsBusy = false;
            }
            await ShowResultAsync(ok ? "OK" : "NOK", detail);
        }

        /// <summary>Asks for the server password once and stores it encrypted (Windows DPAPI).</summary>
        private async Task<bool> EnsurePasswordAsync()
        {
            if (_vault.HasPassword) return true;
            var page = Application.Current?.Windows.FirstOrDefault()?.Page;
            if (page is null) return false;
            var pwd = await page.DisplayPromptAsync("server password", "Enter the FTP password (stored encrypted):",
                "Save", "Cancel", maxLength: 128);
            if (string.IsNullOrEmpty(pwd)) return false;
            _vault.Save(pwd);
            return true;
        }

        private static Task ShowResultAsync(string result, string detail)
        {
            var page = Application.Current?.Windows.FirstOrDefault()?.Page;
            return page is null ? Task.CompletedTask : page.DisplayAlertAsync("Upload result", $"{result}{Environment.NewLine}{detail}", "OK");
        }

        private void SetFile(string? path)
        {
            _filePath = path;
            _lastUploadFailed = false;
            Progress = 0;
            OnChanged(nameof(HasFile));
            OnChanged(nameof(FileText));
            RefreshCommands();
        }

        private void RefreshCommands()
        {
            ((Command)AddFileCommand).ChangeCanExecute();
            ((Command)UploadCommand).ChangeCanExecute();
            ((Command)TryAgainCommand).ChangeCanExecute();
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new(name));

        private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return false;
            field = value;
            OnChanged(name);
            return true;
        }
    }
}
