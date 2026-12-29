namespace BeaverKnife.ExecuteSql.Tools.Execution;

using System.Diagnostics;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Tools.Commands;

public sealed class ExecutionRunnerTests
{
    private const string Script = "a;\n  b;\nc;\nd;";

    [Fact]
    public async Task StatementsAreExecutedInOrder()
    {
        var engine = new FakeEngine();

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest(Script, "x", "base"), changeDirectory: x => engine.Calls.Add($"move {x}"));

        Assert.Equal(["move base", "open x 1", "execute a;", "execute b;", "execute c;", "execute d;", "close"], engine.Calls);
        Assert.Equal(0, result.ExitCode);
        Assert.Collection(
            result.Events,
            static x => Assert.Equal(new StartEvent(7, 1, CliApplication.ToolVersion, "Fake 1.0"), x),
            static x => Assert.Equal(ExecutionStatus.Ok, Assert.IsType<EndEvent>(x).Status));
    }

    [Fact]
    public async Task UnitIsRepeated()
    {
        var engine = new FakeEngine
        {
            UnitCount = 3
        };

        await RequestClient.RunAsync(engine, RequestClient.CreateRequest("a; b;"));

        Assert.Equal(["execute a;", "execute a;", "execute a;", "execute b;", "execute b;", "execute b;", "close"], engine.Calls[1..]);
    }

    [Fact]
    public async Task RepeatIsStoppedByError()
    {
        var engine = new FakeEngine
        {
            UnitCount = 3,
            Execute = static (_, _) => throw new InvalidOperationException("failed")
        };

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest("a; b;"));

        Assert.Equal(["execute a;", "close"], engine.Calls[1..]);
        Assert.Contains("5 statements were not executed.", result.Body.Last(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("a;", "", 1)]
    [InlineData("b;", """{"event":"message","severity":"warning","text":"2 statements were not executed."}""", 2)]
    [InlineData("c;", """{"event":"message","severity":"warning","text":"1 statement was not executed."}""", 3)]
    [InlineData("d;", "", 4)]
    public async Task ExecutionStopsAtError(string failed, string message, int executed)
    {
        var engine = CreateFailingEngine(failed, new InvalidOperationException("failed"));
        var script = failed == "a;" ? "a;" : Script;

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest(script));

        Assert.Equal(executed, engine.Calls.Count(static x => x.StartsWith("execute", StringComparison.Ordinal)));
        Assert.Equal("close", engine.Calls[^1]);
        Assert.Equal(1, result.ExitCode);
        Assert.Equal(message.Length == 0 ? [] : [message], result.Body.Skip(1));
        Assert.Equal(ExecutionStatus.Error, Assert.IsType<EndEvent>(result.Events[^1]).Status);
    }

    [Fact]
    public async Task ExecutionContinuesAfterError()
    {
        var engine = CreateFailingEngine("b;", new InvalidOperationException("failed"));

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest(Script, continueOnError: true));

        Assert.Equal(["execute a;", "execute b;", "execute c;", "execute d;"], engine.Calls[1..^1]);
        Assert.Equal(1, result.ExitCode);
        Assert.Equal(["""{"event":"error","text":"failed","line":2,"column":3}"""], result.Body);
        Assert.Equal(ExecutionStatus.Error, Assert.IsType<EndEvent>(result.Events[^1]).Status);
    }

    [Fact]
    public async Task MessagesOfInnerExceptionsAreIncluded()
    {
        var engine = CreateFailingEngine("a;", new InvalidOperationException("x.", new InvalidOperationException("y.", new InvalidOperationException("x."))));

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest("a;"));

        Assert.Equal(["""{"event":"error","text":"x. y.","line":1,"column":1}"""], result.Body);
    }

    [Fact]
    public async Task ConnectionErrorIsWritten()
    {
        var engine = new FakeEngine { Opening = static _ => Task.FromException(new ConnectionException("14", "Cannot open 'x'.", new InvalidOperationException("y"))) };

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest(Script));

        Assert.Equal(2, result.ExitCode);
        Assert.Equal(["""{"event":"error","code":"14","text":"Cannot open 'x'. y"}"""], result.Body);
        Assert.Equal(ExecutionStatus.Error, Assert.IsType<EndEvent>(result.Events[^1]).Status);
        Assert.Equal(2, result.Events.Count);
    }

    [Theory]
    [InlineData("return", false)]
    [InlineData("return", true)]
    [InlineData("cancel", false)]
    [InlineData("fail", true)]
    public async Task CanceledStatementIsLast(string end, bool continueOnError)
    {
        var input = new RequestInput();
        var engine = new FakeEngine
        {
            Execute = async (unit, token) =>
            {
                if (unit.Keyword != "B")
                {
                    return;
                }

                input.Close();
                await Task.Delay(Timeout.InfiniteTimeSpan, token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                if (end != "return")
                {
                    throw end == "fail" ? new InvalidOperationException("failed") : new OperationCanceledException(token);
                }
            }
        };

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest(Script, continueOnError: continueOnError), input);

        Assert.Equal(["execute a;", "execute b;", "close"], engine.Calls[1..]);
        Assert.Equal(130, result.ExitCode);
        Assert.Equal(["""{"event":"message","severity":"warning","text":"2 statements were not executed."}"""], result.Body);
        Assert.Equal(ExecutionStatus.Canceled, Assert.IsType<EndEvent>(result.Events[^1]).Status);
    }

    [Fact]
    public async Task CanceledConnectionIsNotError()
    {
        var input = new RequestInput();
        var engine = new FakeEngine
        {
            Opening = token =>
            {
                input.Close();
                return Task.Delay(Timeout.InfiniteTimeSpan, token);
            }
        };

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest(Script), input);

        Assert.Equal(130, result.ExitCode);
        Assert.Equal(ExecutionStatus.Canceled, Assert.IsType<EndEvent>(Assert.Single(result.Events)).Status);
    }

    [Fact]
    public async Task ErrorBeforeCancelIsKept()
    {
        var input = new RequestInput();
        var engine = new FakeEngine
        {
            Execute = (unit, token) =>
            {
                if (unit.Keyword == "A")
                {
                    return Task.FromException(new InvalidOperationException("failed"));
                }

                input.Close();
                return Task.Delay(Timeout.InfiniteTimeSpan, token);
            }
        };

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest("a; b;", continueOnError: true), input);

        Assert.Equal(130, result.ExitCode);
        Assert.Equal(["""{"event":"error","text":"failed","line":1,"column":1}"""], result.Body);
        Assert.Equal(ExecutionStatus.Canceled, Assert.IsType<EndEvent>(result.Events[^1]).Status);
    }

    [Theory]
    [InlineData(ConfirmMode.Never, "all; both;")]
    [InlineData(ConfirmMode.WithoutWhere, "a; some;")]
    [InlineData(ConfirmMode.Changes, "a; b;")]
    public async Task ExecutionStartsWithoutConfirmation(ConfirmMode confirm, string sql)
    {
        var engine = new FakeEngine();

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest(sql, confirm: confirm));

        Assert.Equal(0, result.ExitCode);
        Assert.IsType<StartEvent>(result.Events[0]);
        Assert.Equal(4, engine.Calls.Count);
        Assert.Equal(confirm == ConfirmMode.Changes, engine.Calls[0].EndsWith(" read-only", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(ConfirmMode.WithoutWhere, "a; some; all;", ConfirmReason.WithoutWhere, "ALL")]
    [InlineData(ConfirmMode.WithoutWhere, "both; all;", ConfirmReason.WithoutWhere, "ALL")]
    [InlineData(ConfirmMode.Changes, "a; some; some;", ConfirmReason.Changes, "SOME")]
    [InlineData(ConfirmMode.Changes, "both; some; all;", ConfirmReason.WithoutWhere, "SOME", "ALL")]
    public async Task ChangesAreConfirmedBeforeConnection(ConfirmMode confirm, string sql, ConfirmReason reason, params string[] statements)
    {
        var input = new RequestInput();
        var engine = new FakeEngine();
        var calls = -1;

        var result = await RequestClient.RunAsync(
            engine,
            RequestClient.CreateRequest(sql, "x", confirm: confirm),
            input,
            x =>
            {
                if (x.Contains("\"confirm\"", StringComparison.Ordinal))
                {
                    calls = engine.Calls.Count;
                    _ = input.WriteAsync("""{"id":7,"confirm":true}""" + "\n");
                }
            });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(0, calls);
        var value = Assert.IsType<ConfirmEvent>(result.Events[0]);
        Assert.Equal((7, reason, "x", "main"), (value.Id, value.Reason, value.DataSource, value.Database));
        Assert.Equal(statements, value.Statements);
        Assert.Single(result.Events.OfType<ConfirmEvent>());
        Assert.IsType<StartEvent>(result.Events[1]);
        Assert.Equal("open x 1", engine.Calls[0]);
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 130)]
    public async Task RefusedChangeIsConfirmedAfterConnectionIsClosed(bool isConfirmed, int exitCode)
    {
        string[] first = ["open x 1 read-only", "execute query;", "execute b;", "execute hidden;", "close"];
        string[] second = ["open x 1", "execute query;", "execute b;", "execute hidden;", "execute a;", "rollback", "close"];
        var input = new RequestInput();
        var asked = new List<string>();
        FakeEngine? engine = null;
        engine = new FakeEngine
        {
            HasTransaction = true,
            Execute = (unit, _) => (unit.Keyword == "B") && (engine!.Calls.Count == 3) ? Task.FromException(new InvalidOperationException("failed")) : Task.CompletedTask
        };

        var result = await RequestClient.RunAsync(
            engine,
            RequestClient.CreateRequest("query; b; hidden; a;", "x", confirm: ConfirmMode.Changes, continueOnError: true),
            input,
            x =>
            {
                if (x.Contains("\"confirm\"", StringComparison.Ordinal))
                {
                    asked.AddRange(engine.Calls);
                    _ = input.WriteAsync($$"""{"id":7,"confirm":{{(isConfirmed ? "true" : "false")}}}""" + "\n");
                }
            });

        Assert.Equal(exitCode, result.ExitCode);
        Assert.Equal(first, asked);
        Assert.Equal(isConfirmed ? [.. first, .. second] : first, engine.Calls);
        var value = Assert.Single(result.Events.OfType<ConfirmEvent>());
        Assert.Equal((7, ConfirmReason.Refused, "x", "main"), (value.Id, value.Reason, value.DataSource, value.Database));
        Assert.Equal(["HIDDEN"], value.Statements);
        Assert.Equal(isConfirmed ? 2 : 1, result.Events.OfType<StartEvent>().Count());
        Assert.All(result.Events.OfType<ResultSetEvent>(), static x => Assert.Equal(0, x.Index));
        Assert.Equal(isConfirmed ? 1 : 0, result.Events.OfType<MessageEvent>().Count());
    }

    [Fact]
    public async Task RefusedPlanAndChangeAreConfirmedInOrder()
    {
        var input = new RequestInput();
        var engine = new FakeEngine { SupportsPlans = true };

        var result = await RequestClient.RunAsync(
            engine,
            RequestClient.CreateRequest("denied; hidden;", "x", confirm: ConfirmMode.Changes, plan: PlanMode.Actual),
            input,
            x =>
            {
                if (x.Contains("\"confirm\"", StringComparison.Ordinal))
                {
                    _ = input.WriteAsync("""{"id":7,"confirm":true}""" + "\n");
                }
            });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(
            ["open x 1 read-only Actual", "execute denied;", "close", "open x 1 read-only", "execute denied;", "execute hidden;", "close", "open x 1", "execute denied;", "execute hidden;", "close"],
            engine.Calls);
        Assert.Collection(
            result.Events.OfType<ConfirmEvent>(),
            static x =>
            {
                Assert.Equal((7, ConfirmReason.PlanRefused, "x", "main", "denied."), (x.Id, x.Reason, x.DataSource, x.Database, x.Text));
                Assert.Empty(x.Statements);
            },
            static x =>
            {
                Assert.Equal((ConfirmReason.Refused, null), (x.Reason, x.Text));
                Assert.Equal(["HIDDEN"], x.Statements);
            });
        Assert.Empty(result.Events.OfType<MessageEvent>());
    }

    [Theory]
    [InlineData("a;", 0, "")]
    [InlineData("b; a;", 1, "1 statement was not executed.")]
    public async Task RemainingTransactionIsRolledBack(string sql, int exitCode, string message)
    {
        var engine = new FakeEngine
        {
            HasTransaction = true,
            Execute = static (unit, _) => unit.Keyword == "B" ? Task.FromException(new InvalidOperationException("failed")) : Task.CompletedTask
        };

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest(sql));

        Assert.Equal(["rollback", "close"], engine.Calls[^2..]);
        Assert.Equal(exitCode, result.ExitCode);
        Assert.Equal(
            message.Length == 0 ? ["The transaction was rolled back because it was not committed."] : [message, "The transaction was rolled back because it was not committed."],
            result.Events.OfType<MessageEvent>().Select(static x => x.Text));
        Assert.All(result.Events.OfType<MessageEvent>(), static x => Assert.Equal(MessageSeverity.Warning, x.Severity));
    }

    [Fact]
    public async Task RemainingTransactionIsRolledBackAfterCancel()
    {
        var input = new RequestInput();
        var engine = new FakeEngine
        {
            HasTransaction = true,
            Execute = (_, token) =>
            {
                input.Close();
                return Task.Delay(Timeout.InfiniteTimeSpan, token);
            }
        };

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest("a;"), input);

        Assert.Equal(130, result.ExitCode);
        Assert.Equal(["execute a;", "rollback", "close"], engine.Calls[1..]);
        Assert.Equal(["""{"event":"message","severity":"warning","text":"The transaction was rolled back because it was not committed."}"""], result.Body);
    }

    [Fact]
    public async Task ElapsedTimeDoesNotIncludeConnection()
    {
        var watch = new Stopwatch();
        var engine = new FakeEngine
        {
            Opening = async token =>
            {
                await Task.Delay(500, token).ConfigureAwait(true);
                watch.Start();
            }
        };

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest(Script));

        var elapsed = Assert.IsType<EndEvent>(result.Events[^1]).ElapsedMs;
        Assert.InRange(elapsed, 0, watch.Elapsed.TotalMilliseconds + 0.1);
        Assert.Equal(Math.Round(elapsed, 1), elapsed);
    }

    [Theory]
    [InlineData("a;\n.mode csv", """{"event":"error","text":"'.mode' is a command of another tool. Nothing was executed.","line":2,"column":1}""")]
    [InlineData("a;\n b\0", """{"event":"error","text":"The SQL contains a NUL character. Nothing was executed.","line":2,"column":3}""")]
    public async Task UnsupportedTextIsNotExecuted(string sql, string message)
    {
        var engine = new FakeEngine();

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest(sql));

        Assert.Empty(engine.Calls);
        Assert.Equal(1, result.ExitCode);
        Assert.Equal([message], result.Body);
    }

    [Fact]
    public async Task TextWithoutStatementIsNotExecuted()
    {
        var engine = new FakeEngine();

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest("-- a\n;"));

        Assert.Empty(engine.Calls);
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(["""{"event":"message","severity":"info","text":"There is no statement to execute."}"""], result.Body);
        Assert.Equal(ExecutionStatus.Ok, Assert.IsType<EndEvent>(result.Events[^1]).Status);
    }

    [Theory]
    [InlineData(PlanMode.Estimated)]
    [InlineData(PlanMode.Actual)]
    public async Task PlanIsNotSupported(PlanMode plan)
    {
        var engine = new FakeEngine();

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest(Script, plan: plan));

        Assert.Empty(engine.Calls);
        Assert.Equal(2, result.ExitCode);
        Assert.Equal(["""{"event":"error","text":"Execution plans are not supported. Nothing was executed."}"""], result.Body);
    }

    [Theory]
    [InlineData(ConfirmMode.WithoutWhere)]
    [InlineData(ConfirmMode.Changes)]
    public async Task EstimatedPlanIsNotConfirmed(ConfirmMode confirm)
    {
        var engine = new FakeEngine { SupportsPlans = true };

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest("PLAN; ALL;", plan: PlanMode.Estimated, confirm: confirm));

        Assert.Equal(["open Data Source=:memory: 1 Estimated", "execute PLAN;", "execute ALL;", "close"], engine.Calls);
        Assert.Equal(0, result.ExitCode);
        Assert.IsType<PlanEvent>(Assert.Single(result.Events, static x => x is not (StartEvent or EndEvent)));
    }

    [Fact]
    public async Task ActualPlanIsConfirmed()
    {
        var input = new RequestInput();
        var engine = new FakeEngine { SupportsPlans = true };

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest("ALL;", plan: PlanMode.Actual, confirm: ConfirmMode.WithoutWhere), input, _ => input.Close());

        Assert.Empty(engine.Calls);
        Assert.Equal(130, result.ExitCode);
    }

    [Fact]
    public async Task ActualPlanIsReadOnly()
    {
        var engine = new FakeEngine { SupportsPlans = true };

        await RequestClient.RunAsync(engine, RequestClient.CreateRequest("PLAN;", plan: PlanMode.Actual, confirm: ConfirmMode.Changes));

        Assert.Equal("open Data Source=:memory: 1 read-only Actual", engine.Calls[0]);
    }

    [Theory]
    [InlineData("a;", PlanMode.Estimated, 0, """{"event":"message","severity":"info","text":"There is no execution plan for the SQL."}""")]
    [InlineData("a;", PlanMode.Actual, 0, """{"event":"message","severity":"info","text":"There is no execution plan for the SQL."}""")]
    [InlineData("a;", PlanMode.None, 0)]
    [InlineData("FAIL;", PlanMode.Estimated, 1, """{"event":"error","text":"failed","line":1,"column":1}""")]
    public async Task MissingPlanIsReported(string sql, PlanMode plan, int exitCode, params string[] body)
    {
        var engine = new FakeEngine
        {
            SupportsPlans = true,
            Execute = static (unit, _) => unit.Keyword == "FAIL" ? Task.FromException(new InvalidOperationException("failed")) : Task.CompletedTask
        };

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest(sql, plan: plan));

        Assert.Equal(exitCode, result.ExitCode);
        Assert.Equal(body, result.Body);
    }

    private static FakeEngine CreateFailingEngine(string statement, Exception exception) => new()
    {
        Execute = (unit, _) => unit.Text.Trim() == statement ? Task.FromException(exception) : Task.CompletedTask
    };
}
