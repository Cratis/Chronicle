// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Events.Constraints.for_ReindexConstraintsStep.when_performing;

public class and_a_stored_value_is_corrupt : for_ReindexConstraintsStep.given.a_reindex_step_with_protected_claims
{
    void Establish() => _failingManagers[FirstPerson] = _protection.ManagerWithWrongKey();

    async Task Because() => await Perform();

    [Fact] void should_succeed() => _result.TryGetException(out _).ShouldBeFalse();
    [Fact] async Task should_skip_the_unreadable_claim() => (await _claims.GetFor(FirstPerson, _unique)).ShouldBeEmpty();
    [Fact] async Task should_keep_the_next_persons_claim() => (await _claims.GetFor(SecondPerson, _unique)).ShouldNotBeEmpty();
}
