// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts;
using Microsoft.Extensions.Logging;
using NSubstitute.ExceptionExtensions;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_for_delivery;

public class and_the_stored_key_is_damaged : given.an_event_for_delivery
{
    const string StoreMessage = "Damaged key for subject-42";

    void Establish() => _keys.TryGetAtRevisionFor(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>(), Arg.Any<EncryptionKeyRevision>())
        .ThrowsAsync(new FormatException(StoreMessage));

    async Task Because() => _error = await Catch.Exception(ReleaseForDelivery);

    [Fact] void should_hold_the_delivery() => _error.ShouldBeOfExactType<ProtectedContentUnavailable>();
    [Fact] void should_warn_with_the_type_of_the_cause() => _logger.Count(LogLevel.Warning, nameof(FormatException)).ShouldEqual(1);
    [Fact] void should_keep_the_message_of_the_store_out_of_the_log() => _logger.Contains(StoreMessage).ShouldBeFalse();
    [Fact] void should_keep_the_message_of_the_store_out_of_the_failure() => _error.ToString().Contains(StoreMessage, StringComparison.Ordinal).ShouldBeFalse();
}
