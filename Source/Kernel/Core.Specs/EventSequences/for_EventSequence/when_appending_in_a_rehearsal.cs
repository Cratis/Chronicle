// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Orleans.TestKit;

namespace Cratis.Chronicle.EventSequences.for_EventSequence;

public class when_appending_in_a_rehearsal : given.an_event_sequence
{
    static readonly BranchScope _scope = BranchScope.ForRehearsal(EventStoreNamespace, "Staging");
    static readonly EventSequenceNumber _originTail = 17UL;
    AppendResult _result;

    protected override EventStoreNamespaceName Namespace => _scope.ScopedNamespace;

    protected override void ConfigureSequenceName()
    {
        var catalog = Substitute.For<IBranchCatalog>();
        catalog.EnsureWritable(Arg.Any<BranchScope>(), Arg.Any<EventSequenceId>()).Returns(BranchDescriptor.ForRehearsal("staging", false, DateTimeOffset.UtcNow));
        _silo.AddProbe(_ => catalog);
        _eventSequenceStorage.GetTailSequenceNumber().Returns(_originTail);
    }

    async Task Because() => _result = await AppendAnEvent();

    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_record_the_tail_of_main_it_saw_as_watermark() => BranchProvenance.WatermarkOf(_appendedCausation).ShouldEqual(_originTail);
    [Fact] void should_record_no_branch() => BranchProvenance.AppendedIn(_appendedCausation).ShouldBeNull();
}
