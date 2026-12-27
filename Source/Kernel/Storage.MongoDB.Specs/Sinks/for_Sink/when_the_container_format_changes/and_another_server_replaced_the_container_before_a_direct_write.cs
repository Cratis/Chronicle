// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_the_container_format_changes;

public class and_another_server_replaced_the_container_before_a_direct_write : given.a_sink_choosing_its_time_mode
{
    readonly List<UpdateOptions?> _writes = [];

    protected override TimeOfDayFormat Requested => TimeOfDayFormat.Text;

    void Establish()
    {
        Holds(Primary, TimeOfDayFormat.Date);
        _primary.UpdateOneAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<UpdateDefinition<BsonDocument>>(), Arg.Any<UpdateOptions>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _writes.Add(call.ArgAt<UpdateOptions>(2));
                return Task.FromResult<UpdateResult>(new UpdateResult.Acknowledged(1, 1, null));
            });
    }

    async Task Because()
    {
        await _sink.ApplyChanges(_firstKey, Changes(1), 1UL);
        Holds(Primary, TimeOfDayFormat.Text);
        await _sink.ApplyChanges(_secondKey, Changes(2), 2UL);
    }

    [Fact] void should_make_the_first_write_for_dates() => (_writes[0]?.BypassDocumentValidation ?? false).ShouldBeFalse();
    [Fact] void should_make_the_second_write_for_text() => (_writes[1]?.BypassDocumentValidation ?? false).ShouldBeTrue();
}
