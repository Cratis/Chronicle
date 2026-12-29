// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Events.Constraints.for_Constraints.when_registering;

/// <summary>
/// A silo of an earlier release serves neither the new grain nor the new grain calls.
/// </summary>
public class and_an_older_release_is_in_the_cluster : for_ConstraintReindexReconciler.given.an_event_store_that_can_owe_rebuilds
{
    void Establish() => ClusterRuns(
        ClusterReleaseBoundary.ConstraintReindexObligations,
        new(ClusterReleaseBoundary.ConstraintReindexObligations.Major - 1, 0, 0));

    async Task Because() => await _constraints.Register([Unique("UniqueEmail", "UserRegistered")]);

    [Fact] void should_start_the_rebuild() => StartedNames.ShouldContainOnly("UniqueEmail");
    [Fact] async Task should_not_store_an_obligation() => (await Owed()).ShouldBeEmpty();
    [Fact] async Task should_use_the_call_every_release_serves() => await _admissions[First].Received(1).Request(Arg.Any<ReindexConstraintsRequest>());
    [Fact] async Task should_not_use_the_new_call() => await _admissions[First].DidNotReceive().Admit(Arg.Any<ReindexConstraintsRequest>());
}
