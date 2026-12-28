// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Schemas.for_JsonSchema.when_navigating;

public class to_declarations_whose_names_look_like_paths : Specification
{
    JsonSchema _schema;
    JsonSchema _single;
    JsonSchema _nested;

    void Establish() => _schema = JsonSchema.FromJson("""
        {"type":"object","properties":{
          "a.'].properties['b.":{"type":"object"},
          "a.":{"type":"object","properties":{"b.":{"type":"object"}}}}}
        """);

    void Because()
    {
        _single = _schema.Properties["a.'].properties['b."];
        _nested = _schema.Properties["a."].Properties["b."];
    }

    [Fact] void should_tell_them_apart() => _single.DeclarationIdentity.ShouldNotEqual(_nested.DeclarationIdentity);
    [Fact] void should_identify_the_same_declaration_again() => _schema.Properties["a."].Properties["b."].DeclarationIdentity.ShouldEqual(_nested.DeclarationIdentity);
}
