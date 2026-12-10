// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Schemas.for_JsonSchemaCompatibilityExtensions;

public class when_a_bare_nullable_marker_is_added_to_an_unformatted_property : Specification
{
    JsonSchema _stored;
    JsonSchema _generated;
    bool _upgrade;
    bool _downgrade;

    void Establish()
    {
        _stored = JsonSchema.FromJson("""{"type":"object","properties":{"value":{"type":"string"}}}""");
        _generated = JsonSchema.FromJson("""{"type":"object","properties":{"value":{"type":"string","format":"?"}}}""");
    }

    void Because()
    {
        _upgrade = _stored.IsCompatibleWith(_generated);
        _downgrade = _generated.IsCompatibleWith(_stored);
    }

    [Fact] void should_treat_adding_the_marker_as_compatible() => _upgrade.ShouldBeTrue();
    [Fact] void should_treat_removing_the_marker_as_compatible_for_rolling_upgrades() => _downgrade.ShouldBeTrue();
}
