// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_guarded_on_watermark;

/// <summary>
/// A buffered write answers before the bulk executes, so inside a bulk window a guarded write for a key whose
/// watermark the window does not know yet is sent immediately: the server's rejection is then reported as superseded.
/// </summary>
/// <param name="fixture">The shared <see cref="MongoDBFixture"/> providing a MongoDB container.</param>
[Collection(MongoDBCollection.Name)]
public class and_a_buffered_write_with_an_unknown_watermark_is_rejected(MongoDBFixture fixture) : given.an_accumulating_read_model(fixture)
{
    SinkWriteResult _result;
    int _storedCount;

    async Task Establish()
    {
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), 42UL);
        await _sink.BeginBulk();
    }

    async Task Because()
    {
        // Already applied at 42 and not read in this window, so the window has no cached watermark for the key.
        _result = await _sink.ApplyChangesWithResult(_key, ChangesetSettingCountTo(99), 42UL, SinkWriteMode.OnlyWhenAdvancingWatermark);
        await _sink.EndBulk();

        var instance = await _sink.FindOrDefault(_key);
        _storedCount = Convert.ToInt32(((IDictionary<string, object?>)instance!)["count"], CultureInfo.InvariantCulture);
    }

    [Fact] void should_report_the_write_as_superseded() => _result.IsSuperseded.ShouldBeTrue();
    [Fact] void should_keep_the_stored_state() => _storedCount.ShouldEqual(1);
}
