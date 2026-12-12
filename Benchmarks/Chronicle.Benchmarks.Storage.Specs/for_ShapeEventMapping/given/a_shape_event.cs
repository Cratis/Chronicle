// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Benchmarks.Shape;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Specifications;

namespace Cratis.Chronicle.Benchmarks.Storage.for_ShapeEventMapping.given;

public class a_shape_event : Specification
{
    protected ShapeEvent Event = default!;
    protected JsonSchema Schema = default!;
    protected IExpandoObjectConverter Converter = default!;

    async Task Establish()
    {
        Event = new(
            "namespace-00",
            42,
            "event-type",
            3,
            "source-type",
            "source-id",
            "stream-type",
            "stream-id",
            ["first", "second"],
            [new("named", "tag-value")],
            "subject",
            Guid.NewGuid(),
            new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero),
            """{"first":"one","second":"two"}""");
        Schema = await JsonSchema.FromJsonAsync("""{"type":"object","properties":{"first":{"type":"string"},"second":{"type":"string"}}}""");
        Converter = new ExpandoObjectConverter(new TypeFormats());
    }
}
