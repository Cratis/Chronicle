// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Projections.Engine.for_KeyResolvers.when_reusing_fold_parent_history;

public class and_requests_differ : Specification
{
    readonly IEventSequenceStorage _storage = Substitute.For<IEventSequenceStorage>();
    readonly IEventSequenceStorage _otherStorage = Substitute.For<IEventSequenceStorage>();

    async Task Because()
    {
        var scope = new FoldParentHistorySink(_storage);
        await FoldParentHistorySink.ReadCandidate(_storage, scope, "parent", ["a", "b"], 5, 4);
        await FoldParentHistorySink.ReadCandidate(_storage, scope, "parent", ["a", "b"], 5, 4);
        await FoldParentHistorySink.ReadCandidate(_storage, scope, "parent", ["a", "b"], 6, 4);
        await FoldParentHistorySink.ReadCandidate(_storage, scope, "parent", ["a", "b"], 5, 5);
        await FoldParentHistorySink.ReadCandidate(_storage, scope, "parent", ["a|b"], 5, 4);
        await FoldParentHistorySink.ReadCandidate(_storage, scope, "other-parent", ["a", "b"], 5, 4);
        await FoldParentHistorySink.ReadCandidate(_otherStorage, scope, "parent", ["a", "b"], 5, 4);
    }

    [Fact] async Task should_share_only_the_identical_request_even_when_empty() =>
        await _storage.ReceivedWithAnyArgs(5).GetInstancesOfAnyInRange(default!, default!, default!, default!);

    [Fact] async Task should_read_from_the_other_sequence() =>
        await _otherStorage.ReceivedWithAnyArgs(1).GetInstancesOfAnyInRange(default!, default!, default!, default!);
}
