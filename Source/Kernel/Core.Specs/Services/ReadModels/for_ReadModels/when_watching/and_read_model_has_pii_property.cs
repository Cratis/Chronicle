// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Services.ReadModels.for_ReadModels.when_watching;

public class and_read_model_has_pii_property : given.all_dependencies
{
    IProjectionChangesetNotifier _notifier;
    IReadModelChangesetSubscriber _subscriber;
    TaskCompletionSource<ChangesetForwarder> _forwarderCaptured;
    string? _releasedSubject;
    string? _clientModel;

    void Establish()
    {
        // Snapshot the subject the observable path stamps before it hands the document to ReleaseJson —
        // the document is stamped, decrypted, then the marker is stripped from the same instance, so a
        // post-hoc matcher on the captured argument would no longer see it.
        _complianceHelper
            .ReleaseJson(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Any<JsonObject>(), Arg.Any<string?>(), Arg.Any<IReadOnlyDictionary<string, string>>())
            .Returns(callInfo =>
            {
                var released = callInfo.ArgAt<JsonObject>(3);
                _releasedSubject = callInfo.ArgAt<string?>(4);
                return Task.FromResult(released);
            });

        var property = new JsonSchemaProperty
        {
            Type = JsonObjectType.String,
            Format = "guid",
            ExtensionData = new Dictionary<string, object?>
            {
                { ComplianceJsonSchemaExtensions.ComplianceKey, new[] { new ComplianceSchemaMetadata("PII", string.Empty) } }
            }
        };

        _readModelDefinition = _readModelDefinition with
        {
            Schemas = new Dictionary<Concepts.ReadModels.ReadModelGeneration, JsonSchema>
            {
                {
                    (Concepts.ReadModels.ReadModelGeneration)1,
                    new JsonSchema { Properties = { ["name"] = property } }
                }
            }
        };
        _readModel.GetDefinition().Returns(Task.FromResult(_readModelDefinition));

        _forwarderCaptured = new();
        _notifier = Substitute.For<IProjectionChangesetNotifier>();
        _subscriber = Substitute.For<IReadModelChangesetSubscriber>();
        _grainFactory.GetGrain<IProjectionChangesetNotifier>(Arg.Any<string>()).Returns(_notifier);
        _grainFactory.GetGrain<IReadModelChangesetSubscriber>(Arg.Any<string>()).Returns(_subscriber);

        _changesetMediator.When(m => m.Subscribe(Arg.Any<Guid>(), Arg.Any<ChangesetForwarder>()))
            .Do(ci => _forwarderCaptured.SetResult(ci.Arg<ChangesetForwarder>()));

        _notifier.Subscribe(Arg.Any<IReadModelChangesetSubscriber>()).Returns(Task.CompletedTask);
        _notifier.Unsubscribe(Arg.Any<IReadModelChangesetSubscriber>()).Returns(Task.CompletedTask);
    }

    async Task Because()
    {
        _service.Watch(
            new WatchRequest { EventStore = "test-store", Namespace = "test-namespace", ReadModelIdentifier = "test-read-model" },
            default).Subscribe(change => _clientModel = change.ReadModel);

        var forwarder = await _forwarderCaptured.Task.WaitAsync(TimeSpan.FromSeconds(5));

        var model = new JsonObject
        {
            [WellKnownProperties.Subject] = "some-subject",
            ["name"] = string.Empty
        };

        await forwarder(
            "test-namespace",
            "key-1",
            model,
            new Concepts.ReadModels.ReadModelChangeContext(
                Concepts.ReadModels.ReadModelChangeType.Added,
                Concepts.Events.EventSequenceNumber.First,
                DateTimeOffset.UtcNow,
                CorrelationId.NotSet));
    }

    [Fact] void should_send_a_readable_erased_id() => Guid.Parse(JsonNode.Parse(_clientModel!)!["name"]!.GetValue<string>()).ShouldEqual(Guid.Empty);
    [Fact] void should_release_compliance_metadata() => _complianceHelper.Received(1).ReleaseJson(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<JsonSchema>(), Arg.Any<JsonObject>(), Arg.Any<string?>(), Arg.Any<IReadOnlyDictionary<string, string>>());
    [Fact] void should_release_using_the_document_subject() => _releasedSubject.ShouldEqual("some-subject");
}
