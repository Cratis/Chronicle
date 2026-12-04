// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Projections.Engine.for_KeyResolvers.when_reusing_fold_parent_history;

public class and_requests_are_equal : Specification
{
    readonly IEventSequenceStorage _storage = Substitute.For<IEventSequenceStorage>();
    AppendedEvent _second;
    AppendedEvent _third;

    void Establish()
    {
        dynamic content = new ExpandoObject();
        dynamic item = new ExpandoObject();
        item.name = "original";
        content.items = new object[] { item };
        _storage.WithParentHistory("parent", AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(new("a", 1), 0) with { Content = (ExpandoObject)content });
    }

    async Task Because()
    {
        var scope = new FoldParentHistorySink(_storage);
        var first = await FoldParentHistorySink.ReadCandidate(_storage, scope, "parent", ["b", "a", "a"], 1, 1);
        ((dynamic)first!.Content).items[0].name = "first mutation";
        _second = (await FoldParentHistorySink.ReadCandidate(_storage, scope, "parent", ["a", "b"], 1, 1))!;
        ((dynamic)_second.Content).items[0].name = "second mutation";
        _third = (await FoldParentHistorySink.ReadCandidate(_storage, scope, "parent", ["b", "a"], 1, 1))!;
    }

    [Fact] async Task should_read_once_for_the_same_type_set() =>
        await _storage.ReceivedWithAnyArgs(1).GetInstancesOfAnyInRange(default!, default!, default!, default!);

    [Fact] void should_not_share_the_nested_candidate_with_any_consumer() =>
        ((string)((dynamic)_third.Content).items[0].name).ShouldEqual("original");
}
