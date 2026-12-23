using Microsoft.UI.Xaml;
using Microsoft.Windows.Storage.Pickers;
using System.Threading.Tasks;

namespace WinVora
{
    internal static class FolderPickerService
    {
        // Die Auswahl aus dem Windows App SDK funktioniert auch, wenn WinVora als
        // Administrator läuft. Die ältere aus Windows schlägt dort fehl.
        public static async Task<string?> PickAsync(Window owner) =>
            (await new FolderPicker(owner.AppWindow.Id).PickSingleFolderAsync())?.Path;
    }
}
