// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink;

public class when_applying_a_fenced_global_write : given.an_overlay_over_an_origin
{
    Exception _error;

    async Task Because()
    {
        var initial = await ReadForWrite("a");
        _error = await Catch.Exception(() => _overlay.ApplyChanges(KeyFor("a"), Changeset(initial, Set(initial, "status", "shipped")), WrittenAt, SinkWriteMode.FencedGlobal));
    }

    [Fact] void should_refuse_to_write_the_global_instance() => _error.ShouldBeOfExactType<FencedWriteNotSupportedException>();
    [Fact] void should_not_write_anything() => _own.Collection.ShouldBeEmpty();
}
