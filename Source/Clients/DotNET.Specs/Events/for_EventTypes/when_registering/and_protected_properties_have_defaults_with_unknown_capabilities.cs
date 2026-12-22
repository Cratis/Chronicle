// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Schemas;
using static Cratis.Chronicle.Events.for_EventTypes.given.protected_event_types;

namespace Cratis.Chronicle.Events.for_EventTypes.when_registering;

public class and_protected_properties_have_defaults_with_unknown_capabilities : given.a_generator_with_protection_support
{
    void Establish() => ((IKernelCapabilities)_eventStore.Connection).CapabilitiesAreKnown.Returns(false);

    [Theory]
    [InlineData(typeof(WithProtectedConcept), "PII")]
    [InlineData(typeof(WithProtectedProperty), "PII")]
    [InlineData(typeof(WithProtectedItems), "PII")]
    [InlineData(typeof(WithEncryptedConcept), "EncryptedSubject")]
    public async Task should_keep_the_protection_where_every_stored_shape_accepts_it(Type type, string metadata)
    {
        await Register(type);

        var sent = await JsonSchema.FromJsonAsync(_request.Types.Single().Schema);
        var precise = _generator.Generate(type);
        var legacy = _generator.GenerateLegacyEventType(type);
        sent.ActualProperties["value"].ToJson().ShouldEqual(precise.ActualProperties["value"].ToJson());
        sent.ToJson().Contains($"\"{metadata}\"").ShouldBeTrue();
        sent.ActualProperties["other"].ToJson().ShouldEqual(LegacyShape);

        // The comparison current kernels make, for a type stored precisely and one stored in the legacy shape.
        precise.IsCompatibleWith(sent).ShouldBeTrue();
        precise.MorePrecise(sent).ToJson().ShouldEqual(precise.ToJson());
        legacy.IsCompatibleWith(sent).ShouldBeTrue();
        legacy.MorePrecise(sent).ToJson().ShouldEqual(sent.ToJson());
    }
}
