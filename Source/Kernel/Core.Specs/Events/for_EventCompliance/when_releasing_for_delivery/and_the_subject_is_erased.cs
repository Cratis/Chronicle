// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_for_delivery;

public class and_the_subject_is_erased : given.an_event_for_delivery
{
    void Establish() => _keys.GetErasureForRelease(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>())
        .Returns(new EncryptionKeyErasure(EncryptionKeyRevision.Initial, [], true));

    Task Because() => ReleaseForDelivery();

    [Fact] void should_empty_the_protected_value() => ((object)((dynamic)_result[0].Content).name).ShouldEqual(string.Empty);
    [Fact] void should_remove_the_generations() => _result[0].GenerationalContent.ShouldBeEmpty();
    [Fact] void should_remove_the_generational_hashes() => _result[0].GenerationalHashes.ShouldBeEmpty();
    [Fact] void should_remove_the_hash() => _result[0].Context.Hash.ShouldEqual(EventHash.NotSet);
    [Fact] void should_mark_history_as_withheld() => _result[0].HistoryWithheld.ShouldBeTrue();
}
