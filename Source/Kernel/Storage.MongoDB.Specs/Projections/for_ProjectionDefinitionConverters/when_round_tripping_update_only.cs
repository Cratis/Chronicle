// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.MongoDB.Projections.Definitions;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using KernelFrom = Cratis.Chronicle.Concepts.Projections.Definitions.FromDefinition;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionDefinitionConverters;

public class when_round_tripping_update_only : Specification
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_read_the_flag_and_default_to_false_when_absent(bool includeFlag)
    {
        var definition = new KernelFrom(new Dictionary<PropertyPath, string>(), PropertyExpression.NotSet, null) { UpdateOnly = true };
        var document = definition.ToMongoDB().ToBsonDocument();
        if (!includeFlag)
        {
            document.Remove("updateOnly");
        }

        BsonSerializer.Deserialize<FromDefinition>(document).ToKernel().UpdateOnly.ShouldEqual(includeFlag);
    }

    [Fact] void should_use_the_existing_extra_elements_convention() => BsonClassMap.LookupClassMap(typeof(FromDefinition)).IgnoreExtraElements.ShouldBeTrue();
}
