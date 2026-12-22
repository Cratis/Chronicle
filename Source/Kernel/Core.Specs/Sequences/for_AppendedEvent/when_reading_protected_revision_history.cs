// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Arc.Queries;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Compliance.GDPR;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;
using Microsoft.Extensions.Logging.Abstractions;
using StoredEventType = Cratis.Chronicle.Concepts.Events.EventType;

namespace Cratis.Chronicle.Sequences.for_AppendedEvent;

public abstract class when_reading_protected_revision_history : Specification
{
    protected static readonly EventStoreName _store = "history-store";
    protected static readonly EventStoreNamespaceName _namespace = "history-namespace";
    static readonly StoredEventType _type = new("contact", 1);
    static readonly EventSourceId _source = "contact-source";
    readonly Subject _subject = new(Guid.NewGuid().ToString("N"));
    readonly DateTimeOffset _now = DateTimeOffset.UtcNow;
    readonly ExpandoObjectConverter _converter = new(new TypeFormats());
    IEventSequenceStorage _sequence;
    IStorage _storage;
    IEncryptionKeyStorage _keys;
    IQueryContextManager _queryContext;
    IEventCompliance _compliance;
    JsonSchemaMetadataManager _manager;
    EventTypeSchema _schema;

    async Task Establish()
    {
        var contentSchema = await JsonSchema.FromJsonAsync("""{"type":"object","properties":{"name":{"type":"string","compliance":[{"metadataType":"PII","details":""}]},"reference":{"type":"string"}}}""");
        _schema = new EventTypeSchema(_type, EventTypeOwner.Client, EventTypeSource.Code, contentSchema);
        var eventTypes = Substitute.For<IEventTypesStorage>();
        eventTypes.GetFor(_type.Id, Arg.Any<EventTypeGeneration?>()).Returns(_schema);
        eventTypes.GetFor(Arg.Any<IEnumerable<StoredEventType>>()).Returns([_schema]);
        eventTypes.GetDefinition(_type.Id).Returns(new EventTypeDefinition(_type.Id, EventTypeOwner.Client, false, [new(_type.Generation, contentSchema)], []));
        (_sequence, _keys) = await CreateStorage(eventTypes);
        var encryption = new Encryption();
        _manager = new(new KnownInstancesOf<IJsonSchemaMetadataValueHandler>(new PIICompliancePropertyValueHandler(new ManagedEncryptionKeyProvisioner(_keys, encryption), _keys, encryption)), NullLogger<JsonSchemaMetadataManager>.Instance);
        _compliance = new EventCompliance(_manager, _converter, new OwnGenerationSchemaCache());
        _storage = Substitute.For<IStorage>();
        var store = Substitute.For<IEventStoreStorage>();
        var tenant = Substitute.For<IEventStoreNamespaceStorage>();
        _storage.GetEventStore(_store).Returns(store);
        store.GetNamespace(_namespace).Returns(tenant);
        store.EventTypes.Returns(eventTypes);
        tenant.GetEventSequence(EventSequenceId.Log).Returns(_sequence);
        _queryContext = Substitute.For<IQueryContextManager>();
        _queryContext.Current.Returns(new QueryContext("history", CorrelationId.New(), Paging.NotPaged, Sorting.None, new QueryArguments()));

        var original = await Protect("original");
        var append = await _sequence.AppendMany([new(0, EventSourceType.Default, _source, EventStreamType.All, EventStreamId.Default, _type, CorrelationId.NotSet, [], [IdentityId.NotSet], [], _now, original, new EventHash("original-hash"), _subject)]);
        append.IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData("query")]
    [InlineData("appended events")]
    [InlineData("event details")]
    [InlineData("event details with erased paths")]
    public async Task should_hide_all_history_after_erasure(string read)
    {
        await ReviseTwice();
        var before = await Read(read);
        before.Context.Hash.ShouldNotEqual(EventHash.NotSet);
        before.HistoryWithheld.ShouldBeFalse();
        NameIn(before.OriginalContent).ShouldEqual("original");
        before.Revisions.Select(revision => NameIn(revision.Content)).ShouldEqual<IEnumerable<string>>(["first revision", "second revision"]);
        await Erase();

        var after = await Read(read);
        NameIn(after.Content).ShouldEqual(string.Empty);
        JsonNode.Parse(after.Content)!["reference"]!.GetValue<string>().ShouldEqual("public");
        ShouldHaveNoHistory(after);
        after.Context.Hash.ShouldEqual(EventHash.NotSet);
        await ShouldHaveNoReleasedGenerationHashes();
        if (read == "event details with erased paths")
        {
            after.ErasedProperties.ShouldEqual<IEnumerable<string>>(["name"]);
        }
        else
        {
            after.ErasedProperties.ShouldBeEmpty();
        }
    }

    [Fact]
    public async Task should_hide_history_when_only_an_older_version_contains_erased_values()
    {
        await ReviseTwice();
        var publicContent = _converter.ToExpandoObject(new JsonObject { ["reference"] = "public" }, _schema.Schema);
        await _sequence.Revise(0, _type, CorrelationId.NotSet, [], [IdentityId.NotSet], _now, publicContent, new EventHash("public"));
        await Erase();

        var after = await Read("event details with erased paths");
        JsonNode.Parse(after.Content)!["reference"]!.GetValue<string>().ShouldEqual("public");
        after.ErasedProperties.ShouldBeEmpty();
        ShouldHaveNoHistory(after);
        after.Context.Hash.ShouldEqual(EventHash.NotSet);
        await ShouldHaveNoReleasedGenerationHashes();
    }

