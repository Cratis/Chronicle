// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.InMemory.ReadModels.for_ReadModelDefinitionsStorage;

public class when_finding_a_read_model_that_is_absent : Specification
{
    ReadModelDefinition? _result;

    async Task Because() => _result = await new ReadModelDefinitionsStorage().FindOrDefault("missing");

    [Fact] void should_return_null() => _result.ShouldBeNull();
}
