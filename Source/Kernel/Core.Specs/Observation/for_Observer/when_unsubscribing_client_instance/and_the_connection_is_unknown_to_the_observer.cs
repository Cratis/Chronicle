// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_unsubscribing_client_instance;

public class and_the_connection_is_unknown_to_the_observer : given.an_observer_with_a_superseded_client
{
    Task Because() => _observer.UnsubscribeIfMatchesClient("another-connection");

    [Fact] void should_not_write_state() => _storageStats.Writes.ShouldEqual(0);
}
