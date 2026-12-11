// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchSuffix;

public class when_applying : Specification
{
    [Fact] void should_leave_the_name_unchanged_for_main() => BranchSuffix.None.Apply("orders").ShouldEqual("orders");
    [Fact] void should_join_the_name_and_the_suffix_with_a_tilde() => BranchSuffix.For(new RehearsalName("Staging")).Apply("orders").ShouldEqual("orders~staging");
}
