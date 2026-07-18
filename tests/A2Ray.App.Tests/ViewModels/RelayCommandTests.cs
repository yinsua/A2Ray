using A2Ray.App.ViewModels;
using Xunit;

namespace A2Ray.App.Tests.ViewModels;

public sealed class RelayCommandTests
{
    [Fact]
    public async Task ExecuteAsync_WhenCanExecuteIsFalse_DoesNotRunOperation()
    {
        var executionCount = 0;
        var command = new RelayCommand(
            () =>
            {
                executionCount++;
                return Task.CompletedTask;
            },
            canExecute: () => false);

        await command.ExecuteAsync();

        Assert.Equal(0, executionCount);
    }

    [Fact]
    public async Task ExecuteAsync_WhenOperationThrows_ReportsFailureWithoutRethrowing()
    {
        Exception? reported = null;
        var command = new RelayCommand(
            () => throw new InvalidOperationException("sensitive detail"),
            onError: exception => reported = exception);

        await command.ExecuteAsync();

        Assert.IsType<InvalidOperationException>(reported);
    }

    [Fact]
    public async Task ExecuteAsync_WhileOperationIsRunning_DoesNotOverlap()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var executionCount = 0;
        var command = new RelayCommand(async () =>
        {
            executionCount++;
            started.SetResult();
            await release.Task;
        });

        var firstExecution = command.ExecuteAsync();
        await started.Task;
        var overlappingExecution = command.ExecuteAsync();

        Assert.False(command.CanExecute(null));
        Assert.Equal(1, executionCount);

        release.SetResult();
        await Task.WhenAll(firstExecution, overlappingExecution);

        Assert.True(command.CanExecute(null));
        Assert.Equal(1, executionCount);
    }
}
