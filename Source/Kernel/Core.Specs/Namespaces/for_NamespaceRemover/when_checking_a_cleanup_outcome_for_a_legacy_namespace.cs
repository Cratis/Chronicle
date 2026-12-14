// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_checking_a_cleanup_outcome_for_a_legacy_namespace : given.a_namespace_remover
{
    static readonly EventStoreNamespaceName _legacyNamespace = "tenant,tenant";
    static readonly GrainId _observerGrain = GrainId.Create("observer", new ObserverKey("observer", _eventStore, _legacyNamespace, EventSequenceId.Log).ToString());

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_only_require_the_reminders_cleanup_removes(bool remindersRemain)
    {
        // Observer state rows remain: for a legacy name they are removed later, when the incarnation is forgotten.
        _eventStoreStorage.GetNamespace(_legacyNamespace).Returns(_namespaceStorage);
        _reminderTable.ReadRows(Arg.Any<uint>(), Arg.Any<uint>()).Returns(call => Task.FromResult(call.ArgAt<uint>(0) == 0 && remindersRemain
            ? new ReminderTableData([new ReminderEntry { GrainId = _observerGrain, ReminderName = "observer", ETag = "etag" }])
            : new ReminderTableData([])));
        var lifecycle = NamespaceLifecycle.Open(_legacyNamespace, NamespaceIncarnationId.New(), DateTimeOffset.UtcNow)
            .BeginRemoval(Guid.NewGuid(), DateTimeOffset.UtcNow)
            .BeginAttempt(DateTimeOffset.UtcNow) with { Stage = NamespaceRemovalStage.Cleanup };

        var verified = await _remover.OutcomeReached(_eventStore, lifecycle);

        verified.ShouldEqual(!remindersRemain);
    }
}
