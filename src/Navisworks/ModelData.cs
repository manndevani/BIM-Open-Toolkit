using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.Navisworks.Api;
using BimOpenToolkit.Core;

namespace BimOpenToolkit.Navisworks
{
    public sealed class PropertyValue
    {
        public PropertyValue(VariantData value, string text) { Value = value; Text = text; }
        public VariantData Value { get; }
        public string Text { get; }
        public int Count { get; internal set; }
    }

    public static class ModelData
    {
        /// <summary>Plain text of a value. VariantData.ToString() would add its type, as in "DisplayString:Steel".</summary>
        public static string Text(VariantData v)
        {
            if (v == null) return "";
            switch (v.DataType)
            {
                case VariantDataType.None: return "";
                case VariantDataType.DisplayString: return v.ToDisplayString();
                case VariantDataType.IdentifierString: return v.ToIdentifierString();
                case VariantDataType.Boolean: return v.ToBoolean() ? "Yes" : "No";
                case VariantDataType.Int32: return v.ToInt32().ToString(CultureInfo.InvariantCulture);
                case VariantDataType.DateTime: return v.ToDateTime().ToString("yyyy-MM-dd HH:mm:ss");
                case VariantDataType.NamedConstant: return v.ToNamedConstant().DisplayName;
                case VariantDataType.Double: return Number(v.ToDouble());
                case VariantDataType.DoubleLength: return Number(v.ToDoubleLength());
                case VariantDataType.DoubleArea: return Number(v.ToDoubleArea());
                case VariantDataType.DoubleVolume: return Number(v.ToDoubleVolume());
                case VariantDataType.DoubleAngle: return Number(v.ToDoubleAngle());
                default:
                    var s = v.ToString();
                    var colon = s.IndexOf(':');
                    return colon >= 0 ? s.Substring(colon + 1) : s;
            }
        }

        private static string Number(double d) => d.ToString("0.######", CultureInfo.InvariantCulture);

        public static IEnumerable<ModelItem> Items(Document doc, bool selectionOnly) => selectionOnly
            ? doc.CurrentSelection.SelectedItems.SelectMany(i => i.DescendantsAndSelf).Distinct()
            : doc.Models.SelectMany(m => m.RootItem.DescendantsAndSelf);

        /// <summary>One row per property, across every appended model. Streams to disk, so size is not limited by memory.</summary>
        public static long ExportProperties(Document doc, string path, bool selectionOnly, Func<long, bool> keepGoing)
        {
            long items = 0;
            using (var w = new StreamWriter(path, false, new UTF8Encoding(true)))
            {
                Csv.WriteRow(w, new[] { "Model", "Item number", "Item", "Item type", "Item GUID", "Category", "Property", "Value" });
                foreach (var item in Items(doc, selectionOnly))
                {
                    if (++items % 500 == 0 && !keepGoing(items)) break;
                    var head = new[]
                    {
                        item.AncestorsAndSelf.Where(i => i.HasModel).Select(i => Path.GetFileName(i.Model.SourceFileName)).FirstOrDefault(),
                        items.ToString(CultureInfo.InvariantCulture), item.DisplayName, item.ClassDisplayName,
                        item.InstanceGuid == Guid.Empty ? "" : item.InstanceGuid.ToString()
                    };
                    foreach (var category in item.PropertyCategories)
                        foreach (var property in category.Properties)
                            Csv.WriteRow(w, head.Concat(new[] { category.DisplayName, property.DisplayName, Text(property.Value) }));
                }
            }
            return items;
        }

        /// <summary>Category name to property names, from up to 'limit' items.</summary>
        public static SortedDictionary<string, SortedSet<string>> PropertyNames(Document doc, int limit)
        {
            var found = new SortedDictionary<string, SortedSet<string>>(StringComparer.CurrentCulture);
            foreach (var item in Items(doc, false).Take(limit))
                foreach (var category in item.PropertyCategories)
                {
                    if (string.IsNullOrEmpty(category.DisplayName)) continue;
                    if (!found.TryGetValue(category.DisplayName, out var names)) found[category.DisplayName] = names = new SortedSet<string>(StringComparer.CurrentCulture);
                    foreach (var p in category.Properties) if (!string.IsNullOrEmpty(p.DisplayName)) names.Add(p.DisplayName);
                }
            return found;
        }

        public static List<PropertyValue> Values(Document doc, string category, string property)
        {
            var search = new Search();
            search.Selection.SelectAll();
            search.SearchConditions.Add(SearchCondition.HasPropertyByDisplayName(category, property));
            var values = new Dictionary<string, PropertyValue>();
            foreach (var item in search.FindAll(doc, false))
            {
                var data = item.PropertyCategories.FindPropertyByDisplayName(category, property)?.Value;
                if (data == null) continue;
                var text = Text(data);
                if (text.Length == 0) continue;
                var key = data.DataType + ":" + text;
                if (!values.TryGetValue(key, out var v)) values[key] = v = new PropertyValue(data, text);
                v.Count++;
            }
            return values.Values.OrderBy(v => v.Text, StringComparer.CurrentCulture).ToList();
        }

        /// <summary>Adds a folder holding one live search set per value.</summary>
        public static void CreateSearchSets(Document doc, string category, string property, IEnumerable<PropertyValue> values)
        {
            var folder = new FolderItem { DisplayName = $"{category} - {property}" };
            foreach (var v in values)
            {
                var search = new Search();
                search.Selection.SelectAll();
                search.SearchConditions.Add(SearchCondition.HasPropertyByDisplayName(category, property).EqualValue(v.Value));
                folder.Children.Add(new SelectionSet(search) { DisplayName = v.Text });
            }
            using (var tx = doc.BeginTransaction("Create search sets"))
            {
                doc.SelectionSets.AddCopy(folder);
                tx.Commit();
            }
        }
    }
}
