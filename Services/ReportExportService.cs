using Microsoft.UI.Xaml;
using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Windows.Storage.Pickers;

namespace WinVora
{
    internal static class ReportExportService
    {
        public static async Task<bool> SaveTextAsync(Window owner, string suggestedName, string content)
        {
            var picker = new FileSavePicker(owner.AppWindow.Id) { SuggestedFileName = suggestedName };
            picker.FileTypeChoices.Add("Text", new[] { ".txt" });
            var file = await picker.PickSaveFileAsync();
            if (file == null) return false;
            await File.WriteAllTextAsync(file.Path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            return true;
        }

        public static async Task<bool> SaveAsync(Window owner, string suggestedName, string typeName, string extension, string content)
        {
            var picker = new FileSavePicker(owner.AppWindow.Id) { SuggestedFileName = suggestedName };
            picker.FileTypeChoices.Add(typeName, new[] { extension });
            var file = await picker.PickSaveFileAsync();
            if (file == null) return false;
            await File.WriteAllTextAsync(file.Path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            return true;
        }

        public static async Task<bool> SaveCsvAsync(Window owner, string suggestedName, string content)
        {
            var picker = new FileSavePicker(owner.AppWindow.Id) { SuggestedFileName = suggestedName };
            picker.FileTypeChoices.Add("CSV", new[] { ".csv" });
            var file = await picker.PickSaveFileAsync();
            if (file == null) return false;
            await File.WriteAllTextAsync(file.Path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            return true;
        }

        public static async Task<bool> SaveSupportZipAsync(Window owner, string suggestedName, string report)
        {
            var picker = new FileSavePicker(owner.AppWindow.Id) { SuggestedFileName = suggestedName };
            picker.FileTypeChoices.Add("ZIP", new[] { ".zip" });
            var file = await picker.PickSaveFileAsync();
            if (file == null) return false;

            await using var stream = new FileStream(file.Path, FileMode.Create, FileAccess.ReadWrite, FileShare.None, 81920, useAsync: true);
            using var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: false);
            var entry = archive.CreateEntry("WinVora-Supportbericht.txt", CompressionLevel.Optimal);
            await using var entryStream = entry.Open();
            await using var writer = new StreamWriter(entryStream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            await writer.WriteAsync(report);
            return true;
        }
    }
}
