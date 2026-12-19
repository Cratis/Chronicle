// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Events.Constraints.for_UniqueConstraintDefinitionExtensions.given;

public abstract class a_timestamp_constraint : Specification
{
    protected const string UtcValue = "2025-01-02T03:04:05Z";
    protected const string LegacyUtcHash = "70d940d98b63fa2151f278f98d422bdaa90c69a2de307afed4507051f81dec7f";

    readonly ExpandoObjectConverter _converter = new(new TypeFormats());
    readonly UniqueConstraintDefinition _definition = new("unique-moment", [new("recorded", ["moment"])]);

    protected IReadOnlyList<UniqueConstraintPropertyAndValue> PropertiesAndValues(string value, string format = "date-time")
    {
        var schema = JsonSchema.FromJson($$"""{"type":"object","properties":{"moment":{"type":"string","format":"{{format}}"} } }""");
        var content = _converter.ToExpandoObject(Encoding.UTF8.GetBytes($$"""{"moment":"{{value}}"}"""), schema);
        return _definition.GetPropertiesAndValues(new([], EventSourceId.New(), "recorded", content)).ToArray();
    }
}
