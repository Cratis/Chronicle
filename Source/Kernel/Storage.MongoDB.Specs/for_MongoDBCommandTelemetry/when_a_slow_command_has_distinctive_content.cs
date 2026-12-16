// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.for_MongoDBCommandTelemetry.given;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBCommandTelemetry;

public class when_a_slow_command_has_distinctive_content : command_events
{
    const string FilterValue = "private-filter-value";
    const string InsertedValue = "private-inserted-value";
    const string ReplyValue = "private-reply-value";

    void Establish() => ConfigureTelemetry(DefaultThreshold);

    void Because()
    {
        var find = new BsonDocument { { "find", WellKnownCollectionNames.Administrators }, { "filter", new BsonDocument("value", FilterValue) } };
        var insert = new BsonDocument { { "insert", WellKnownCollectionNames.Administrators }, { "documents", new BsonArray { new BsonDocument("value", InsertedValue) } } };
        var reply = new BsonDocument("reply", ReplyValue);
        var query = Start(contents: find);
        var write = Start("insert", contents: insert);
        Time.Advance(DefaultThreshold);
        Time.FireTimers();
        Succeed(query, DefaultThreshold, reply: reply);
        Succeed(write, DefaultThreshold, "insert");
    }

    [Theory]
    [InlineData(FilterValue)]
    [InlineData(InsertedValue)]
    [InlineData(ReplyValue)]
    void should_not_include_sensitive_command_or_reply_content(string value)
    {
        var warnings = Logger.Warnings.ToArray();
        warnings.Length.ShouldEqual(3);
        foreach (var warning in warnings)
        {
            warning.Message.ShouldNotContain(value);
            foreach (var field in warning.Values.Values)
            {
                (field?.ToString() ?? string.Empty).ShouldNotContain(value);
            }
        }
    }
}
