using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace WinVora
{
    internal static class ProgramListExporter
    {
        public static string ToText(IReadOnlyCollection<InstalledProgram> programs, bool english)
        {
            var lines = new List<string>
            {
                Localization.In(english, "Uninstall.WinVoraInstalledPrograms"),
                $"{Localization.In(english, "Uninstall.Created")}: {DateTime.Now:g}",
                $"{Localization.In(english, "Uninstall.Count")}: {programs.Count}",
                new string('-', 80)
            };
            lines.AddRange(programs.Select(program =>
                $"{program.DisplayName} | {Value(program.Version)} | {program.Publisher} | " +
                $"{Value(program.SizeDisplay, Localization.In(english, "Common.Unknown"))} | {Value(program.InstallDate)}"));
            return string.Join(Environment.NewLine, lines);
        }

        public static string ToCsv(IReadOnlyCollection<InstalledProgram> programs, bool english, char separator = ',')
        {
            string header = Localization.In(english, "Uninstall.NameVersionPublisherSizeInstall");
            header = header.Replace(',', separator);
            return header + Environment.NewLine + string.Join(Environment.NewLine, programs.Select(program =>
                string.Join(separator, new[] { program.DisplayName, program.Version, program.Publisher, program.SizeDisplay, program.InstallDate }.Select(Escape))));
        }

        private static string Value(string value, string fallback = "-") => string.IsNullOrWhiteSpace(value) ? fallback : value;
        private static string Escape(string value) => $"\"{(value ?? "").Replace("\"", "\"\"")}\"";
    }
}
