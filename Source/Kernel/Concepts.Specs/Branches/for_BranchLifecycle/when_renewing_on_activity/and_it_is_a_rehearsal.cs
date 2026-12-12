// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchLifecycle.when_renewing_on_activity;

public class and_it_is_a_rehearsal : Specification
{
    BranchDescriptor _rehearsal;
    BranchTransition _transition;

    void Establish() => _rehearsal = BranchDescriptor.ForRehearsal("Staging", false, DateTimeOffset.UnixEpoch);

    void Because() => _transition = BranchLifecycle.RenewOnActivity(_rehearsal, DateTimeOffset.UnixEpoch + TimeSpan.FromDays(400));

    [Fact] void should_not_change_the_rehearsal() => _transition.HasChanges.ShouldBeFalse();
}
