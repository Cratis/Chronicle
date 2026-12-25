// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay;

public class and_it_has_never_been_observed : given.an_unsubscribed_projection
{
    ReplayRequestOutcome _outcome;

    async Task Establish()
    {
        // Storage answers with an empty record for an observer it does not have.
        _eventStoreNamespaceStorage.Observers.Get(_observerId).Returns(ObserverState.Empty);
        await Crash();
    }

    async Task Because() => _outcome = await _observer.RequestReplay();

    [Fact] void should_report_it_as_never_observed() => _outcome.ShouldEqual(ReplayRequestOutcome.NeverObserved);
    [Fact] void should_store_nothing() => _storageStats.Writes.ShouldEqual(0);
    [Fact] void should_not_start_a_replay() => StartedReplays.ShouldEqual(0);
}
