// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Captures.Engine;
using Cratis.Chronicle.Captures.Engine.DeclarationLanguage;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Captures;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Captures;
using Cratis.Chronicle.Storage.EventTypes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Orleans.TestKit;

namespace Cratis.Chronicle.Captures.for_Capturer.given;

public class a_capturer : Specification
{
    const string Declaration = """
        capture Items
          source api
            api ItemsApi
            poll 5m
          key id
          append ItemChanged
            when added
            status = $.status
          append ItemChanged
            when status
            status = $.status
        """;

    protected const string ItemKey = "item-1";

    protected Capture _capture;
    protected List<JsonObject> _sourceItems;
    protected Dictionary<CaptureId, CaptureObservation> _observations;
    protected List<(EventToAppend[] Events, IdempotencyKey?[] Keys)> _appends;
    protected IdempotentAppendManyResult _appendResult;
    protected EventTypeGeneration _latestEventTypeGeneration = EventTypeGeneration.First;
    protected Exception? _appendException;
    protected CaptureId _failSavingOnce;
    protected int _sourceReads;
    protected int _maximumSnapshotBytes = new CapturesOptions().MaximumSnapshotBytes;
    protected List<CaptureId> _observationWrites;
    protected List<Exception> _cycleErrors;

    Capturer _capturer;

    protected CaptureId PendingId => CapturePendingCycle.IdFor(_capture.Id);
    protected CaptureObservation Baseline => _observations.GetValueOrDefault(_capture.Id) ?? CaptureObservation.Empty(_capture.Id);

    async Task Establish()
    {
        EventStoreName eventStore = "some-store";
        _capture = new Capture(CaptureId.New(), "Items", Declaration, CaptureStatus.Started);
        _sourceItems = [];
        _observations = [];
        _observationWrites = [];
        _cycleErrors = [];
        _appends = [];
        _appendResult = SuccessfulAppend();
        _failSavingOnce = CaptureId.NotSet;

        var storage = Substitute.For<IStorage>();
        var eventStoreStorage = Substitute.For<IEventStoreStorage>();
        var captures = Substitute.For<ICapturesStorage>();
        var eventTypes = Substitute.For<IEventTypesStorage>();
        storage.GetEventStore(eventStore).Returns(eventStoreStorage);
        eventStoreStorage.Captures.Returns(captures);
        eventStoreStorage.EventTypes.Returns(eventTypes);
        captures.GetObservation(Arg.Any<CaptureId>()).Returns(call =>
            _observations.GetValueOrDefault(call.Arg<CaptureId>()) ?? CaptureObservation.Empty(call.Arg<CaptureId>()));
        captures.SaveObservation(Arg.Any<CaptureObservation>()).Returns(call =>
        {
            var observation = call.Arg<CaptureObservation>();
            _observationWrites.Add(observation.Id);
            if (observation.Id == _failSavingOnce)
            {
                _failSavingOnce = CaptureId.NotSet;
                return Task.FromException(new IOException("Observation write failed"));
            }

            _observations[observation.Id] = observation;
            return Task.CompletedTask;
        });

        EventTypeId eventTypeId = "ItemChanged";
        eventTypes.HasFor(eventTypeId).Returns(true);
        eventTypes.GetFor(eventTypeId).Returns(_ => new EventTypeSchema(new(eventTypeId, _latestEventTypeGeneration), EventTypeOwner.Client, EventTypeSource.Code, new JsonSchema()));

        var reader = Substitute.For<ICaptureSourceReader>();
        reader.Type.Returns(SourceType.Api);
        reader.Read(eventStore, Arg.Any<SourceDefinition>()).Returns(_ =>
        {
            _sourceReads++;
            return _sourceItems;
        });

        var eventSequence = Substitute.For<IEventSequence>();
        eventSequence.AppendManyWithIdempotencyKeys(
            Arg.Any<IEnumerable<EventToAppend>>(),
            Arg.Any<IReadOnlyList<IdempotencyKey?>>(),
            Arg.Any<CorrelationId>(),
            Arg.Any<IEnumerable<Causation>>(),
            Arg.Any<Identity>(),
            Arg.Any<ConcurrencyScopes>()).Returns(call =>
        {
            _appends.Add((call.Arg<IEnumerable<EventToAppend>>().ToArray(), call.Arg<IReadOnlyList<IdempotencyKey?>>().ToArray()));
            return _appendException is { } exception
                ? Task.FromException<IdempotentAppendManyResult>(exception)
                : Task.FromResult(_appendResult);
        });

        var options = Substitute.For<IOptions<ChronicleOptions>>();
        options.Value.Returns(_ => new ChronicleOptions { Captures = new() { MaximumSnapshotBytes = _maximumSnapshotBytes } });
        var logger = Substitute.For<ILogger<Capturer>>();
        logger.IsEnabled(LogLevel.Error).Returns(true);
        logger.When(value => value.Log(LogLevel.Error, Arg.Any<EventId>(), Arg.Any<LoggerMessageState>(), Arg.Any<Exception>(), Arg.Any<Func<LoggerMessageState, Exception?, string>>()))
            .Do(call => _cycleErrors.Add(call.Arg<Exception>()));

        var silo = new TestKitSilo();
        silo.AddService(storage);
        silo.AddService(options);
        silo.AddService<ILanguageService>(new LanguageService(NullLogger<LanguageService>.Instance));
        silo.AddService<IInstancesOf<ICaptureSourceReader>>(new KnownInstancesOf<ICaptureSourceReader>(reader));
        silo.AddService<ICaptureChangeDetector>(new CaptureChangeDetector());
        silo.AddService<IWhenClauseEvaluator>(new WhenClauseEvaluator());
        silo.AddService<ICaptureContentMapper>(new CaptureContentMapper());
        silo.AddService(logger);
        silo.AddProbe<IEventSequence>(_ => eventSequence);
        _capturer = await silo.CreateGrainAsync<Capturer>(_capture.Id.Value, eventStore.Value);
    }

    protected static JsonObject Item(string status) => new() { ["id"] = ItemKey, ["status"] = status };

    protected static string ObservedStatus(CaptureObservation observation) =>
        JsonNode.Parse(observation.Items.Single().Content)!["status"]!.GetValue<string>();

    protected static IdempotentAppendManyResult SuccessfulAppend(AppendOutcome outcome = AppendOutcome.Committed) =>
        new(AppendManyResult.Success(CorrelationId.New(), [EventSequenceNumber.First])) { Outcomes = [outcome] };

    protected void SeedBaseline(string status) =>
        _observations[_capture.Id] = new CaptureObservation(_capture.Id, [new CaptureObservedItem(ItemKey, Item(status).ToJsonString())]);

    protected Task Start() => _capturer.Start(_capture);

    protected Task Stop() => _capturer.Stop();

    protected Task Poll() => _capturer.ReceiveReminder("capture-cycle", default);
}
