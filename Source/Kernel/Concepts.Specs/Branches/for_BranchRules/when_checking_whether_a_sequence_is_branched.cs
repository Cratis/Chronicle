// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Concepts.Branches.for_BranchRules;

public class when_checking_whether_a_sequence_is_branched : Specification
{
    [Fact] void should_branch_the_event_log() => BranchRules.IsBranched(EventSequenceId.Log).ShouldBeTrue();
    [Fact] void should_branch_the_system_sequence() => BranchRules.IsBranched(EventSequenceId.System).ShouldBeTrue();
    [Fact] void should_branch_an_application_sequence() => BranchRules.IsBranched("orders").ShouldBeTrue();
    [Fact] void should_keep_the_outbox_on_main() => BranchRules.IsBranched(EventSequenceId.Outbox).ShouldBeFalse();
    [Fact] void should_keep_the_inbox_on_main() => BranchRules.IsBranched(EventSequenceId.Inbox).ShouldBeFalse();
    [Fact] void should_keep_the_inbox_from_another_event_store_on_main() => BranchRules.IsBranched($"{EventSequenceId.InboxPrefix}other-store").ShouldBeFalse();
    [Fact] void should_refuse_appending_to_the_outbox_from_a_rehearsal() => Catch.Exception(() => BranchRules.EnsureBranched(EventSequenceId.Outbox, BranchScope.ForRehearsal("tenant-a", "Staging"))).ShouldBeOfExactType<EventSequenceIsNotBranched>();
}
