// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Connections.for_SessionResetPolicy.given;

public class a_connection : Specification
{
    protected static readonly TimeSpan _reportInterval = TimeSpan.FromMinutes(1);

    protected readonly ManualTimeProvider _clock = new();
    protected readonly CancellationTokenSource _shutdown = new();
    protected readonly ConnectionLifecycle _lifecycle = new(NullLogger<ConnectionLifecycle>.Instance);
    protected readonly List<(ConnectionId Id, TimeSpan Time)> _resets = [];
    protected readonly ILogger<ChronicleConnection> _logger = Substitute.For<ILogger<ChronicleConnection>>();
    private protected SessionResetPolicy _policy;
    protected Task _timer = Task.CompletedTask;

    protected ConnectionId CurrentId => _lifecycle.ConnectionId;
    protected virtual SessionResetOptions Options => new() { ResetOnLastingRefusal = true };
    protected virtual double Jitter => 1;

    void Establish()
    {
        _logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        var tasks = Substitute.For<ITaskFactory>();
        tasks.Run(Arg.Any<Func<Task>>(), Arg.Any<CancellationToken>())
            .Returns(call => _timer = call.Arg<Func<Task>>()());
        _policy = new(
            Options,
            TimeSpan.FromMinutes(2),
            _clock,
            () => Jitter,
            tasks,
            () => CurrentId,
            () => _resets.Add((CurrentId, _clock.GetElapsedTime(0))),
            _logger,
            _shutdown.Token);
    }

    async Task Destroy()
    {
        await _shutdown.CancelAsync();
        await AwaitTimer();
        _shutdown.Dispose();
    }

    protected async Task NextId()
    {
        var droppedId = CurrentId;
        await _lifecycle.Disconnected();
        _policy.SessionDropped(droppedId);
    }

    protected void RefuseForTwoMinutes()
    {
        _policy.ReportRefusal(CurrentId);
        _clock.Advance(_reportInterval);
        _policy.ReportRefusal(CurrentId);
        _clock.Advance(_reportInterval);
        _policy.ReportRefusal(CurrentId);
    }

    protected Task AwaitTimer() => _timer.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);

    protected IEnumerable<(LogLevel Level, IReadOnlyList<KeyValuePair<string, object>> State)> Logs() =>
        _logger.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(ILogger.Log))
            .Select(call => ((LogLevel)call.GetArguments()[0]!, (IReadOnlyList<KeyValuePair<string, object>>)call.GetArguments()[2]!));
}
