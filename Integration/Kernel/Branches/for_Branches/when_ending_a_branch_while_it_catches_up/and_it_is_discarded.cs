// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Branches;
using context = Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_ending_a_branch_while_it_catches_up.and_it_is_discarded.context;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_ending_a_branch_while_it_catches_up;

/// <summary>
/// Discarding a branch right after appending to it deletes what it stored without waiting for its observers, which are
/// still catching up and asking the branch catalog for fork points.
/// </summary>
/// <param name="context">The <see cref="context"/> the specification runs against.</param>
[Collection(ChronicleCollection.Name)]
public class and_it_is_discarded(context context) : Given<context>(context)
{
    public class context(ChronicleFixture fixture) : given.a_branch_catching_up(fixture);

    [Fact] void should_discard_the_branch() => Context.Ended.Status.ShouldEqual(BranchStatus.Discarded);
    [Fact] void should_not_wait_for_the_observers_of_the_branch() => Context.Elapsed.ShouldBeLessThan(given.a_branch_catching_up.Limit);
    [Fact] void should_delete_what_the_branch_stored() => Context.StorageRemains.ShouldBeFalse();
}
