// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Globalization;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_with_a_claim;

[Collection(MongoDBCollection.Name)]
public class and_a_join_precedes_the_direct_change(MongoDBFixture fixture) : given.a_mongo_claim(fixture)
{
    SinkClaimOutcome _outcome;

    async Task Because()
    {
        await _sink.ApplyChangesWithResult("joined", ChangesetSettingCountTo(1), 1, SinkWriteMode.Always);
        var direct = ChangesetSettingCountTo(3).Changes.Single();
        var join = new Joined(new ExpandoObject(), 1, "count", ArrayIndexers.NoIndexers, ChangesetSettingCountTo(2).Changes) { HasKeyedFrom = true };
        var claim = Claim();
        var first = await _sink.ApplyChangesWithClaim(_key, Changes(join, direct), 10, SinkWriteMode.Always, claim);
        first.Outcome.ShouldEqual(SinkClaimOutcome.Stored);
        await _sink.ApplyChangesWithResult("joined", ChangesetSettingCountTo(1), 11, SinkWriteMode.Always);
        _outcome = (await _sink.ApplyChangesWithClaim(_key, Changes(join, direct), 10, SinkWriteMode.Always, claim)).Outcome;
    }

    [Fact] void should_report_the_claim_outcome() => _outcome.ShouldEqual(SinkClaimOutcome.AlreadyClaimed);
    [Fact] async Task should_write_the_keyed_row() => (await CurrentCount()).ShouldEqual(3);

    [Fact]
    async Task should_not_repeat_the_join()
    {
        var row = (IDictionary<string, object?>)(await _sink.FindOrDefault("joined"))!;
        Convert.ToInt32(row["count"], CultureInfo.InvariantCulture).ShouldEqual(1);
    }
}
