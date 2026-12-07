// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_UnseenObserverRemoval;

public class when_candidate_lost_its_durable_subscription_a_period_ago : given.a_candidate_with_a_record
{
    int _result;

    async Task Because() => _result = await _removal.Sweep();

    [Fact] void should_remove_it() => _result.ShouldEqual(1);

    protected override Task Seed() => Observer("gone", Old, Old);
}
