using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Navisworks.Api;
using Autodesk.Navisworks.Api.Clash;

namespace BimOpenToolkit.Navisworks
{
    /// <summary>Hides clash API differences: 2027 keeps tests in nested folders, earlier versions in a flat list.</summary>
    internal static class ClashStore
    {
        public static List<ClashTest> Tests(DocumentClashTests data)
        {
#if NAVIS2027
            return Walk(data.Value.TestsRoot).ToList();
#else
            return data.Tests.OfType<ClashTest>().ToList();
#endif
        }

#if NAVIS2027
        private static IEnumerable<ClashTest> Walk(GroupItem folder)
        {
            foreach (var child in folder.Children)
            {
                if (child is ClashTest test) yield return test;
                else if (child is ClashTestFolder inner) foreach (var t in Walk(inner)) yield return t;
            }
        }

        public static string Person(Assignee a) => a == null || !a.Assigned ? "" : a.DisplayName;
#elif NAVIS2026
        public static string Person(Assignee a) => a == null || !a.Assigned ? "" : a.DisplayName;
#else
        public static string Person(string name) => name ?? "";
#endif

        /// <summary>Swaps a test's results for new ones. Navisworks transactions cannot roll back, so the original is put back by hand on failure.</summary>
        public static void ReplaceChildren(Document doc, ClashTest test, List<SavedItem> children, string undoName)
        {
            var data = doc.GetClash().TestsData;
#if NAVIS2027
            var parent = test.Parent ?? throw new InvalidOperationException("The clash test is no longer in this file.");
            // Folder objects can be refreshed by edits, so find the folder again each time.
            var folder = data.CreateReference(parent);
            var isRoot = parent.Equals(data.Value.TestsRoot);
            GroupItem Parent() => isRoot ? data.Value.TestsRoot : (GroupItem)data.ResolveReference(folder);
            var index = parent.Children.IndexOf(test);
            void Replace(ClashTest with) => data.TestsReplaceWithCopy(Parent(), index, with);
            GroupItem Current() => (GroupItem)Parent().Children[index];
#else
            var index = data.Tests.IndexOf(test);
            void Replace(ClashTest with) => data.TestsReplaceWithCopy(index, with);
            GroupItem Current() => (GroupItem)data.Tests[index];
#endif
            if (index < 0) throw new InvalidOperationException("The clash test is no longer in this file.");
            var backup = (ClashTest)test.CreateCopy();
            var empty = (ClashTest)test.CreateCopyWithoutChildren();
            using (var tx = doc.BeginTransaction(undoName))
            {
                try
                {
                    Replace(empty);
                    foreach (var child in children) data.TestsAddCopy(Current(), child);
                }
                catch
                {
                    Replace(backup);
                    throw;
                }
                finally { tx.Commit(); }
            }
        }
    }
}
