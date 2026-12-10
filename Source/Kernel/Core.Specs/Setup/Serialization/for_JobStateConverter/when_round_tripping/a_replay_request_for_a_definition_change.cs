// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;
using Microsoft.Extensions.DependencyInjection;
using Orleans.Serialization;

namespace Cratis.Chronicle.Setup.Serialization.for_JobStateConverter.when_round_tripping;

public class a_replay_request_for_a_definition_change : given.a_converter_for_job_states
{
    ReplayObserverRequest _fromJson;
    ReplayObserverRequest _throughOrleans;
    ReplayObserverRequest _persistedBeforeDefinitionChanges;

    void Establish() =>
        _jobTypes.GetRequestClrTypeFor(new JobType(nameof(ReplayObserverRequest)))
            .Returns(Result.Success<Type, IJobTypes.GetRequestClrTypeForError>(typeof(ReplayObserverRequest)));

    void Because()
    {
        var services = new ServiceCollection();
        services.AddSerializer(builder => builder.AddJsonSerializer(JsonSerializedTypes.Includes, _options));
        using var provider = services.BuildServiceProvider();
        var serializer = provider.GetRequiredService<Serializer>();

        var state = new JobState
        {
            Id = JobId.New(),
            Type = new JobType(nameof(ReplayObserverRequest)),
            Status = JobStatus.Running,
            Request = new ReplayObserverRequest(_observerKey, ObserverType.Projection, []) { DefinitionChangeId = "the-change" }
        };
        var stored = JsonSerializer.Serialize(state, _options);
        var restored = JsonSerializer.Deserialize<JobState>(stored, _options)!;
        _fromJson = (ReplayObserverRequest)restored.Request;
        _throughOrleans = (ReplayObserverRequest)serializer.Deserialize<JobState>(serializer.SerializeToArray(restored)).Request;

        var withoutChange = JsonNode.Parse(stored)!.AsObject();
        withoutChange["request"]!.AsObject().Remove("definitionChangeId");
        _persistedBeforeDefinitionChanges = (ReplayObserverRequest)JsonSerializer.Deserialize<JobState>(withoutChange.ToJsonString(), _options)!.Request;
    }

    [Fact] void should_restore_the_definition_change_from_json() => _fromJson.DefinitionChangeId.ShouldEqual("the-change");
    [Fact] void should_preserve_the_definition_change_through_orleans() => _throughOrleans.DefinitionChangeId.ShouldEqual("the-change");
    [Fact] void should_restore_a_request_persisted_without_one_as_not_for_a_definition_change() => _persistedBeforeDefinitionChanges.DefinitionChangeId.ShouldBeNull();
}
