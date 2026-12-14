// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Properties;
using ProtoBuf;

namespace Cratis.Chronicle.Services.Projections.Definitions.for_ProjectionDefinitionConverters;

public class when_round_tripping_update_only : Specification
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_preserve_the_wire_value(bool updateOnly)
    {
        var definition = new FromDefinition(new Dictionary<PropertyPath, string>(), PropertyExpression.NotSet, null) { UpdateOnly = updateOnly };

        Serializer.DeepClone(definition.ToContract()).ToChronicle().UpdateOnly.ShouldEqual(updateOnly);
    }
}
