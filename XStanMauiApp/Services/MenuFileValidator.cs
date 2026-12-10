using System.Text;

namespace XStanMauiApp.Services
{
    /// <summary>Accepts only a real PDF file named "denni_menu.pdf".</summary>
    public static class MenuFileValidator
    {
        public const string RequiredName = "denni_menu.pdf";

        /// <summary>Returns null when valid, otherwise the reason it was rejected.</summary>
        public static string? Validate(string path)
        {
            if (!File.Exists(path)) return "File does not exist.";

            if (!string.Equals(Path.GetFileName(path), RequiredName, StringComparison.OrdinalIgnoreCase))
                return $"Only a file named \"{RequiredName}\" is allowed.";

            var header = new byte[5];
            using (var fs = File.OpenRead(path))
            {
                if (fs.Read(header, 0, header.Length) < header.Length || Encoding.ASCII.GetString(header) != "%PDF-")
                    return "File content is not a PDF (missing %PDF- header).";
            }
            return null;
        }
    }
}
