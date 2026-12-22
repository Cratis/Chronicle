// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Compliance;
using NSubstitute.ExceptionExtensions;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_for_delivery;

public class and_the_key_read_fails : given.an_event_for_delivery
{
    void Establish() => _keys.TryGetAtRevisionFor(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>(), Arg.Any<EncryptionKeyRevision>())
        .ThrowsAsync(new IOException("unreachable"));

    async Task Because() => _error = await Catch.Exception(ReleaseForDelivery);

    [Fact] void should_hold_the_delivery() => _error.ShouldBeOfExactType<ProtectedContentUnavailable>();
    [Fact] void should_not_carry_the_storage_failure() => _error.InnerException.ShouldBeNull();
}
