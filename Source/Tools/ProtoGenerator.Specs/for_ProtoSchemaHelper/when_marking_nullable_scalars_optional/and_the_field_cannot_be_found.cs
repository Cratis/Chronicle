// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Tools.ProtoGenerator.for_ProtoSchemaHelper.when_marking_nullable_scalars_optional.stand_ins;

namespace Cratis.Chronicle.Tools.ProtoGenerator.for_ProtoSchemaHelper.when_marking_nullable_scalars_optional;

public class and_the_field_cannot_be_found : Specification
{
    const string Schema = """
        syntax = "proto3";

        message TypeWithNullableScalars {
           uint64 MutationEpoch = 9;
           int32 Count = 2;
           State State = 3;
        }

        message SomethingElse {
           uint64 MutationEpoch = 8;
        }
        """;

    Exception _exception;

    void Because() => _exception = Catch.Exception(() => ProtoSchemaHelper.MarkNullableScalarsOptional(Schema, [typeof(TypeWithNullableScalars)]));

    [Fact] void should_refuse_to_lose_presence_silently() => _exception.ShouldBeOfExactType<InvalidOperationException>();
}
