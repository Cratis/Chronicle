// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchLifecycle.when_discarding;

public class and_it_is_a_rehearsal : Specification
{
    Exception _error;

    void Because() => _error = Catch.Exception(() => BranchLifecycle.Discard(BranchDescriptor.ForRehearsal("Staging", false, DateTimeOffset.UnixEpoch), DateTimeOffset.UnixEpoch));

    [Fact] void should_refuse_because_rehearsals_are_declared_by_the_application() => _error.ShouldBeOfExactType<RehearsalsCannotBeDiscarded>();
}
