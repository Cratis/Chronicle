// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.ReadModels.for_ReadModelDefinitions.when_comparing;

public class and_only_the_external_service_target_changes : Specification
{
    static readonly ExternalServiceSinkConfiguration _target = new("crm", "save", "remove", "read");

    static ReadModelDefinition DefinitionFor(ExternalServiceSinkConfiguration target) => new(
        "model",
        "container",
        "Model",
        ReadModelOwner.None,
        ReadModelSource.Unknown,
        ReadModelObserverType.NotSet,
        ReadModelObserverIdentifier.Unspecified,
        new SinkDefinition(SinkConfigurationId.None, WellKnownSinkTypes.ExternalService, ExternalService: target),
        new Dictionary<ReadModelGeneration, JsonSchema> { [(ReadModelGeneration)1] = JsonSchema.FromJson("{\"type\":\"object\"}") },
        []);

    static bool IsSameAsOriginal(ExternalServiceSinkConfiguration target) => ReadModelDefinitions.AreEqual(DefinitionFor(_target), DefinitionFor(target));

    [Fact] void should_consider_an_equal_target_unchanged() => IsSameAsOriginal(_target with { }).ShouldBeTrue();
    [Fact] void should_detect_another_service() => IsSameAsOriginal(_target with { Service = "erp" }).ShouldBeFalse();
    [Fact] void should_detect_another_upsert_operation() => IsSameAsOriginal(_target with { Upsert = "put" }).ShouldBeFalse();
    [Fact] void should_detect_another_remove_operation() => IsSameAsOriginal(_target with { Remove = null }).ShouldBeFalse();
    [Fact] void should_detect_another_read_operation() => IsSameAsOriginal(_target with { Read = null }).ShouldBeFalse();
    [Fact] void should_detect_another_replay_choice() => IsSameAsOriginal(_target with { Replay = ExternalServiceReplay.None }).ShouldBeFalse();
}
