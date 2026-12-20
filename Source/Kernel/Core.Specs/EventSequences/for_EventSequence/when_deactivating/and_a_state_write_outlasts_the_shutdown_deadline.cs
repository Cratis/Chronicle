// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Configuration;
using Orleans.TestKit;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_deactivating;

public class and_a_state_write_outlasts_the_shutdown_deadline : given.an_event_sequence
{
    readonly CancellationTokenSource _deadline = new();
    readonly TaskCompletionSource _writeStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _releaseWrite = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly given.SnapshottingSequenceStorage _snapshots = new(_ => Task.CompletedTask);
    Exception? _error;

    protected override Task<EventSequence> CreateEventSequence()
    {
        _silo = new();
        ConfigureSilo();
        var budget = Substitute.For<IShutdownDrainBudget>();
        budget.IsStopping.Returns(true);
        budget.Token.Returns(_deadline.Token);
        _silo.AddService(budget);
        _snapshots.State.ConstraintIndexWatermark = EventSequenceNumber.First;
        _silo.Options.StorageFactory = _ => _snapshots;
        return base.CreateEventSequence();
    }

    async Task Establish()
    {
        // Only the second append leaves state pending after the first append's snapshot.
        await AppendAnEvent();
        await AppendAnEvent();
        _snapshots.BeforeWrite = () =>
        {
            _writeStarted.SetResult();
            return _releaseWrite.Task;
        };
    }

    async Task Because()
    {
        var deactivation = _eventSequence.OnDeactivateAsync(new DeactivationReason(DeactivationReasonCode.None, string.Empty), CancellationToken.None);
        try
        {
            await _writeStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), EventTimeProvider);
            await _deadline.CancelAsync();
            _error = await Cratis.Specifications.Catch.Exception(() => deactivation.WaitAsync(TimeSpan.FromSeconds(5), EventTimeProvider));
        }
        finally
        {
            _releaseWrite.SetResult();
        }
    }

    void Destroy() => _deadline.Dispose();

    [Fact] void should_complete_deactivation_without_waiting_for_the_state_write() => _error.ShouldBeNull();
}
