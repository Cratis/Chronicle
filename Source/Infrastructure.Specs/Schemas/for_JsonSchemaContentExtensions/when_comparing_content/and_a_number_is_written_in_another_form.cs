// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Schemas.for_JsonSchemaContentExtensions.when_comparing_content;

public class and_a_number_is_written_in_another_form : Specification
{
    bool _result;

    void Because() => _result = JsonSchema.FromJson("""{"type":"number","default":19.90}""").HasSameContentAs(JsonSchema.FromJson("""{"type":"number","default":19.9}"""));

    [Fact] void should_be_the_same() => _result.ShouldBeTrue();
}
