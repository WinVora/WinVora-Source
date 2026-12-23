using System.Collections.Generic;

namespace WinVora
{
    public static partial class Localization
    {
        private static IReadOnlyDictionary<string, (string De, string En)> GetRestorePointTexts() =>
            new Dictionary<string, (string De, string En)>
            {
                ["RestorePoint.RestorePointCreated"] = ("Wiederherstellungspunkt erstellt", "Restore point created"),
            };
    }
}
