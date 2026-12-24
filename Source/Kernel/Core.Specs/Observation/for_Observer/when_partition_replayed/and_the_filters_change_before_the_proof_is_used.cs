// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed;

[PerFactSpecificationLifecycle]
public class and_the_filters_change_before_the_proof_is_used : given.an_observer_and_a_partition_replay_job
{
    [Theory]
    [InlineData("audited", "audited", false)]
    [InlineData("audited", "other", true)]
    [InlineData("audited", null, true)]
    [InlineData(null, "audited", false)]
    public async Task should_keep_the_failure_unless_the_replay_covers_the_current_filters(string? replayed, string? current, bool failed)
    {
        var resubscribed = false;
        WhenProofIsStored = async () =>
        {
            await Subscribe(WithTag(current));
            resubscribed = true;
        };

        var job = await StartReplay(wildcard: false, filters: WithTag(replayed));
        await CompleteStep(job, filtersApplied: WithTag(replayed));

        resubscribed.ShouldBeTrue();
        PartitionIsFailed.ShouldEqual(failed);
        PartitionIsHeld.ShouldBeFalse();
    }

    static ObserverFilters? WithTag(string? tag) => tag is null ? null : new([tag]);
}
