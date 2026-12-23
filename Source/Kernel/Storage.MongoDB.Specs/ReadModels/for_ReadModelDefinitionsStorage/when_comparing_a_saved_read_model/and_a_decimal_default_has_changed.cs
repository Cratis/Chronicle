// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Storage.MongoDB.ReadModels.for_ReadModelDefinitionsStorage.given;
using Cratis.Chronicle.Storage.MongoDB.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.ReadModels.for_ReadModelDefinitionsStorage.when_comparing_a_saved_read_model;

[Collection(MongoDBCollection.Name)]
public class and_a_decimal_default_has_changed(MongoDBFixture fixture) : a_saved_read_model_with_defaults(fixture)
{
    bool _result;

    void Because() => _result = ReadModelDefinitions.AreEqual(_stored, WithRate("0.2"));

    [Fact] void should_not_be_equal() => _result.ShouldBeFalse();
}
