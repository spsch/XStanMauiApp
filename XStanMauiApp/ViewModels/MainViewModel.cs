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
        private string _status = "Připraven. Vyber soubor pro načtení.";
        private double _progress;
        private bool _isBusy;
        private bool _lastUploadFailed;
        private Color _progressColor = Colors.DodgerBlue;
        private string _progressRemark = "";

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
        public string FileText => HasFile ? _filePath! : "Není vybrán žádný soubor";

        public string Status { get => _status; private set => Set(ref _status, value); }
        public double Progress { get => _progress; private set => Set(ref _progress, value); }

        public Color ProgressColor { get => _progressColor; private set => Set(ref _progressColor, value); }
        public string ProgressRemark { get => _progressRemark; private set => Set(ref _progressRemark, value); }

        private void SetProgressState(Color color, string remark)
        {
            ProgressColor = color;
            ProgressRemark = remark;
        }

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
            var choice = await page.DisplayActionSheetAsync("Vybrat soubor", "Zrušit", HasFile ? "Smazat současný soubor" : null,
                "Vybrat soubor…", "Vybrat obrázek…");
            switch (choice)
            {
                case "Vybrat soubor…":
                    await PickAsync(PickOptions.Default);
                    break;
                case "Vybrat obrázek…":
                    await PickAsync(PickOptions.Images);
                    break;
                case "Smazat současný soubor":
                    SetFile(null);
                    Status = "Soubor smazán.";
                    break;
            }
        }

        private async Task PickAsync(PickOptions options)
        {
            try
            {
                var result = await FilePicker.Default.PickAsync(options);
                if (result is null) { Status = "Není vybrán žádný soubor."; return; }
                var problem = MenuFileValidator.Validate(result.FullPath);
                if (problem is not null)
                {
                    Status = $"Rejected: {problem}";
                    await ShowResultAsync("NOK", problem);
                    return;
                }
                SetFile(result.FullPath);
                Status = $"Přidán soubor {result.FileName}.";
            }
            catch (Exception ex)
            {
                Status = $"Nelze přidat soubor: {ex.Message}";
            }
        }

        private async Task UploadAsync()
        {
            if (!HasFile) return;
            if (!await EnsurePasswordAsync()) { Status = "Chyba: není zadáno heslo."; return; }

            IsBusy = true;
            Progress = 0;
            SetProgressState(Colors.DodgerBlue, "");
            Status = "Nahrávám…";
            var ok = false;
            string detail;
            var notFound = false;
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
                Status = "Upload hotov.";
                SetProgressState(Colors.Green, "ok");
                ok = true;
                detail = "Úspěšně nahráno";
            }
            catch (Exception ex)
            {
                notFound = ex is RemoteDirectoryNotFoundException;
                _lastUploadFailed = true;
                SetProgressState(Colors.Red, "Chyba");
                Status = $"Chyba: {ex.Message} klikni na Zkusit znovu.";
                detail = ex.Message;
            }
            finally
            {
                IsBusy = false;
            }
            if (ok) await ShowMessageAsync("Upload result", detail, "Close");
            else if (notFound) await ShowMessageAsync("Upload result", RemoteDirectoryNotFoundException.UserMessage, "OK");
            else await ShowResultAsync("NOK", detail);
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

        private static Task ShowMessageAsync(string title, string message, string button)
        {
            var page = Application.Current?.Windows.FirstOrDefault()?.Page;
            return page is null ? Task.CompletedTask : page.DisplayAlertAsync(title, message, button);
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
            SetProgressState(Colors.DodgerBlue, "");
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
