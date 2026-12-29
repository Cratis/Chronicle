// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Services.Observation.Reducers.for_Reducers;

public class when_delivering_a_large_state_with_a_date : given.an_observation_stream
{
    const double WriteBound = 19;
    const int Entries = 20_000;
    ExpandoObject _state;
    double _allocationFactor;

    protected override IExpandoObjectConverter CreateExpandoObjectConverter() => new ExpandoObjectConverter(new TypeFormats());

    protected override JsonSchema CreateSchema() => JsonSchema.FromJson("""
        {"type":"object","properties":{"entries":{"type":"array","items":{"type":"object","properties":{
            "name":{"type":"string"},"date":{"type":"string","format":"date"},"count":{"type":"integer"},
            "note":{"type":"string"},"tags":{"type":"array","items":{"type":"string"}}
        }}}}}
        """);

    void Establish()
    {
        var entries = Enumerable.Range(0, Entries).Select(index =>
        {
            IDictionary<string, object?> entry = new ExpandoObject();
            entry["name"] = $"A reasonably long name for entry number {index} in the state";
            entry["date"] = new DateOnly(1990, 1, 2);
            entry["count"] = index;
            entry["note"] = "some note";
            entry["tags"] = new[] { "alpha", "beta", "gamma" };
            return entry;
        }).ToArray();
        _state = new ExpandoObject();
        ((IDictionary<string, object?>)_state)["entries"] = entries;
    }

    void Because()
    {
        // Warm the converter and give the reducer the size of the previous state before measuring.
        Deliver();
        var before = GC.GetAllocatedBytesForCurrentThread();
        var json = Deliver();
        _allocationFactor = (GC.GetAllocatedBytesForCurrentThread() - before) / (double)json.Length;
        Console.WriteLine($"Reducer state with a date: {_allocationFactor:F2}× for {json.Length} ASCII bytes");
    }

    string Deliver()
    {
        _deliver(new("partition", [], _state), new TaskCompletionSource<ReducerSubscriberResult>(TaskCreationOptions.RunContinuationsAsynchronously));
        var delivery = _deliveries[^1];
        Reply(delivery.DeliveryId);
        return delivery.InitialState!;
    }

    [Fact] void should_deliver_within_a_bounded_multiple_of_the_json() => _allocationFactor.ShouldBeLessThan(WriteBound);
}
