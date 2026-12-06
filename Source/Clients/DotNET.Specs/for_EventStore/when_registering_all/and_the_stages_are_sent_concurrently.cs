// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.for_EventStore.when_registering_all;

/// <summary>
/// Registration shares its channel with the keep-alive. However many stages can be sent side by side, no more than
/// the bound are on the wire at once.
/// </summary>
public class and_the_stages_are_sent_concurrently : given.an_event_store_with_a_projection_that_cannot_be_built
{
    const int Bound = 2;

    readonly TaskCompletionSource _boundReached = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _acceptStages = new(TaskCreationOptions.RunContinuationsAsynchronously);
    int _onTheWire;
    int _most;

    void Establish()
    {
        SetField("_registrationFanOut", new SemaphoreSlim(Bound));
        _clientArtifacts.Projections.Returns([typeof(BuildableProjection)]);

        // These three stages are dispatched together, so they can exceed the bound if admission is broken.
        _eventStore.Constraints.Register().Returns(_ => Send());
        _eventStore.Reactors.Register().Returns(_ => Send());
        _eventStore.Reducers.Register().Returns(_ => Send());
    }

    async Task Send()
    {
        var onTheWire = Interlocked.Increment(ref _onTheWire);
        int most;
        while (onTheWire > (most = Volatile.Read(ref _most)))
        {
            Interlocked.CompareExchange(ref _most, onTheWire, most);
        }

        if (onTheWire == Bound)
        {
            _boundReached.TrySetResult();
        }

        await _acceptStages.Task;
        Interlocked.Decrement(ref _onTheWire);
    }

    async Task Because()
    {
        await _projections.Discover();

        // The release and the dispatch share a scheduler turn boundary. Even if the second send signals immediately,
        // the release cannot run before registration has offered the remaining stages for admission.
        var scheduler = new ConcurrentExclusiveSchedulerPair().ExclusiveScheduler;
        await Task.Factory.StartNew(RegisterAndAcceptStages, CancellationToken.None, TaskCreationOptions.None, scheduler).Unwrap();
    }

    async Task RegisterAndAcceptStages()
    {
        var registration = _eventStore.RegisterAll();
        try
        {
            await _boundReached.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            _acceptStages.TrySetResult();
            await registration.WaitAsync(TimeSpan.FromSeconds(5));
        }
    }

    [Fact] void should_send_as_many_stages_at_once_as_the_bound_allows() => _most.ShouldEqual(Bound);
    [Fact] void should_send_every_stage()
    {
        _eventStore.Constraints.Received(1).Register();
        _eventStore.Reactors.Received(1).Register();
        _eventStore.Reducers.Received(1).Register();
        _eventStore.Seeding.Received(1).Register();
    }
}
