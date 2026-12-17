// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Projections.for_ProjectionDefinitionsStorage;

public class when_setting_the_version : given.a_populated_definition
{
    [Fact]
    async Task should_only_change_the_version_and_allow_an_idempotent_retry()
    {
        var definition = _definition with { GenerationDelivery = EventGenerationDelivery.Pinned };
        await _storage.Save(definition);

        (await _storage.TrySetVersion((ProjectionId)"missing", null, null)).ShouldBeFalse();
        (await _storage.TrySetVersion(definition.Identifier, null, "1.0.0")).ShouldBeTrue();
        (await _storage.TrySetVersion(definition.Identifier, null, "1.0.0")).ShouldBeTrue();
        (await _storage.TrySetVersion(definition.Identifier, null, "0.9.0")).ShouldBeFalse();

        var restored = await _storage.Get(definition.Identifier);
        restored.Version.ShouldEqual("1.0.0");
        restored.GenerationDelivery.ShouldEqual(EventGenerationDelivery.Pinned);
        restored.InitialModelState.ToJsonString().ShouldEqual(definition.InitialModelState.ToJsonString());
        restored.From.Keys.ShouldContainOnly(definition.From.Keys.ToArray());
        restored.Children.Keys.ShouldContainOnly(definition.Children.Keys.ToArray());
        restored.Tags.ShouldContainOnly(definition.Tags!.ToArray());
    }
}
