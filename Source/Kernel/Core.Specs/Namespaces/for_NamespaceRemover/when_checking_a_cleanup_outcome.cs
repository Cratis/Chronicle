// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Namespaces;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_checking_a_cleanup_outcome : given.a_namespace_remover
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task should_verify_that_no_observers_remain_without_reissuing_cleanup(bool statesRemain, bool remindersRemain)
    {
        if (!statesRemain) _observerStates.GetAll().Returns(Task.FromResult<IEnumerable<ObserverState>>([]));
        if (!remindersRemain)
        {
            var other = new ObserverKey("Other", _eventStore, "another-namespace", EventSequenceId.Log);
            _reminderTable.ReadRows(Arg.Any<uint>(), Arg.Any<uint>()).Returns(new ReminderTableData([
                new ReminderEntry { GrainId = GrainId.Create("observer", other.ToString()), ReminderName = "chronicle-observer:alerts", ETag = "etag" }]));
        }

        var verified = await _remover.OutcomeReached(_eventStore, InStage(NamespaceRemovalStage.Cleanup));

        verified.ShouldEqual(!(statesRemain || remindersRemain));
        await _observer.DidNotReceive().Unsubscribe();
        await _observer.DidNotReceive().Remove();
        await _observerWithoutState.DidNotReceive().Unsubscribe();
        await _observerWithoutState.DidNotReceive().Remove();
    }
}
