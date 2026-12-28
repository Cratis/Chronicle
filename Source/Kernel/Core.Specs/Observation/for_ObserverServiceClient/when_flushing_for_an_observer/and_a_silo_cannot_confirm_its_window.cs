// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.for_ObserverServiceClient.when_flushing_for_an_observer;

public class and_a_silo_cannot_confirm_its_window
{
    [Theory]
    [InlineData(false, typeof(ObserverFlushFailed))]
    [InlineData(true, typeof(ObserverFlushFailed))]
    [InlineData(false, typeof(TimeoutException))]
    [InlineData(true, typeof(TimeoutException))]
    [InlineData(false, typeof(TaskCanceledException))]
    [InlineData(true, typeof(TaskCanceledException))]
    [InlineData(false, typeof(BulkWindowHasFailedWrites))]
    public async Task should_keep_another_fault_or_cancellation_in_preference_to_a_marked_window(bool reverse, Type expected)
    {
        var details = new ObserverDetails(new("observer", "store", "namespace", "event-log"), ObserverType.Projection);
        var marked = Substitute.For<IObserverService>();
        marked.FlushFor(details, false).Returns(Task.FromException<Guid[]>(new BulkWindowHasFailedWrites()));
        var other = Substitute.For<IObserverService>();
        other.FlushFor(details, false).Returns(expected == typeof(TaskCanceledException)
            ? Task.FromCanceled<Guid[]>(new CancellationToken(canceled: true))
            : Task.FromException<Guid[]>((Exception)Activator.CreateInstance(expected)!));
        Dictionary<SiloAddress, IObserverService> silos = new()
        {
            [SiloAddress.FromParsableString("127.0.0.1:11111@1")] = reverse ? other : marked,
            [SiloAddress.FromParsableString("127.0.0.1:11112@1")] = reverse ? marked : other
        };

        var failure = await Catch.Exception(() => ObserverServiceClient.FlushSilosFor(silos, details, false));

        failure?.GetType().ShouldEqual(expected);
    }
}
