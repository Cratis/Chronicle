// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Concepts.Branches.for_BranchDescriptor;

public class when_creating_a_rehearsal : Specification
{
    BranchDescriptor _rehearsal;

    void Because() => _rehearsal = BranchDescriptor.ForRehearsal("Staging", false, DateTimeOffset.UnixEpoch);

    [Fact] void should_be_a_rehearsal() => _rehearsal.Kind.ShouldEqual(BranchKind.Rehearsal);
    [Fact] void should_be_forked_from_main() => _rehearsal.Origin.IsMain.ShouldBeTrue();
    [Fact] void should_have_no_lease() => _rehearsal.Lease.ShouldBeNull();
    [Fact] void should_see_its_origin_live() => _rehearsal.ForkPoint.ShouldEqual(EventSequenceNumber.Unavailable);
    [Fact] void should_use_the_lowercased_name_as_identifier() => _rehearsal.Id.Value.ShouldEqual("staging");
    [Fact] void should_use_the_lowercased_name_as_suffix() => _rehearsal.Suffix.Value.ShouldEqual("staging");
    [Fact] void should_keep_the_merge_setting() => _rehearsal.AllowMerge.ShouldBeFalse();
    [Fact] void should_refuse_a_reserved_name() => Catch.Exception(() => BranchDescriptor.ForRehearsal("Production", false, DateTimeOffset.UnixEpoch)).ShouldBeOfExactType<InvalidRehearsalName>();
}
