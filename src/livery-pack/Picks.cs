using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace LiveryPack;

/// <summary>The Workshop items to subscribe to, and the ones already dealt with.</summary>
internal static class Picks
{
    /// <summary>One item per line: its number, then anything. Lines without a number are notes.</summary>
    internal static List<ulong> Read(IEnumerable<string> lines) => lines
        .Select(line => ulong.TryParse(line.TrimStart().Split(' ', '\t')[0], out ulong id) ? id : 0)
        .Where(id => id != 0).Distinct().ToList();

    internal static List<ulong> Left(string list, string donePath)
    {
        var done = new HashSet<ulong>(File.Exists(donePath) ? Read(File.ReadLines(donePath)) : new List<ulong>());
        return Read(list.Split('\n')).Where(id => !done.Contains(id)).ToList();
    }
}
