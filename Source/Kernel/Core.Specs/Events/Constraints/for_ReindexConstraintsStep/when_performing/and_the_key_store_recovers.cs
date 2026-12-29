// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Events.Constraints.for_ReindexConstraintsStep.when_performing;

public class and_the_key_store_recovers : for_ReindexConstraintsStep.given.a_reindex_step_with_protected_claims
{
    async Task Establish()
    {
        _failingManagers[SecondPerson] = _protection.ManagerWithUnreadableFence(new TimeoutException());
        await Perform();
        _failingManagers.Clear();
    }

    async Task Because() => await Perform();

    [Fact] void should_succeed() => _result.TryGetException(out _).ShouldBeFalse();
    [Fact] async Task should_restore_the_claim() => (await _claims.GetFor(SecondPerson, _unique)).ShouldNotBeEmpty();
}
