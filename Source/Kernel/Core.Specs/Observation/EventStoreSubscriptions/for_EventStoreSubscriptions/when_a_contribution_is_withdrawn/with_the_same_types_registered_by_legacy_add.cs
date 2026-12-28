// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_a_contribution_is_withdrawn;

public class with_the_same_types_registered_by_legacy_add : given.a_service_with_contribution_history
{
    async Task Establish()
    {
        CommitContribution();
        await _service.Add(Registration(_x));
    }

    void Because() => CommitContributionWithdrawal();

    [Fact] async Task should_keep_delivering_the_legacy_types() => (await CommittedTypes()).ShouldContainOnly(_x);
}
