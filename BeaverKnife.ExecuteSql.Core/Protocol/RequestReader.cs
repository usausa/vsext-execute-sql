namespace BeaverKnife.ExecuteSql.Core.Protocol;

using System.Text.Json;

public static class RequestReader
{
    private static readonly JsonDocumentOptions Options = new() { AllowDuplicateProperties = false };

    private static readonly string[] RequestKeys =
    [
        "protocol",
        "id",
        "connectionString",
        "baseDirectory",
        "sql",
        "maxRows",
        "maxCellLength",
        "commandTimeout",
        "plan",
        "confirm",
        "continueOnError"
    ];

    private static readonly string[] AnswerKeys = ["id", "confirm"];

    public static ExecuteRequest ReadRequest(string line) => ProtocolJson.Read(line, Options, ReadRequest);

    private static ExecuteRequest ReadRequest(JsonElement root)
    {
        var protocol = root.ReadInt32("protocol");
        if (protocol != ProtocolVersion.Current)
        {
            throw new JsonException($"Protocol '{protocol}' is not supported.");
        }

        CheckKeys(root, RequestKeys);
        return new ExecuteRequest
        {
            Id = root.ReadInt32("id"),
            ConnectionString = root.ReadString("connectionString"),
            BaseDirectory = root.ReadString("baseDirectory"),
            Sql = root.ReadString("sql"),
            MaxRows = root.ReadCount("maxRows"),
            MaxCellLength = root.ReadCount("maxCellLength"),
            CommandTimeout = root.ReadCount("commandTimeout"),
            Plan = root.ReadName("plan", ProtocolNames.PlanModes),
            Confirm = root.ReadName("confirm", ProtocolNames.ConfirmModes),
            ContinueOnError = root.ReadBoolean("continueOnError")
        };
    }

    public static ConfirmAnswer ReadAnswer(string line) => ProtocolJson.Read(line, Options, ReadAnswer);

    private static ConfirmAnswer ReadAnswer(JsonElement root)
    {
        CheckKeys(root, AnswerKeys);
        return new ConfirmAnswer(root.ReadInt32("id"), root.ReadBoolean("confirm"));
    }

    private static void CheckKeys(JsonElement root, string[] keys)
    {
        foreach (var property in root.EnumerateObject())
        {
            if (!keys.Contains(property.Name))
            {
                throw new JsonException($"Unknown key '{property.Name}'.");
            }
        }
    }
}
