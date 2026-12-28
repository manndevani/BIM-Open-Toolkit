using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.Revit.DB;
using BimOpenToolkit.Core;

namespace BimOpenToolkit.Revit.Services
{
    public static class DataExporter
    {
        /// <summary>One row per element, one column per parameter. Same-named parameters get separate columns.</summary>
        public static int Properties(string path, IEnumerable<Element> source)
        {
            var elements = source.ToList();
            var names = new Dictionary<long, string>();
            foreach (var e in elements)
                foreach (Parameter p in e.Parameters)
                    if (p.Definition != null) names[p.Id.Value] = p.Definition.Name;
            var columns = names.OrderBy(n => n.Value, StringComparer.CurrentCulture).ToList();
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var fixedHeaders = new[] { "ElementId", "UniqueId", "Category", "Element name" };
            foreach (var h in fixedHeaders) used.Add(h);

            using (var w = new StreamWriter(path, false, new UTF8Encoding(true)))
            {
                Csv.WriteRow(w, fixedHeaders.Concat(columns.Select(c => FileNames.MakeUnique(c.Value, used))));
                foreach (var e in elements)
                {
                    var values = new Dictionary<long, string>();
                    foreach (Parameter p in e.Parameters) if (p.Definition != null) values[p.Id.Value] = ParameterText.Read(p);
                    Csv.WriteRow(w, new[] { Common.IdText(e), e.UniqueId, e.Category?.Name, e.Name }
                        .Concat(columns.Select(c => values.TryGetValue(c.Key, out var v) ? v : "")));
                }
            }
            return elements.Count;
        }

        /// <summary>Shared coordinates, latitude/longitude and MEP connections. Lines give a start and an end row.</summary>
        public static int Coordinates(string path, Document doc, IEnumerable<Element> elements, bool skipFittings)
        {
            var location = doc.ActiveProjectLocation;
            var site = location.GetSiteLocation();
            var origin = location.GetProjectPosition(XYZ.Zero);
            var lat = site.Latitude * 180 / Math.PI;
            var lon = site.Longitude * 180 / Math.PI;
            double M(double feet) => UnitUtils.ConvertFromInternalUnits(feet, UnitTypeId.Meters);
            string F(double v, string format) => v.ToString(format, CultureInfo.InvariantCulture);
            var count = 0;

            using (var w = new StreamWriter(path, false, new UTF8Encoding(true)))
            {
                Csv.WriteRow(w, new[] { "ElementId", "UniqueId", "Category", "Name", "Point", "Easting_m", "Northing_m", "Elevation_m",
                    "Latitude", "Longitude", "FlowIn", "FlowOut", "FlowUnspecified" });
                foreach (var e in elements)
                {
                    if (skipFittings && IsFitting(e)) continue;
                    var points = Points(e).ToList();
                    if (points.Count == 0) continue;
                    var flow = Connections(e, skipFittings);
                    foreach (var (label, point) in points)
                    {
                        // Project position is already rotated to True North, so differences from the origin are true east/north.
                        var p = location.GetProjectPosition(point);
                        var geo = Geo.Offset(lat, lon, M(p.EastWest - origin.EastWest), M(p.NorthSouth - origin.NorthSouth));
                        Csv.WriteRow(w, new[] { Common.IdText(e), e.UniqueId, e.Category?.Name, e.Name, label,
                            F(M(p.EastWest), "F4"), F(M(p.NorthSouth), "F4"), F(M(p.Elevation), "F4"),
                            F(geo.Latitude, "F8"), F(geo.Longitude, "F8"), flow.In, flow.Out, flow.Other });
                    }
                    count++;
                }
            }
            return count;
        }

        private static IEnumerable<(string, XYZ)> Points(Element e)
        {
            if (e.Location is LocationPoint p) yield return ("Location", p.Point);
            else if (e.Location is LocationCurve c && c.Curve.IsBound)
            {
                yield return ("Start", c.Curve.GetEndPoint(0));
                yield return ("End", c.Curve.GetEndPoint(1));
            }
        }

        private static bool IsFitting(Element e)
        {
            switch ((BuiltInCategory)(e.Category?.Id.Value ?? 0))
            {
                case BuiltInCategory.OST_PipeFitting: case BuiltInCategory.OST_PipeAccessory:
                case BuiltInCategory.OST_DuctFitting: case BuiltInCategory.OST_DuctAccessory: return true;
                default: return false;
            }
        }

        private static IEnumerable<Connector> Connectors(Element e)
        {
            var manager = e is MEPCurve curve ? curve.ConnectorManager : (e as FamilyInstance)?.MEPModel?.ConnectorManager;
            return manager == null ? Enumerable.Empty<Connector>()
                : manager.Connectors.Cast<Connector>().Where(c => c.Domain == Domain.DomainPiping || c.Domain == Domain.DomainHvac);
        }

        private static (string In, string Out, string Other) Connections(Element e, bool skipFittings)
        {
            var found = new Dictionary<FlowDirectionType, HashSet<string>>();
            foreach (var c in Connectors(e))
            {
                if (!found.TryGetValue(c.Direction, out var set)) found[c.Direction] = set = new HashSet<string>();
                Follow(c, e.Id, skipFittings, new HashSet<ElementId> { e.Id }, set);
            }
            string Text(FlowDirectionType d) => found.TryGetValue(d, out var s) ? string.Join("|", s) : "";
            return (Text(FlowDirectionType.In), Text(FlowDirectionType.Out), Text(FlowDirectionType.Bidirectional));
        }

        /// <summary>Collects neighbours, walking through chains of fittings (and every branch of a tee) when asked to.</summary>
        private static void Follow(Connector from, ElementId owner, bool skipFittings, HashSet<ElementId> visited, HashSet<string> result)
        {
            foreach (var other in from.AllRefs.Cast<Connector>())
            {
                var next = other.Owner;
                if (next == null || next is MEPSystem || next.Id == owner || !visited.Add(next.Id)) continue;
                if (!skipFittings || !IsFitting(next)) { result.Add(next.UniqueId); continue; }
                foreach (var c in Connectors(next)) Follow(c, next.Id, true, visited, result);
            }
        }
    }
}
