// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_MongoDBConverter.when_getting_the_stored_child_identifier;

public class and_the_conversion_fails : given.a_converter_with_a_composite_child_key_schema
{
    const string InvalidGuid = "invalid-guid-example";

    BsonValue _identifier;

    void Because() => _identifier = _converter.ToStoredChildIdentifier(new Dictionary<string, object?> { ["id"] = "a", ["tenant"] = InvalidGuid }, _identifierPath);

    [Fact] void should_return_the_renamed_untyped_form() => _identifier.ShouldEqual<BsonValue>(new BsonDocument { ["_id"] = "a", ["tenant"] = InvalidGuid });

    [Fact]
    void should_warn_without_logging_the_value_or_exception()
    {
        var arguments = _logger.ReceivedCalls().Single(call => call.GetMethodInfo().Name == "Log").GetArguments();
        ((LogLevel)arguments[0]!).ShouldEqual(LogLevel.Warning);
        arguments[2]!.ToString()!.Contains(InvalidGuid, StringComparison.Ordinal).ShouldBeFalse();
        arguments[3].ShouldBeNull();
    }
}
