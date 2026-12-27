// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Microsoft.Extensions.Logging.Abstractions;

using FailedPartition = Cratis.Chronicle.Storage.Sinks.FailedPartition;

namespace Cratis.Chronicle.Observation.for_ObserverBulkDrain.when_draining;

public class and_recording_a_batch_of_failures_throws : Specification
{
    readonly ObserverDetails _details = new(new("observer", "store", "namespace", "event-log"), ObserverType.Projection);
    readonly FailedPartition[] _failures = [new("first", 42UL), new("second", 43UL)];
    IObserver _observer;
    ObserverBulkDrain _drain;
    FailedPartition[] _returned;

    void Establish()
    {
        var factory = Substitute.For<IGrainFactory>();
        _observer = Substitute.For<IObserver>();
        factory.GetGrain<IObserver>(_details.Key).Returns(_observer);
        _observer.PartitionsFailed(Arg.Any<IReadOnlyCollection<FailedPartition>>()).Returns(Task.FromException(new InvalidOperationException("observer unavailable")));
        _drain = new(factory, NullLogger<ObserverService>.Instance);
    }

    Task Because()
    {
        Action<IEnumerable<FailedPartition>> returnFailures = failures => _returned = failures.ToArray();
        return _drain.Drain(_details,
            _ => Task.FromResult<(IEnumerable<FailedPartition>, Action<IEnumerable<FailedPartition>>?)>((_failures, returnFailures)),
            CancellationToken.None);
    }

    [Fact] async Task should_keep_the_single_batch_report() =>
        await _observer.Received(1).PartitionsFailed(Arg.Is<IReadOnlyCollection<FailedPartition>>(failures => failures.SequenceEqual(_failures)));

    [Fact] void should_return_the_whole_batch_for_reporting_again() => _returned.ShouldEqual(_failures);
}
