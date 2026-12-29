namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

using System.Globalization;
using System.Runtime.Serialization;

[DataContract]
internal sealed class PlanLine
{
    public PlanLine(double thickness, params ReadOnlySpan<(double X, double Y)> points)
    {
        Thickness = thickness;
        Data = Format(points);
    }

    [DataMember]
    public double Thickness { get; }

    [DataMember]
    public string Data { get; }

    public static double GetThickness(PlanNode node) => 1 + Math.Min(8, Math.Log10((node.Rows ?? 0) + 1));

    public static string CreateArrow(double x, double y, double size) =>
        $"{Format((x, y), (x + size, y - size), (x + size, y + size))} Z";

    private static string Format(params ReadOnlySpan<(double X, double Y)> points)
    {
        var parts = new string[points.Length];
        for (var i = 0; i < points.Length; i++)
        {
            parts[i] = String.Create(CultureInfo.InvariantCulture, $"{points[i].X:0.#},{points[i].Y:0.#}");
        }

        return $"M {String.Join(" L ", parts)}";
    }
}
