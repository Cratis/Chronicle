// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections.Definitions;

namespace Cratis.Chronicle.Projections.for_ProjectionDefinitionStorageProvider;

public class when_definitions_differ_only_by_lone_surrogates : given.a_skipping_provider
{
    async Task Because()
    {
        var incoming = _firstDefinition with { Tags = ["a\uD800b"] };
        _state.State.Returns(incoming);
        StoredIs(_firstDefinition with { Tags = ["a\uD801b"] });
        await Write();
    }

    [Fact] Task should_save_instead_of_skipping() => _eventStoreStorage.Projections.Received(1).Save(Arg.Any<ProjectionDefinition>());
}
