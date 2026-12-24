using System;
using System.Collections.Generic;
using System.Linq;

namespace WinVora;

// Browser und viele andere Programme laufen als Dutzende gleichnamige Prozesse.
// Die Liste zeigt sie als eine Zeile mit ihrer Summe.
internal sealed record ProcessGroup(ProcessUsageItem Total, IReadOnlyList<ProcessUsageItem> Items)
{
    public static List<ProcessGroup> Create(IEnumerable<ProcessUsageItem> items, string sort)
    {
        var groups = items.GroupBy(item => item.Name, StringComparer.OrdinalIgnoreCase).Select(group =>
        {
            List<ProcessUsageItem> members = Sort(group, item => item, sort).ToList();
            ProcessUsageItem first = members[0];
            return new ProcessGroup(members.Count == 1 ? first : first with
            {
                CpuPercent = Math.Min(100, members.Sum(item => item.CpuPercent)),
                WorkingSetBytes = members.Sum(item => item.WorkingSetBytes),
                DiskBytesPerSecond = members.Sum(item => item.DiskBytesPerSecond),
                NetworkConnectionCount = members.Sum(item => item.NetworkConnectionCount),
                AttentionLevel = members.Max(item => item.AttentionLevel),
                ActivityScore = members.Sum(item => item.ActivityScore)
            }, members);
        });
        return Sort(groups, group => group.Total, sort).ToList();
    }

    private static IEnumerable<T> Sort<T>(IEnumerable<T> source, Func<T, ProcessUsageItem> item, string sort) => sort switch
    {
        "Cpu" => source.OrderByDescending(entry => item(entry).CpuPercent),
        "Ram" => source.OrderByDescending(entry => item(entry).WorkingSetBytes),
        "Disk" => source.OrderByDescending(entry => item(entry).DiskBytesPerSecond),
        "Network" => source.OrderByDescending(entry => item(entry).NetworkConnectionCount),
        "Name" => source.OrderBy(entry => item(entry).Name, StringComparer.CurrentCultureIgnoreCase),
        _ => source.OrderByDescending(entry => item(entry).ActivityScore)
    };
}
