// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Properties;
using ProtoBuf;

namespace Cratis.Chronicle.Services.Projections.Definitions.for_ProjectionDefinitionConverters;

public class when_round_tripping_unmatched_join_fallback : Specification
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_preserve_the_wire_value(bool fallback)
    {
        var definition = new FromEveryDefinition(new Dictionary<PropertyPath, string>(), false) { UnmatchedJoinFallback = fallback };

        Serializer.DeepClone(definition.ToContract()).ToChronicle().UnmatchedJoinFallback.ShouldEqual(fallback);
    }
}
