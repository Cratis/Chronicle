// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_composite_key.given;

/// <summary>
/// A key with a time, whose stored id only holds hours and minutes.
/// </summary>
public class a_composite_key_lookup_table_with_a_time : a_composite_key_lookup_table
{
    protected static readonly TimeOnly _wholeMinute = new(23, 59, 0);
    protected static readonly TimeOnly _halfMinute = new(23, 59, 30);

    protected override JsonSchema CreateSchema() => JsonSchema.FromJson("""{"type":"object","properties":{"id":{"type":"object","properties":{"first":{"type":"string"},"second":{"type":"string","format":"time"}}},"name":{"type":"string"}}}""");

    protected Task Write(TimeOnly time, string name) => Write(Parts(time), name);

    protected Task<CompositeKeyLookupResult> Lookup(TimeOnly time) =>
        ((ISinkCompositeKeyLookup)_sink).FindByCompositeKey(new Key(Parts(time), ArrayIndexers.NoIndexers));

    static ExpandoObject Parts(TimeOnly time)
    {
        var parts = new ExpandoObject();
        ((IDictionary<string, object?>)parts)["first"] = "a";
        ((IDictionary<string, object?>)parts)["second"] = time;
        return parts;
    }
}
