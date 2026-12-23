// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Federation.given;

/// <summary>
/// A federation registry over an in-memory fake of the system event log.
/// </summary>
public class a_federation_registry : Specification
{
    protected FederationRegistry _registry;
    protected ChronicleOptions _options;
    protected IEventSequence _eventLog;
    protected List<(string Id, object Content)> _appended;
    protected List<AppendedEvent> _stored;
    protected Dictionary<ulong, object> _contents;
    protected string _pin;
    protected string _otherPin;
    protected Func<EventType, JsonObject, AppendResult?>? _pendingAppend;
    protected Func<object, AppendResult?>? _objectAppend;
    protected Func<Task>? _beforeScopedIdentityAppend;
    protected Func<Task>? _beforeDialAppend;
    IEventSequenceStorage _events;
    IEventSerializer _serializer;
    IGrainFactory _grainFactory;
    IStorage _storage;
    Func<AppendedEvent[], CancellationToken, IEventCursor>? _openRange;

    void Establish()
    {
        _pin = Pin(1);
        _otherPin = Pin(2);
        _appended = [];
        _stored = [];
        _contents = [];
        _options = new();
        _events = Substitute.For<IEventSequenceStorage>();
        _storage = Substitute.For<IStorage>();
        _storage.GetEventStore(EventStoreName.System).GetNamespace(EventStoreNamespaceName.Default).GetEventSequence(EventSequenceId.Log).Returns(_events);
        _grainFactory = Substitute.For<IGrainFactory>();
        _eventLog = Substitute.For<IEventSequence>();
        _grainFactory.GetGrain<IEventSequence>(Arg.Any<string>()).Returns(_eventLog);
        _serializer = Substitute.For<IEventSerializer>();
        _serializer.Deserialize(Arg.Any<AppendedEvent>()).Returns(call => _contents[call.Arg<AppendedEvent>().Context.SequenceNumber.Value]);
        _serializer.Serialize(Arg.Any<object>()).Returns(call => (JsonObject)JsonSerializer.SerializeToNode(call.Arg<object>())!);

        _eventLog.Append(
            Arg.Any<EventSourceId>(),
            Arg.Any<object>(),
            Arg.Any<CorrelationId?>(),
            Arg.Any<IEnumerable<Causation>?>(),
            Arg.Any<Identity?>(),
            Arg.Any<IEnumerable<Tag>?>(),
            Arg.Any<EventSourceType?>(),
            Arg.Any<EventStreamType?>(),
            Arg.Any<EventStreamId?>())
            .Returns(async call =>
            {
                var content = call.Arg<object>();
                if (content is FederationDialConfigured && _beforeDialAppend is { } beforeAppend)
                {
                    await beforeAppend();
                }

                return _objectAppend?.Invoke(content) ?? Store(call.Arg<EventSourceId>(), content);
            });

        _eventLog.Append(
            Arg.Any<EventSourceType>(),
            Arg.Any<EventSourceId>(),
            Arg.Any<EventStreamType>(),
            Arg.Any<EventStreamId>(),
            Arg.Any<EventType>(),
            Arg.Any<JsonObject>(),
            Arg.Any<CorrelationId>(),
            Arg.Any<IEnumerable<Causation>>(),
            Arg.Any<Identity>(),
            Arg.Any<IEnumerable<Tag>>(),
            Arg.Any<ConcurrencyScope>(),
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<Subject?>())
            .Returns(async call =>
            {
                var type = call.Arg<EventType>();
                var content = call.Arg<JsonObject>();
                var source = call.Arg<EventSourceId>();
                if (type.Id.Value == nameof(FederationIdentityInstalled))
                {
                    if (_beforeScopedIdentityAppend is not null)
                    {
                        await _beforeScopedIdentityAppend();
                    }

                    return AppendScoped(source, content.Deserialize<FederationIdentityInstalled>()!, call.Arg<ConcurrencyScope>());
                }

                var clrType = type.Id.Value switch
                {
                    nameof(FederationPendingKeyStaged) => typeof(FederationPendingKeyStaged),
                    nameof(FederationPendingKeyCleared) => typeof(FederationPendingKeyCleared),
                    nameof(FederationDialConfigured) => typeof(FederationDialConfigured),
                    nameof(FederationPeerBound) => typeof(FederationPeerBound),
                    nameof(FederationPeerUnbound) => typeof(FederationPeerUnbound),
                    nameof(FederationGrantSet) => typeof(FederationGrantSet),
                    nameof(FederationLinkRevoked) => typeof(FederationLinkRevoked),
                    _ => throw new InvalidOperationException($"Unexpected event type {type.Id}")
                };
                if (clrType == typeof(FederationDialConfigured) && _beforeDialAppend is { } beforeAppend)
                {
                    await beforeAppend();
                }

                var deserialized = content.Deserialize(clrType)!;
                return deserialized is FederationPendingKeyStaged or FederationPendingKeyCleared
                    ? _pendingAppend?.Invoke(type, content) ?? Store(source, deserialized)
                    : AppendScoped(source, deserialized, call.Arg<ConcurrencyScope>());
            });

        _events.GetTailSequenceNumber(Arg.Any<IEnumerable<EventType>>(), Arg.Any<EventSourceId>(), Arg.Any<EventSourceType>(), Arg.Any<EventStreamId>(), Arg.Any<EventStreamType>())
            .Returns(call => Task.FromResult(Matching(call.ArgAt<IEnumerable<EventType>>(0)).LastOrDefault()?.Context.SequenceNumber ?? EventSequenceNumber.Unavailable));
        _events.GetRange(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>(), Arg.Any<EventSourceId>(), Arg.Any<IEnumerable<EventType>>(), Arg.Any<IEnumerable<Tag>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var events = Matching(call.ArgAt<IEnumerable<EventType>>(3))
                    .Where(_ => _.Context.SequenceNumber >= call.ArgAt<EventSequenceNumber>(0) && _.Context.SequenceNumber <= call.ArgAt<EventSequenceNumber>(1)).ToArray();
                return Task.FromResult(_openRange?.Invoke(events, call.ArgAt<CancellationToken>(5)) ?? Cursor(events));
            });

