namespace BimOpenToolkit.Core
{
    public sealed class HealthMetric
    {
        public HealthMetric(string name, double value, double? warnAt, double? badAt, string advice, string unit = "")
        { Name = name; Value = value; WarnAt = warnAt; BadAt = badAt; Advice = advice; Unit = unit; }

        public string Name { get; }
        public double Value { get; }
        public double? WarnAt { get; }
        public double? BadAt { get; }
        public string Unit { get; }
        public string Advice { get; }
        public string Display => Value.ToString(Unit.Length > 0 ? "N1" : "N0") + (Unit.Length > 0 ? " " + Unit : "");
        public string Status => WarnAt == null && BadAt == null ? "Info"
            : Value >= BadAt ? "Needs attention" : Value >= WarnAt ? "Watch" : "Good";
    }
}
