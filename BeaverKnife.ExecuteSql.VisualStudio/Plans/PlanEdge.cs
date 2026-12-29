namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

using System.Globalization;
using System.Runtime.Serialization;

[DataContract]
internal sealed class PlanEdge
{
    public PlanEdge(PlanCard parent, PlanCard child, double gap)
    {
        var rows = child.Node.Rows ?? 0;
        var left = parent.X + parent.Width;
        var middle = left + (gap * 0.4);
        var top = parent.Y + (parent.Height / 2);
        var bottom = child.Y + (child.Height / 2);
        Thickness = 1 + Math.Min(8, Math.Log10(rows + 1));
        var size = 5 + Thickness;
        Line = String.Create(CultureInfo.InvariantCulture, $"M {child.X:0.#},{bottom:0.#} L {middle:0.#},{bottom:0.#} L {middle:0.#},{top:0.#} L {left + size - 1:0.#},{top:0.#}");
        Arrow = String.Create(CultureInfo.InvariantCulture, $"M {left:0.#},{top:0.#} L {left + size:0.#},{top - size:0.#} L {left + size:0.#},{top + size:0.#} Z");
        Label = child.Node.Rows is null ? string.Empty : PlanFormat.FormatShortNumber(rows);
        X = middle + 6;
        Y = bottom - 16 - (Thickness / 2);
    }

    [DataMember]
    public string Line { get; }

    [DataMember]
    public string Arrow { get; }

    [DataMember]
    public double Thickness { get; }

    [DataMember]
    public string Label { get; }

    [DataMember]
    public double X { get; }

    [DataMember]
    public double Y { get; }
}
