// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Reducers.for_ReducerPipeline.when_reducing_a_page;

public class and_the_key_store_cannot_answer_for_one_partition : given.a_page_of_stored_states
{
    void Establish() => FailToReleaseTheStateOf("second");

    Task Because() => ReduceThePage();

    [Fact] public void should_only_reduce_the_other_partitions() => _reducerCalls.Single().Select(_ => _.Key.Value).ShouldContainOnly("first", "third");
    [Fact] public void should_only_write_the_other_partitions() => _sink.Writes.ShouldContainOnly("first", "third");
    [Fact] public void should_fail_the_partition_for_the_unavailable_content() => ResultFor("second").Kind.ShouldEqual(FailureKind.ProtectedContentUnavailable);
    [Fact] public void should_report_nothing_of_the_partition_as_handled() => ResultFor("second").LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
    [Fact] public void should_pass_on_the_results_of_the_others() => new[] { ResultFor("first").State, ResultFor("third").State }.ShouldEachConformTo(_ => _ == ObserverSubscriberState.Ok);
    [Fact] public void should_not_report_a_failed_write() => _outcome.FailedPartitions.ShouldBeEmpty();
}
