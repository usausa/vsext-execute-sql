namespace BeaverKnife.ExecuteSql.VisualStudio.Results;

using Microsoft.VisualStudio.Extensibility.UI;

internal sealed class ResultControl : RemoteUserControl
{
    public ResultControl(ResultModel model)
        : base(model)
    {
        ResourceDictionaries.AddEmbeddedResource("BeaverKnife.ExecuteSql.VisualStudio.Plans.PlanResources.xaml");
    }
}
