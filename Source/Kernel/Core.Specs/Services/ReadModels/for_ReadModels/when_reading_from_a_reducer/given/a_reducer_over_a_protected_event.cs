// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Compliance.GDPR;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.ReadModels;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Services.ReadModels.for_ReadModels.when_reading_from_a_reducer.given;

/// <summary>
/// An on-demand reducer read over an encrypted event, with the release chain wired for real. The reducer copies the
/// event into its state, repeats the name in an unprotected property and fills a protected property from other data.
/// </summary>
public class a_reducer_over_a_protected_event : for_ReadModels.given.all_dependencies
{
    protected const string Subject = "person-1";
    protected const string Source = "source-1";
    protected string _plainTextShapedAsCipherText;
    protected string? _erasedSubject;
    protected bool _keyStoreIsDown;
    protected bool _keyStoreGoesDownAfterReducing;
    protected IEncryptionKeyStorage _keys;
    protected List<AppendedEvent> _received = [];
    protected string? _result;

    protected JsonElement Result => JsonSerializer.Deserialize<JsonElement>(_result!);

    void Establish()
    {
        var schema = JsonSchema.FromJson(
            """
            {"type":"object","properties":{
                "name":{"type":"string","compliance":[{"metadataType":"PII","details":""}]},
                "age":{"type":"integer","format":"int32","compliance":[{"metadataType":"PII","details":""}]},
                "alias":{"type":"string","compliance":[{"metadataType":"PII","details":""}]},
                "copy":{"type":"string"}
            }}
            """);

        var encryption = new Encryption();
        var key = new EncryptionKeyAtRevision(encryption.GenerateKey(), EncryptionKeyRevision.Initial);
        _plainTextShapedAsCipherText = Convert.ToBase64String(encryption.Encrypt(Encoding.UTF8.GetBytes("other"), encryption.GenerateKey(), EncryptionKeyRevision.Initial));

        _keys = Substitute.For<IEncryptionKeyStorage>();
        _keys.TryGetLatestFor(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>()).Returns(key);
        _keys.TryGetAtRevisionFor(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>(), Arg.Any<EncryptionKeyRevision>()).Returns(key);
        _keys.GetErasureForRelease(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>())
            .Returns(call =>
            {
                if (_keyStoreIsDown)
                {
                    return Task.FromException<EncryptionKeyErasure?>(new IOException("unreachable"));
                }

                var erased = call.ArgAt<EncryptionKeyIdentifier>(2).Value == _erasedSubject;
                return Task.FromResult(erased ? new EncryptionKeyErasure(1, [], false) : null);
            });

        var manager = new JsonSchemaMetadataManager(
            new KnownInstancesOf<IJsonSchemaMetadataValueHandler>(
                new PIICompliancePropertyValueHandler(new ManagedEncryptionKeyProvisioner(_keys, encryption), _keys, encryption, NullLogger<PIICompliancePropertyValueHandler>.Instance)),
            NullLogger<JsonSchemaMetadataManager>.Instance);
        var converter = new ExpandoObjectConverter(new TypeFormats());
        _expandoObjectConverter = converter;
        _complianceHelper = new ReadModelsCompliance(manager, converter);
        _eventCompliance = new EventCompliance(manager, converter, new OwnGenerationSchemaCache());
        _service = CreateService(Substitute.For<IReadModelSinkProvenance>());

        _readModelDefinition = _readModelDefinition with
        {
            ObserverType = Concepts.ReadModels.ReadModelObserverType.Reducer,
            ObserverIdentifier = "my-reducer",
            Schemas = new Dictionary<Concepts.ReadModels.ReadModelGeneration, JsonSchema> { { (Concepts.ReadModels.ReadModelGeneration)1, schema } }
        };
        _readModel.GetDefinition().Returns(_readModelDefinition);
        var definitions = Substitute.For<IReadModelDefinitionsStorage>();
        _eventStoreStorage.ReadModels.Returns(definitions);
        definitions.Get(_readModelDefinition.Identifier).Returns(_readModelDefinition);

        var eventType = new EventType("my-event", 1);
        var eventTypes = Substitute.For<IEventTypesStorage>();
        eventTypes.GetDefinition(eventType.Id).Returns(new EventTypeDefinition(eventType.Id, EventTypeOwner.Client, false, [new(1, schema)], []));
        eventTypes.GetFor(Arg.Any<IEnumerable<EventType>>())
            .Returns(Task.FromResult<IEnumerable<EventTypeSchema>>([new(eventType, EventTypeOwner.Client, EventTypeSource.Code, schema)]));
        _eventStoreStorage.EventTypes.Returns(eventTypes);

        var observer = Substitute.For<IObserver>();
        _grainFactory.GetGrain<IObserver>(Arg.Any<string>()).Returns(observer);
        observer.GetSubscription().Returns(new ObserverSubscription(
            "my-reducer",
            new ObserverKey("my-reducer", "test-store", "test-namespace", "event-log"),
            [eventType],
            typeof(IReducerObserverSubscriber),
            SiloAddress.Zero,
            new ConnectedClient { ConnectionId = "connection-id" }));
        observer.GetEventTypes().Returns([eventType]);

        JsonNode Encrypt(JsonNode value) => ProtectedValueCodec.Encrypt(encryption, key.Key, value, key.Revision, new("test-store", "test-namespace", Subject));
        var stored = new JsonObject { ["name"] = Encrypt(JsonValue.Create("Ada")), ["age"] = Encrypt(JsonValue.Create(42)) };
        var content = new ExpandoObject();
        foreach (var (property, value) in stored)
        {
            ((IDictionary<string, object?>)content)[property] = value!.ToString();
        }

        var context = EventContext.From("test-store", "test-namespace", eventType, EventSourceType.Default, Source, EventStreamType.All, EventStreamId.Default, 1UL, CorrelationId.New(), subject: Subject);
        var appended = new AppendedEvent(context, content)
        {
            OriginalContent = stored.ToJsonString(),
            GenerationalContent = new Dictionary<int, string> { [1] = stored.ToJsonString() }
        };

        var cursor = Substitute.For<IEventCursor>();
        cursor.MoveNext().Returns(true, false);
        cursor.Current.Returns([appended]);
        var eventSequence = Substitute.For<IEventSequenceStorage>();
        eventSequence.GetFromSequenceNumber(EventSequenceNumber.First, Arg.Any<EventSourceId>(), eventTypes: Arg.Any<IEnumerable<EventType>>())
            .Returns(cursor);
        _namespaceStorage.GetEventSequence("event-log").Returns(eventSequence);

        _reducerMediator
            .When(_ => _.OnNext("my-reducer", "connection-id", "test-store", "test-namespace", Arg.Any<ReduceOperation>(), Arg.Any<TaskCompletionSource<ReducerSubscriberResult>>()))
            .Do(call =>
            {
                _received.AddRange(call.Arg<ReduceOperation>().Events);
                var released = (IDictionary<string, object?>)_received[0].Content;
                var state = new ExpandoObject();
                var properties = (IDictionary<string, object?>)state;
                foreach (var (property, value) in released)
                {
                    properties[property] = value;
                }

                properties["copy"] = released["name"];
                properties["alias"] = _plainTextShapedAsCipherText;
                _keyStoreIsDown = _keyStoreGoesDownAfterReducing;
                call.Arg<TaskCompletionSource<ReducerSubscriberResult>>().SetResult(new(ObserverSubscriberResult.Ok(1), state));
            });
    }

    protected async Task Read(bool byKey)
    {
        if (byKey)
        {
            _result = (await _service.GetInstanceByKey(new()
            {
                EventStore = "test-store",
                Namespace = "test-namespace",
                ReadModelIdentifier = _readModelDefinition.Identifier,
                EventSequenceId = "event-log",
                ReadModelKey = Source
            })).ReadModel;
            return;
        }

        _result = (await _service.GetAllInstances(new()
        {
            EventStore = "test-store",
            Namespace = "test-namespace",
            ReadModelIdentifier = _readModelDefinition.Identifier,
            EventSequenceId = "event-log",
            EventCount = ulong.MaxValue
        })).Instances.Single();
    }

    protected bool KeyWasCreated() => _keys.ReceivedCalls().Any(call =>
        string.Equals(call.GetMethodInfo().Name, nameof(IEncryptionKeyStorage.SaveFor), StringComparison.Ordinal) ||
        string.Equals(call.GetMethodInfo().Name, nameof(IEncryptionKeyStorage.GetOrAddFor), StringComparison.Ordinal) ||
        string.Equals(call.GetMethodInfo().Name, nameof(IEncryptionKeyStorage.GetOrAddWithRevisionFor), StringComparison.Ordinal));
}
