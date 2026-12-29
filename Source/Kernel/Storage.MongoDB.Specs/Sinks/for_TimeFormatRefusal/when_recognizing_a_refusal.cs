// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Sinks.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_TimeFormatRefusal;

public class when_recognizing_a_refusal : Specification
{
    [Fact] void should_recognize_a_refused_write() => TimeFormatRefusal.IsRefusal(server_errors.Write(server_errors.ValidationFailed)).ShouldBeTrue();
    [Fact] void should_recognize_a_refused_command() => TimeFormatRefusal.IsRefusal(server_errors.Command(server_errors.ValidationFailed)).ShouldBeTrue();
    [Fact] void should_recognize_a_refused_bulk_write() => TimeFormatRefusal.IsRefusal(Bulk()).ShouldBeTrue();
    [Fact] void should_recognize_a_missing_hint() => TimeFormatRefusal.IsRefusal(server_errors.Write(server_errors.BadValue, server_errors.MissingHint)).ShouldBeTrue();
    [Fact] void should_not_call_a_refused_write_a_missing_hint() => TimeFormatRefusal.IsMissingHint(server_errors.Write(server_errors.ValidationFailed)).ShouldBeFalse();
    [Fact] void should_ignore_another_bad_value() => TimeFormatRefusal.IsRefusal(server_errors.Write(server_errors.BadValue)).ShouldBeFalse();
    [Fact] void should_ignore_another_failure() => TimeFormatRefusal.IsRefusal(new TimeoutException()).ShouldBeFalse();

    static MongoBulkWriteException<BsonDocument> Bulk() =>
        server_errors.Bulk(0, ServerErrorCategory.Uncategorized, server_errors.ValidationFailed, "refused", [new DeleteOneModel<BsonDocument>(new BsonDocument())]);
}
