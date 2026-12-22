// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Schemas.for_JsonSchemaContentExtensions.when_comparing_content;

public class and_the_properties_are_in_another_order : Specification
{
    bool _result;

    void Because() => _result = JsonSchema.FromJson("""{"type":"object","properties":{"a":{},"b":{}}}""").HasSameContentAs(JsonSchema.FromJson("""{"type":"object","properties":{"b":{},"a":{}}}"""));

    [Fact] void should_not_be_the_same() => _result.ShouldBeFalse();
}
