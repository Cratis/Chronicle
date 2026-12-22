// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Reflection;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Identities;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;

using InMemoryEventSequenceStorage = Cratis.Chronicle.Storage.InMemory.EventSequences.EventSequenceStorage;

namespace Cratis.Chronicle.Projections.Engine.for_KeyResolvers.given;

/// <summary>
/// A projection shaped like a production activity read model: a root created by one event, with a children collection
/// whose every element is created by one of many event types and identified by a composite key built from the event
/// context (its stream and its position), so that every occurrence gets its own entry.
/// </summary>
public class an_issue_activity_shaped_projection : Specification
{
    protected static readonly EventType _registered = new("issue-registered", 1);
    protected static readonly EventType _classified = new("issue-classified", 1);
    protected static readonly EventType _labeled = new("issue-labeled", 1);
    protected static readonly EventType _flagged = new("content-flagged", 1);

    protected InMemoryEventSequenceStorage _inner;
    protected IEventSequenceStorage _storage;
    protected ConcurrentDictionary<string, int> _storageCalls;
    protected ISink _sink;
    protected ConcurrentBag<ulong> _rangeWidths;
    protected ConcurrentBag<string> _headSources;
    protected CapturingLogger _logger;
    protected KeyResolvers _resolvers;
    protected IProjection _root;
    protected IProjection _steps;
    protected KeyResolver _resolveFromEventSource;
    protected KeyResolver _resolveFromIssueProperty;

    protected IEnumerable<EventType> StepTypes => [_registered, _classified, _labeled, _flagged];

    void Establish()
    {
        _inner = new InMemoryEventSequenceStorage("activity", EventStoreNamespaceName.Default, EventSequenceId.Log, Substitute.For<IIdentityStorage>());
        _storageCalls = new();
        _rangeWidths = [];
        _headSources = [];
        _storage = CountingStorage.Create(_inner, _storageCalls, _rangeWidths, _headSources);
        _sink = Substitute.For<ISink>();
        _logger = new();
        _resolvers = new KeyResolvers(_logger);

        _root = Substitute.For<IProjection>().ReleasingEventsAsStored();
        _root.Path.Returns(new ProjectionPath("Activity"));
        _root.HasParent.Returns(false);
        _root.EventTypes.Returns([_registered]);
        _root.OwnEventTypes.Returns([_registered]);
        _root.IdentifiedByProperty.Returns(PropertyPath.NotSet);
        _root.ChildrenPropertyPath.Returns(PropertyPath.NotSet);
        _root.GetKeyResolverFor(_registered).Returns(_resolvers.FromEventSourceId);

        _steps = Substitute.For<IProjection>().ReleasingEventsAsStored();
        _steps.Path.Returns(new ProjectionPath("Activity.Steps"));
        _steps.HasParent.Returns(true);
        _steps.Parent.Returns(_root);
        _steps.ChildrenPropertyPath.Returns((PropertyPath)"steps");
        _steps.IdentifiedByProperty.Returns((PropertyPath)"id");
        _steps.EventTypes.Returns(StepTypes);
        _steps.OwnEventTypes.Returns(StepTypes);

        var stepKey = _resolvers.Composite(new Dictionary<PropertyPath, ValueProvider<AppendedEvent>>
        {
            [(PropertyPath)"id.source"] = EventValueProviders.EventSourceId,
            [(PropertyPath)"id.sequence"] = @event => @event.Context.SequenceNumber.Value
        });
        _resolveFromEventSource = _resolvers.FromParentHierarchy(_steps, stepKey, _resolvers.FromEventSourceId, "id");
        _resolveFromIssueProperty = _resolvers.FromParentHierarchy(_steps, stepKey, _resolvers.FromEventValueProvider(EventValueProviders.EventContent("issue")), "id");
        foreach (var type in StepTypes.Where(type => type != _registered))
        {
            _steps.GetKeyResolverFor(type).Returns(type == _flagged ? _resolveFromIssueProperty : _resolveFromEventSource);
        }

        _steps.GetKeyResolverFor(_registered).Returns(_resolveFromEventSource);
    }

    protected async Task Append(EventSequenceNumber number, EventType type, EventSourceId source, object content)
    {
        var result = await _inner.AppendMany(
        [
            new EventToAppendToStorage(number, EventSourceType.Default, source, EventStreamType.All, EventStreamId.Default, type, CorrelationId.New(), [], [], [], DateTimeOffset.UnixEpoch, content.AsExpandoObject(), EventHash.NotSet)
        ]);
        result.TryGetResult(out _).ShouldBeTrue();
    }

    protected int StorageCallsSince(Dictionary<string, int> before) => _storageCalls.Sum(_ => _.Value - before.GetValueOrDefault(_.Key));

    protected Dictionary<string, int> Snapshot() => new(_storageCalls);

    protected class CapturingLogger : ILogger<KeyResolvers>
    {
        public ConcurrentBag<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }

    protected class CountingStorage : DispatchProxy
    {
        IEventSequenceStorage _target = null!;
        ConcurrentDictionary<string, int> _calls = null!;
        ConcurrentBag<ulong> _rangeWidths = null!;
        ConcurrentBag<string> _headSources = null!;

        public static IEventSequenceStorage Create(IEventSequenceStorage target, ConcurrentDictionary<string, int> calls, ConcurrentBag<ulong> rangeWidths, ConcurrentBag<string> headSources)
        {
            var proxy = Create<IEventSequenceStorage, CountingStorage>();
            var counting = (CountingStorage)(object)proxy;
            counting._target = target;
            counting._calls = calls;
            counting._rangeWidths = rangeWidths;
            counting._headSources = headSources;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            _calls.AddOrUpdate(targetMethod!.Name, 1, (_, count) => count + 1);
            if (targetMethod.Name == nameof(IEventSequenceStorage.GetRange) && args is [EventSequenceNumber start, EventSequenceNumber end, ..])
            {
                _rangeWidths.Add(end.Value - start.Value);
            }

            if (targetMethod.Name == nameof(IEventSequenceStorage.GetHeadSequenceNumber) && args is [_, EventSourceId source])
            {
                _headSources.Add(source.Value);
            }

            try
            {
                return targetMethod.Invoke(_target, args);
            }
            catch (TargetInvocationException ex) when (ex.InnerException is not null)
            {
                throw ex.InnerException;
            }
        }
    }
}
