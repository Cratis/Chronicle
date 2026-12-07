// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Storage.MongoDB.for_ClusterStorage;

public class when_admission_cancels_during_a_cold_event_store_lookup : Specification
{
    ManualResetEventSlim _lookup;
    ManualResetEventSlim _started;
    CancellationTokenSource _admission;
    Exception? _error;

    void Establish()
    {
        _lookup = new();
        _started = new();
        _admission = new();
        var database = Substitute.For<IDatabase>();
        database.GetEventStoreDatabase(Arg.Any<EventStoreName>()).Returns(_ =>
        {
            _started.Set();
            _lookup.Wait(TimeSpan.FromSeconds(30));
            return Substitute.For<IEventStoreDatabase>();
        });

        var read = ClusterStorage.EventStoreDatabaseFor(database, "store", _admission.Token);
        _started.Wait(TimeSpan.FromSeconds(10)).ShouldBeTrue();
        _admission.Cancel();
        _read = read;
    }

    Task<IEventStoreDatabase> _read;

    async Task Because() => _error = await Catch.Exception(() => _read.WaitAsync(TimeSpan.FromSeconds(10)));

    [Fact] void should_stop_waiting_for_the_lookup() => (_error is OperationCanceledException).ShouldBeTrue();

    void Destroy()
    {
        _lookup.Set();
        _admission.Dispose();
    }
}
