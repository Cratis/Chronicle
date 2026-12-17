// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.OptionalScalarsLost;
using ConflictingService = Cratis.Chronicle.Contracts.OptionalScalarsConflict.IMeasurements;
using UnreachableMessageService = Cratis.Chronicle.Contracts.OptionalScalarsUnreachable.IMeasurements;

namespace Cratis.Chronicle.Tools.ProtoGenerator.for_ProtoSchemaGeneration;

public class when_nullable_scalars_cannot_be_applied_safely : Specification
{
    [Theory]
    [InlineData(typeof(ConflictingService))]
    [InlineData(typeof(UnreachableMessageService))]
    [InlineData(typeof(UnpublishedMeasurement))]
    void should_reject_the_assembly_without_publishing_an_incomplete_schema(Type fixture)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => ProtoSchemaGeneration.Generate(fixture.Assembly));
        exception.InnerException.ShouldBeNull();
    }
}
