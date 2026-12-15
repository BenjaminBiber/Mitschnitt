using Mitschnitt.Core.Pipeline;

namespace Mitschnitt.Core.Tests.Pipeline;

/// <summary>Schritt für Tests: zählt Ausführungen und führt optional <paramref name="body"/> aus.</summary>
public sealed class DummyStep(string name, Func<RunStepContext, CancellationToken, Task<StepResult>>? body = null) : IRunStep
{
    private int _executions;

    public string Name => name;

    public bool AppliesTo(Core.Storage.Repositories.RunKind kind) => true;

    public int Executions => Volatile.Read(ref _executions);

    public Task<StepResult> ExecuteAsync(RunStepContext context, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _executions);
        return body is null ? Task.FromResult(StepResult.Done()) : body(context, cancellationToken);
    }
}
