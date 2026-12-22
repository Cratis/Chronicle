// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Schemas.for_JsonSchemaContentExtensions.when_comparing_content;

public class and_numbers_differ_beyond_the_precision_of_a_double : Specification
{
    bool _result;

    void Because() => _result = JsonSchema.FromJson("""{"type":"number","default":0.1}""").HasSameContentAs(JsonSchema.FromJson("""{"type":"number","default":0.10000000000000001}"""));

    [Fact] void should_not_be_the_same() => _result.ShouldBeFalse();
}
