// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.for_ProjectionFutures.when_adding_a_future_beside_a_copy_without_a_sequence;

public class and_it_is_for_the_same_event : given.a_copy_without_a_sequence
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task should_keep_only_the_copy(bool pinned, bool asReference)
    {
        var pending = await Add(CreateFuture("source", _eventType), pinned, asReference);

        pending.ShouldEqual(1);
        (await HeldFutures()).ShouldContainOnly(_copy.Id);
        _writes.ShouldBeEmpty();
    }
}
