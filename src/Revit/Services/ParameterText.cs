using System;
using System.Globalization;
using Autodesk.Revit.DB;

namespace BimOpenToolkit.Revit.Services
{
    /// <summary>Turns parameter values into text people can edit, and back.</summary>
    public static class ParameterText
    {
        private static bool IsYesNo(Parameter p) => p.Definition.GetDataType() == SpecTypeId.Boolean.YesNo;

        public static string Read(Parameter p)
        {
            if (!p.HasValue) return "";
            switch (p.StorageType)
            {
                case StorageType.String: return p.AsString() ?? "";
                case StorageType.Double: return p.AsValueString() ?? p.AsDouble().ToString("R", CultureInfo.CurrentCulture);
                case StorageType.Integer:
                    return IsYesNo(p) ? (p.AsInteger() != 0 ? "Yes" : "No") : p.AsInteger().ToString(CultureInfo.InvariantCulture);
                case StorageType.ElementId:
                    return p.AsValueString() ?? p.Element.Document.GetElement(p.AsElementId())?.Name ?? "";
                default: return "";
            }
        }

        /// <summary>Checks text without changing the model. Returns null when valid, or the reason it is not.
        /// 'set' writes the parsed value and must run inside a transaction.</summary>
        public static string? Parse(Parameter p, string text, out Func<bool>? set)
        {
            set = null;
            switch (p.StorageType)
            {
                case StorageType.String:
                    set = () => p.Set(text);
                    return null;
                case StorageType.Integer when IsYesNo(p):
                    switch (text.Trim().ToLowerInvariant())
                    {
                        case "yes": case "true": case "1": set = () => p.Set(1); return null;
                        case "no": case "false": case "0": set = () => p.Set(0); return null;
                        default: return "Use Yes or No";
                    }
                case StorageType.Integer:
                    if (!int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var i)) return "Not a whole number";
                    set = () => p.Set(i);
                    return null;
                case StorageType.Double:
                    var spec = p.Definition.GetDataType();
                    var ok = UnitUtils.IsMeasurableSpec(spec)
                        ? UnitFormatUtils.TryParse(p.Element.Document.GetUnits(), spec, text, out var d)
                        : double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out d);
                    if (!ok) return "Not a valid value for this parameter";
                    set = () => p.Set(d);
                    return null;
                default: return "This kind of parameter cannot be edited in Excel";
            }
        }
    }
}