        _registry = CreateRegistry();
    }

    protected static string Pin(byte seed) => new CertificatePin(SHA256.HashData([seed])).ToString();

    protected FederationRegistry CreateRegistry(TimeProvider? timeProvider = null) =>
        new(_storage, _grainFactory, _serializer, Options.Create(_options), NullLogger<FederationRegistry>.Instance, timeProvider);

    protected FederationCertificateRegistry CreateCertificateRegistry(ILogger<FederationCertificateRegistry>? logger = null, TimeProvider? timeProvider = null) =>
        new(_storage, _grainFactory, _serializer, logger ?? NullLogger<FederationCertificateRegistry>.Instance, timeProvider);

    protected async Task<Exception?> TimeOutAfterFirstBatch(Func<Task> read, TimerClock clock)
    {
        var ended = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _openRange = (events, cancellationToken) =>
        {
            var first = events[0];
            _openRange = (remaining, _) => remaining.Contains(first)
                ? throw new InvalidOperationException("The retry reread an event already delivered in the first batch.")
                : Cursor(remaining);
            var cursor = Substitute.For<IEventCursor>();
            cursor.Current.Returns([first]);
            cursor.MoveNext().Returns(Task.FromResult(true), EndOnCancellation(cancellationToken));
            return cursor;
        };

        var reading = Catch.Exception(read);
        await clock.WaitForPendingTimer();
        clock.Advance(FederationConsumerTiming.LocalReadTimeout);
        var exception = await reading.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        await ended.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        return exception;

        async Task<bool> EndOnCancellation(CancellationToken cancellationToken)
        {
            // Match an event cursor that returns end-of-stream, rather than throwing, when it is cancelled.
            using var registration = cancellationToken.Register(() => ended.TrySetResult(false));
            return await ended.Task;
        }
    }

    protected FederationBindingState Binding(string id = "orders", string endpoint = "https://peer.example.com:35100") =>
        new(id, "orders-service", endpoint, _pin, "client-cert", "orders", "Default", "local-orders", "Default", FederationOrigin.Runtime);

    protected FederationGrantState Grant(string id = "link-1", bool allPublic = true, IReadOnlyList<string>? eventTypes = null, IReadOnlyList<string>? namespaces = null) =>
        new(id, _otherPin, "orders", namespaces ?? ["Default"], allPublic, eventTypes ?? [], false, FederationOrigin.Runtime);

    protected void Seed(string id, object content) => Store(id, content, false);

    AppendResult AppendScoped(EventSourceId source, object content, ConcurrencyScope scope)
    {
        var tail = Matching(scope.EventTypes).LastOrDefault(_ => !scope.EventSourceId || _.Context.EventSourceId == source);
        return scope.ShouldBeValidated && tail is not null && (scope.ExpectsNoMatchingEvent || tail.Context.SequenceNumber > scope.SequenceNumber)
            ? AppendResult.Failed(CorrelationId.New(), new ConcurrencyViolation(source, scope.SequenceNumber, tail.Context.SequenceNumber))
            : Store(source, content);
    }

    AppendResult Store(EventSourceId id, object content, bool recordAppend = true)
    {
        var sequenceNumber = (EventSequenceNumber)(ulong)_stored.Count;
        var context = EventContext.From(
            EventStoreName.System,
            EventStoreNamespaceName.Default,
            content.GetType().GetEventType(),
            EventSourceType.Default,
            id,
            EventStreamType.All,
            EventStreamId.Default,
            sequenceNumber,
            CorrelationId.New());
        var stored = new AppendedEvent(context, new());
        _stored.Add(stored);
        _contents[sequenceNumber.Value] = content;
        if (recordAppend)
        {
            _appended.Add((id.Value, content));
        }

        return AppendResult.Success(CorrelationId.New(), sequenceNumber);
    }

    AppendedEvent[] Matching(IEnumerable<EventType>? types) =>
        [.. _stored.Where(_ => types?.Contains(_.Context.EventType) != false)];

    static IEventCursor Cursor(AppendedEvent[] events)
    {
        var cursor = Substitute.For<IEventCursor>();
        cursor.Current.Returns(events);
        cursor.MoveNext().Returns(Task.FromResult(true), Task.FromResult(false));
        return cursor;
    }
}
