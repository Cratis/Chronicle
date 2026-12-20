// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Configuration;
using Orleans.TestKit;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_deactivating;

public class and_a_state_write_outlasts_the_shutdown_deadline : given.an_event_sequence
{
    readonly given.TriggeredRepairDeadline _clock = new();
    readonly TaskCompletionSource _writeStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _releaseWrite = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly given.SnapshottingSequenceStorage _snapshots = new(_ => Task.CompletedTask);
    CancellationTokenSource _deadline = null!;
    bool _deactivatedBeforeTheWriteCompleted;

    protected override Task<EventSequence> CreateEventSequence()
    {
        _silo = new();
        ConfigureSilo();
        _deadline = new(TimeSpan.FromSeconds(1), _clock);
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
            // Expire the budget before the storage call returns its still-pending task.
            _clock.Expire();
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
            _deactivatedBeforeTheWriteCompleted = deactivation.IsCompleted;
        }
        finally
        {
            _releaseWrite.SetResult();
        }

        await deactivation.WaitAsync(TimeSpan.FromSeconds(5), EventTimeProvider);
    }

    void Destroy() => _deadline.Dispose();

    [Fact] void should_wait_for_the_state_write_before_deactivating() => _deactivatedBeforeTheWriteCompleted.ShouldBeFalse();
}
