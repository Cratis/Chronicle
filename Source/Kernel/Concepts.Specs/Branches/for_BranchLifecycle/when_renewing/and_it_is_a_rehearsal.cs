// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchLifecycle.when_renewing;

public class and_it_is_a_rehearsal : Specification
{
    Exception _error;

    void Because() => _error = Catch.Exception(() => BranchLifecycle.Renew(BranchDescriptor.ForRehearsal("Staging", false, DateTimeOffset.UnixEpoch), DateTimeOffset.UnixEpoch));

    [Fact] void should_refuse_because_rehearsals_have_no_lease() => _error.ShouldBeOfExactType<RehearsalsHaveNoLease>();
}
