// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_guarded_on_watermark;

/// <summary>
/// An immediate guarded write the server rejects matches nothing, so its candidate state must not seed the bulk
/// state cache: the next read for the key must see the persisted state.
/// </summary>
/// <param name="fixture">The shared <see cref="MongoDBFixture"/> providing a MongoDB container.</param>
[Collection(MongoDBCollection.Name)]
public class and_a_read_follows_a_rejected_immediate_write_inside_a_bulk_window(MongoDBFixture fixture) : given.an_accumulating_read_model(fixture)
{
    int _countReadAfterTheRejectedWrite;

    async Task Establish()
    {
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), 42UL);
        await _sink.BeginBulk();
    }

    async Task Because()
    {
        // The window has no cached watermark for the key, so the guard is decided by the server (zero match), not the fast path.
        // Already applied at 42: the server rejects it (matches nothing) and the candidate must not be cached.
        await _sink.ApplyChangesImmediately(_key, ChangesetSettingCountTo(99), 42UL, SinkWriteMode.OnlyWhenAdvancingWatermark);

        var instance = await _sink.FindOrDefault(_key);
        _countReadAfterTheRejectedWrite = Convert.ToInt32(
            ((IDictionary<string, object?>)instance!)["count"],
            CultureInfo.InvariantCulture);

        await _sink.EndBulk();
    }

    [Fact] void should_not_hand_the_rejected_state_to_the_next_event() => _countReadAfterTheRejectedWrite.ShouldEqual(1);
}
