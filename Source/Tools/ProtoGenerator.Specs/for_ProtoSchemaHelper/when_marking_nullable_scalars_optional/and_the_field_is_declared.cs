// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Tools.ProtoGenerator.for_ProtoSchemaHelper.when_marking_nullable_scalars_optional.stand_ins;

namespace Cratis.Chronicle.Tools.ProtoGenerator.for_ProtoSchemaHelper.when_marking_nullable_scalars_optional;

public class and_the_field_is_declared : Specification
{
    const string Schema = """
        syntax = "proto3";

        message SomethingElse {
           uint64 Unrelated = 8;
        }

        message TypeWithNullableScalars {
           uint64 MutationEpoch = 8;
           int32 Count = 2;
           State State = 3;
           .bcl.Guid Id = 4;
           string Name = 5;
           uint64 Tail = 6;
        }
        """;

    string _result;

    void Because() => _result = ProtoSchemaHelper.MarkNullableScalarsOptional(Schema, [typeof(TypeWithNullableScalars)]);

    [Theory]
    [InlineData("uint64 MutationEpoch = 8;")]
    [InlineData("int32 Count = 2;")]
    [InlineData("State State = 3;")]
    void should_mark_nullable_scalars_optional(string field) => _result.ShouldContain($"optional {field}");

    [Theory]
    [InlineData(".bcl.Guid Id = 4;")]
    [InlineData("string Name = 5;")]
    [InlineData("uint64 Tail = 6;")]
    [InlineData("uint64 Unrelated = 8;")]
    void should_leave_other_fields_unchanged(string field) => _result.ShouldContain($"\n   {field}");
}
