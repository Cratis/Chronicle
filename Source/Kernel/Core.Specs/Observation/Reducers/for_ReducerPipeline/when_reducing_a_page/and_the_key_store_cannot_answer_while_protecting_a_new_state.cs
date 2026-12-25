// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Observation.Reducers.for_ReducerPipeline.when_reducing_a_page;

public class and_the_key_store_cannot_answer_while_protecting_a_new_state : given.a_page_of_stored_states
{
    bool _keyStoreAnswers;
    ObserverSubscriberResult _firstResult;
    IReadOnlyCollection<Storage.Sinks.FailedPartition> _firstFailedPartitions;
    string[] _firstNotifications;
    string[] _firstWrites;

    void Establish() =>
        _readModelsCompliance.Apply(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Is("second"), Arg.Any<ExpandoObject>())
            .Returns(call => _keyStoreAnswers
                ? Task.FromResult((ExpandoObject)call[4])
                : Task.FromException<ExpandoObject>(new EncryptionKeyFenceUnavailable("some-key")));

    async Task Because()
    {
        await ReduceThePage();
        _firstResult = ResultFor("second");
        _firstFailedPartitions = _outcome.FailedPartitions;
        _firstNotifications = [.. _outcome.Notifications.Keys.Select(_ => _.Value.ToString()!)];
        _firstWrites = [.. _sink.Writes];

        _keyStoreAnswers = true;
        _sink.Writes.Clear();
        await ReduceThePage();
    }

    [Fact] public void should_fail_the_partition_for_the_unavailable_content() => _firstResult.Kind.ShouldEqual(FailureKind.ProtectedContentUnavailable);
    [Fact] public void should_report_nothing_of_the_partition_as_handled() => _firstResult.LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
    [Fact] public void should_not_report_a_failed_write() => _firstFailedPartitions.ShouldBeEmpty();
    [Fact] public void should_only_write_the_other_partitions() => _firstWrites.ShouldContainOnly("first", "third");
    [Fact] public void should_only_announce_the_other_partitions() => _firstNotifications.ShouldContainOnly("first", "third");
    [Fact] public void should_write_the_partition_on_the_next_attempt() => _sink.Writes.ShouldContain("second");
    [Fact] public void should_succeed_on_the_next_attempt() => ResultFor("second").State.ShouldEqual(ObserverSubscriberState.Ok);
}