    [Fact]
    public async Task should_hide_hashes_of_an_erased_event_that_was_never_revised()
    {
        (await Read("query")).Context.Hash.ShouldNotEqual(EventHash.NotSet);
        await Erase();

        var after = await Read("query");
        after.Context.Hash.ShouldEqual(EventHash.NotSet);
        after.HistoryWithheld.ShouldBeFalse();
        NameIn(after.Content).ShouldEqual(string.Empty);
        await ShouldHaveNoReleasedGenerationHashes();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_hide_all_history_after_redaction(bool bySource)
    {
        await ReviseTwice();
        if (bySource)
        {
            await _sequence.Redact(_source, "redacted", null, CorrelationId.NotSet, [], [IdentityId.NotSet], _now);
        }
        else
        {
            await _sequence.Redact(0, "redacted", CorrelationId.NotSet, [], [IdentityId.NotSet], _now);
        }

        foreach (var read in new[] { "query", "appended events", "event details" })
        {
            var redacted = await Read(read);
            redacted.Context.EventType.Id.ShouldEqual(GlobalEventTypes.Redaction.Value);
            ShouldHaveNoHistory(redacted);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_deliver_history_to_clients_only_until_erasure(bool erased)
    {
        await ReviseTwice();
        if (erased)
        {
            await Erase();
        }

        using var window = await _sequence.GetWindow(0, 0, 1, descending: false);
        (await window.MoveNext()).ShouldBeTrue();
        var delivered = (await _compliance.ReleaseForDelivery(window.Current.ToArray(), new Dictionary<StoredEventType, EventTypeSchema> { [_type] = _schema })).Single();

        delivered.HistoryWithheld.ShouldEqual(erased);
        delivered.Revisions.Count().ShouldEqual(erased ? 0 : 2);
        delivered.GenerationalContent.Count.ShouldEqual(erased ? 0 : 1);
        string.IsNullOrEmpty(delivered.OriginalContent).ShouldEqual(erased);
    }

    protected abstract Task<(IEventSequenceStorage Sequence, IEncryptionKeyStorage Keys)> CreateStorage(IEventTypesStorage eventTypes);

    async Task ReviseTwice()
    {
        foreach (var name in new[] { "first revision", "second revision" })
        {
            await _sequence.Revise(0, _type, CorrelationId.NotSet, [], [IdentityId.NotSet], _now, await Protect(name), new EventHash(name));
        }
    }

    async Task ShouldHaveNoReleasedGenerationHashes()
    {
        using var window = await _sequence.GetWindow(0, 0, 1, descending: false);
        (await window.MoveNext()).ShouldBeTrue();
        var stored = window.Current.Single();
        stored.GenerationalHashes.ShouldNotBeEmpty();
        var released = (await _compliance.ReleaseForPublicRead([stored], new Dictionary<StoredEventType, EventTypeSchema> { [_type] = _schema })).Single();
        released.GenerationalHashes.ShouldBeEmpty();
    }

    async Task Erase()
    {
        await _keys.RecordErasureFor(_store, _namespace, _subject.Value);
        await _keys.DeleteFor(_store, _namespace, _subject.Value);
    }

    async Task<ExpandoObject> Protect(string name) => _converter.ToExpandoObject(await _manager.Apply(_store, _namespace, _schema.Schema, _subject.Value, new JsonObject { ["name"] = name, ["reference"] = "public" }), _schema.Schema);

    async Task<AppendedEvent> Read(string read) => (await (read switch
    {
        "query" => AppendedEvent.QueryEvents(_storage, _compliance, JsonSerializerOptions.Default, _queryContext, _store, _namespace, EventSequenceId.Log),
        "appended events" => AppendedEvent.AppendedEvents(_storage, _compliance, JsonSerializerOptions.Default, _queryContext, _store, _namespace, EventSequenceId.Log),
        "event details with erased paths" => AppendedEvent.FromSequenceNumberWithErasedProperties(_storage, _compliance, JsonSerializerOptions.Default, Substitute.For<ILargeReadWarnings>(), _store, _namespace, EventSequenceId.Log, 0),
        _ => AppendedEvent.FromSequenceNumber(_storage, _compliance, JsonSerializerOptions.Default, Substitute.For<ILargeReadWarnings>(), _store, _namespace, EventSequenceId.Log, 0)
    })).Single();

    static string NameIn(string content) => JsonNode.Parse(content)!["name"]!.GetValue<string>();

    static void ShouldHaveNoHistory(AppendedEvent @event)
    {
        @event.OriginalContent.ShouldEqual(string.Empty);
        @event.Revisions.ShouldBeEmpty();
        @event.GenerationalContent.ShouldBeEmpty();
        @event.RevisedGeneration.ShouldBeNull();
        @event.HistoryWithheld.ShouldBeTrue();
    }
}
