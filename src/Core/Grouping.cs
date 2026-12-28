using System;
using System.Collections.Generic;
using System.Linq;

namespace BimOpenToolkit.Core
{
    public sealed class NamedGroup<T>
    {
        public NamedGroup(string name, List<T> items) { Name = name; Items = items; }
        public string Name { get; }
        public List<T> Items { get; }
    }

    public static class Grouping
    {
        /// <summary>Groups by identity, not label: two different pipes both called "Pipe" stay
        /// separate and are named "Pipe" and "Pipe (2)". Largest group first.</summary>
        public static List<NamedGroup<T>> By<T, TKey>(IEnumerable<T> items, Func<T, TKey> key, Func<T, string> label)
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            return items.GroupBy(key).OrderByDescending(g => g.Count())
                .Select(g =>
                {
                    var name = label(g.First()).Trim();
                    return new NamedGroup<T>(FileNames.MakeUnique(name.Length == 0 ? "Unnamed" : name, used), g.ToList());
                }).ToList();
        }
    }
}
