// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches.for_BranchNamespaces;

public class when_addressing : Specification
{
    [Fact] void should_address_a_rehearsal_by_its_lowercased_name() => BranchNamespaces.ForRehearsal("tenant-a", "Staging").Value.ShouldEqual("tenant-a~staging");
    [Fact] void should_refuse_a_reserved_rehearsal_name() => Catch.Exception(() => BranchNamespaces.ForRehearsal("tenant-a", "Main")).ShouldBeOfExactType<InvalidRehearsalName>();
    [Fact] void should_see_a_branch_of_main_as_a_branch() => BranchNamespaces.IsBranch("tenant-a~main~abcdefghij").ShouldBeTrue();
    [Fact] void should_see_a_branch_of_a_rehearsal_as_a_branch() => BranchNamespaces.IsBranch("tenant-a~staging~abcdefghij").ShouldBeTrue();
    [Fact] void should_not_see_a_rehearsal_as_a_branch() => BranchNamespaces.IsBranch("tenant-a~staging").ShouldBeFalse();
    [Fact] void should_not_see_a_namespace_as_a_branch() => BranchNamespaces.IsBranch("tenant-a").ShouldBeFalse();
}
