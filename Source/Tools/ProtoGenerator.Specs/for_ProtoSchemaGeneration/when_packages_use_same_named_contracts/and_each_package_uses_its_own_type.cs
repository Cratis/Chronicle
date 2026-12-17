// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.OptionalScalarsFirst;

namespace Cratis.Chronicle.Tools.ProtoGenerator.for_ProtoSchemaGeneration.when_packages_use_same_named_contracts;

public class and_each_package_uses_its_own_type : Specification
{
    IReadOnlyDictionary<string, string> _schemas;

    void Because() => _schemas = ProtoSchemaGeneration.Generate(typeof(IMeasurements).Assembly);

    [Theory]
    [InlineData("MeasurementSummary", "int32 SampleCount = 1;")]
    [InlineData("MeasurementTotals", "uint64 SampleTotal = 1;")]
    void should_emit_presence_for_a_nullable_scalar_in_a_map_value(string valueType, string field)
    {
        _schemas["optionalscalarssecond"].ShouldContain($"optional {field}");
        _schemas["optionalscalarsfirst"].ShouldNotContain($"message {valueType}");
    }

    [Theory]
    [InlineData("optionalscalarsfirst", "int32 Count = 2;", "uint64 RecordId = 7;")]
    [InlineData("optionalscalarssecond", "uint64 RecordId = 7;", "int32 Count = 2;")]
    void should_only_emit_presence_for_the_nullable_field_in_that_package(string package, string nullableField, string nonNullableField)
    {
        _schemas[package].ShouldContain($"optional {nullableField}");
        _schemas[package].ShouldNotContain($"optional {nonNullableField}");
    }
}
