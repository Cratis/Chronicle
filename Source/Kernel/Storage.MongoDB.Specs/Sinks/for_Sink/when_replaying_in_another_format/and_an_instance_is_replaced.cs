// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_replaying_in_another_format;

public class and_an_instance_is_replaced : given.a_replay_that_holds_times_as_text
{
    ReplaceOneModel<BsonDocument> _replacement;

    async Task Because()
    {
        await _sink.ReplaceIsolated(_timeKey, new ExpandoObject(), 42UL);
        _replacement = _batches.Single().Operations.Single() as ReplaceOneModel<BsonDocument>;
    }

    [Fact] void should_write_the_time_as_a_date() => _replacement.Replacement["_id"]["opens"].BsonType.ShouldEqual(BsonType.DateTime);
    [Fact] void should_not_hint_the_index_only_text_containers_have() => _replacement.Hint.ShouldBeNull();
    [Fact] void should_not_bypass_validation() => _batches.Single().Options?.BypassDocumentValidation.ShouldNotEqual(true);
}
