// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventTypes.for_EventTypeRegistrar;

[PerFactSpecificationLifecycle]
public class when_changing_a_recorded_default : given.additive_evolution_enabled
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_classify_as_breaking_and_reject_registration(bool usesSeparateDefaults)
    {
        const string OriginalDefault = """{"type":"object","properties":{"name":{"type":"string"},"age":{"type":"integer","default":42}}}""";
        await Register(OriginalDefault);
        var registration = usesSeparateDefaults
            ? RegistrationWithDefaults(Extended, ("/properties/age", "43"))
            : Registration(OriginalDefault.Replace("42", "43", StringComparison.Ordinal));

        var check = (await _subject.Check("test-store", [registration], _storage)).Single();
        check.Accepted.ShouldBeFalse();
        check.Classification.ShouldEqual(nameof(Schemas.SchemaEvolutionKind.Breaking));
        (await Catch.Exception(() => Register(registration))).ShouldBeOfExactType<EventTypeSchemaChanged>();
    }
}
