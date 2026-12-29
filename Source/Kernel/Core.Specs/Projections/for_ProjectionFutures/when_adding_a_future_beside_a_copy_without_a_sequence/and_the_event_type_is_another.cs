// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.for_ProjectionFutures.when_adding_a_future_beside_a_copy_without_a_sequence;

public class and_the_event_type_is_another : given.a_copy_without_a_sequence
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task should_replace_the_copy(bool pinned, bool asReference)
    {
        var added = CreateFuture("source", new("another-child", 1));

        var pending = await Add(added, pinned, asReference);

        pending.ShouldEqual(1);
        (await HeldFutures()).ShouldContainOnly(added.Id);
        _writes.ShouldEqual([$"save {added.Id}", $"remove {_copy.Id}"]);
    }
}
