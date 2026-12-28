// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSink.when_finding;

public class the_state_of_an_instance : given.a_sink
{
    ExpandoObject _found;
    ExpandoObject _missing;

    void Establish() => _transport.Stored["customer-1"] = new JsonObject { ["Name"] = "Ada", ["Age"] = 36 };

    async Task Because()
    {
        _found = await _sink.FindOrDefault("customer-1");
        _missing = await _sink.FindOrDefault("customer-2");
    }

    [Fact] void should_read_the_state_from_the_service() => ((IDictionary<string, object?>)_found)["Name"].ShouldEqual("Ada");
    [Fact] void should_use_the_read_operation() => _transport.Calls.TrueForAll(_ => _.Operation == "GetCustomer").ShouldBeTrue();
    [Fact] void should_find_nothing_for_an_unknown_key() => _missing.ShouldBeNull();
}
