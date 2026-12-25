// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_the_key_store_cannot_answer;

/// <summary>
/// Only the kernel's own reads of the key store hold a partition; whatever the client's reducer fails with is its own failure.
/// </summary>
public class and_the_failure_comes_from_the_client : given.a_subscriber_over_protected_state
{
    Exception? _error;

    void Establish() => _clientFailure = new EncryptionKeyStorageUnavailable("some-key", []);

    async Task Because() => _error = await Catch.Exception(() => Deliver());

    [Fact] void should_not_hold_the_partition() => _error.ShouldEqual(_clientFailure);
}
