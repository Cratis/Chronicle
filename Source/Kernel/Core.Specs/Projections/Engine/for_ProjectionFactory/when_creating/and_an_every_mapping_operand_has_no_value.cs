// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json;

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating;

public class and_an_every_mapping_operand_has_no_value : given.a_projection_with_payload_every_mappings
{
    [Theory]
    [InlineData("$add(amount)", "{}")]
    [InlineData("$subtract(amount)", "{}")]
    [InlineData("$add(amount)", """{"amount":null}""")]
    [InlineData("$subtract(amount)", """{"amount":null}""")]
    [InlineData("$add(order.amount)", "{}")]
    [InlineData("$add(price * quantity)", """{"price":2}""")]
    [InlineData("$add(price * quantity)", """{"quantity":2}""")]
    [InlineData("$subtract(price * quantity)", """{"price":2,"quantity":null}""")]
    async Task should_leave_the_target_unchanged(string expression, string content)
    {
        _definition = _definition.WithEveryProperty("total", expression);

        await Project(_unrelated, ContentFrom(content));

        _result["total"].ShouldEqual(10d);
        _result["count"].ShouldEqual(1L);
        JsonSerializer.Serialize(_incoming.Content).ShouldEqual(content);
    }

    [Theory]
    [InlineData("$add(amount)", """{"amount":5}""", 15d)]
    [InlineData("$subtract(amount)", """{"amount":5}""", 5d)]
    [InlineData("$add(price * quantity)", """{"price":2,"quantity":3}""", 16d)]
    async Task should_calculate_when_every_operand_has_a_value(string expression, string content, double expected)
    {
        _definition = _definition.WithEveryProperty("total", expression);

        await Project(_unrelated, ContentFrom(content));

        _result["total"].ShouldEqual(expected);
    }

    static ExpandoObject ContentFrom(string json)
    {
        var content = new ExpandoObject();
        foreach (var property in JsonElement.Parse(json).EnumerateObject())
        {
            ((IDictionary<string, object?>)content)[property.Name] = property.Value.ValueKind == JsonValueKind.Null ? null : property.Value.GetInt32();
        }

        return content;
    }
}
