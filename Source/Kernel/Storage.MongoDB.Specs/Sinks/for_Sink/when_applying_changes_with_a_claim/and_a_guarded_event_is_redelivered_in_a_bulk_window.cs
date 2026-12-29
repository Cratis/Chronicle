// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_with_a_claim;

[Collection(MongoDBCollection.Name)]
public class and_a_guarded_event_is_redelivered_in_a_bulk_window(MongoDBFixture fixture) : given.a_mongo_claim(fixture)
{
    SinkClaimResult _redelivery;

    async Task Because()
    {
        await _sink.ApplyChangesWithResult(_key, ChangesetSettingCountTo(1), 1, SinkWriteMode.Always);
        await _sink.BeginBulk();
        var claim = Claim();
        await _sink.ApplyChangesWithClaim(_key, ChangesetSettingCountTo(2), 10, SinkWriteMode.OnlyWhenAdvancingWatermark, claim);
        await _sink.FindOrDefault(_key);
        _redelivery = await _sink.ApplyChangesWithClaim(_key, ChangesetSettingCountTo(3), 10, SinkWriteMode.OnlyWhenAdvancingWatermark, claim);
        await _sink.EndBulk();
    }

    [Fact] void should_report_the_existing_claim() => _redelivery.Outcome.ShouldEqual(SinkClaimOutcome.AlreadyClaimed);
    [Fact] void should_not_report_a_superseded_write() => _redelivery.WriteResult.IsSuperseded.ShouldBeFalse();
    [Fact] async Task should_keep_the_first_value() => (await CurrentCount()).ShouldEqual(2);
}
