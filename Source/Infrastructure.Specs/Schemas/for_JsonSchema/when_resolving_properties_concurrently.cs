// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Schemas.for_JsonSchema;

public class when_resolving_properties_concurrently : Specification
{
    const int Attempts = 16;
    const int Callers = 8;
    const string Schema = """
        {
          "properties": {
            "items": { "type": "array", "items": { "$ref": "#/$defs/item" } },
            "total": { "type": "number" }
          },
          "$defs": {
            "item": { "type": "object", "properties": { "name": { "type": "string" } } }
          }
        }
        """;

    readonly List<JsonObjectType> _types = [];

    async Task Because()
    {
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            var schema = await JsonSchema.FromJsonAsync(Schema);
            using var start = new Barrier(Callers);
            var reads = Enumerable.Range(0, Callers).Select(_ => Task.Factory.StartNew(
                () => ResolveItemNameType(schema, start),
                CancellationToken.None,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default));
            _types.AddRange(await Task.WhenAll(reads));
        }
    }

    [Fact] void should_resolve_the_same_item_property_type_for_every_caller() => _types.TrueForAll(type => type == JsonObjectType.String).ShouldBeTrue();

    static JsonObjectType ResolveItemNameType(JsonSchema schema, Barrier start)
    {
        if (!start.SignalAndWait(TimeSpan.FromSeconds(30)))
        {
            throw new TimeoutException("Concurrent schema readers did not reach the start barrier.");
        }

        var items = schema.ActualProperties["items"];
        return items.Item!.ActualTypeSchema.ActualProperties["name"].Type;
    }
}
