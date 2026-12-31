// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine;

/// <summary>
/// Represents the context of an event when being handled by a <see cref="IProjection"/>.
/// </summary>
/// <param name="Key"><see cref="Key"/> for the context.</param>
/// <param name="Event">The <see cref="AppendedEvent"/> that occurred.</param>
/// <param name="Changeset">The <see cref="IChangeset{Event, ExpandoObject}"/> to build on.</param>
/// <param name="OperationType"><see cref="ProjectionOperationType"/>.</param>
/// <param name="NeedsInitialState">Whether the projection needs initial state.</param>
/// <param name="JoinKey">Optional key to use when applying direct joins.</param>
public record ProjectionEventContext(
    Key Key,
    AppendedEvent Event,
    IChangeset<AppendedEvent, ExpandoObject> Changeset,
    ProjectionOperationType OperationType,
    bool NeedsInitialState,
    object? JoinKey = null)
{
    readonly List<ProjectionFuture> _deferredFutures = [];
    readonly List<FailedPartition> _failedPartitions = [];
    readonly List<PendingFutureSave> _pendingFutureSaves = [];
    readonly Dictionary<KeyResolver, KeyResolverResult> _resolvedKeys = [];
    List<Key>? _affectedParentKeys;
    bool _isKeyUnresolvable;
    bool _hasNoEveryEventKeyValue;

    /// <summary>
    /// Gets the outcome of matching a root join event against existing read models.
    /// </summary>
    public JoinMatch JoinMatch { get; init; }

    /// <summary>
    /// Gets or sets a value indicating whether the read model instance did not exist before this event
    /// and is therefore being created for the first time.
    /// </summary>
    public bool IsNewInstance { get; set; }

    /// <summary>
    /// Gets or sets the read model document as the protection step handed it to the sink: protected values encrypted
    /// (or emptied for an erased subject) and the subject lineage attached.
    /// </summary>
    /// <remarks>
    /// Notification-only. Change notifications publish this document so Watch releases it exactly once, instead of
    /// releasing the plaintext <see cref="IChangeset{TSource, TTarget}.CurrentState"/> a second time. It is never fed
    /// back into the changeset: the plaintext current state stays the starting point for the next event. Null when
    /// the read model declares no protected values or the protection step did not run for this event.
    /// </remarks>
    public ExpandoObject? ProtectedState { get; set; }

    /// <summary>
    /// Gets the generation policy used to distinguish deferred clause identities.
    /// </summary>
    public Concepts.Observation.EventGenerationDelivery GenerationDelivery { get; init; }

    /// <summary>
    /// Gets whether the event is one the event source already held when its variant instance is created, handled
    /// again to restore the instance's children.
    /// </summary>
    public bool RestoresChildren { get; init; }

    /// <summary>
    /// Gets the sequence number joined events are resolved before, when it is not the one of the event being handled.
    /// </summary>
    /// <remarks>
    /// An event handled again to restore children is older than the event that creates the instance. What it joins
    /// has to be what is known when the instance is created, not what was known when the event was appended.
    /// </remarks>
    public EventSequenceNumber? JoinsResolvedBefore { get; init; }

    /// <summary>
    /// Gets the collection of deferred futures that need to be stored.
    /// </summary>
    public IEnumerable<ProjectionFuture> DeferredFutures => _deferredFutures;

    /// <summary>
    /// Gets whether this event has been deferred (has futures that couldn't be resolved).
    /// </summary>
    public bool IsDeferred => _deferredFutures.Count > 0;

    /// <summary>
    /// Gets whether the root key could not be resolved after all strategies were exhausted.
    /// The event is silently skipped for this projection when true.
    /// </summary>
    public bool IsUnresolvable => _isKeyUnresolvable;

    /// <summary>
    /// Gets the collection of failed partitions from bulk operations.
    /// </summary>
    public IEnumerable<FailedPartition> FailedPartitions => _failedPartitions;

    /// <summary>
    /// Gets the collection of pending future saves that must be applied after the main changeset save.
    /// </summary>
    public IEnumerable<PendingFutureSave> PendingFutureSaves => _pendingFutureSaves;

    /// <summary>
    /// Gets the keys of the parents that held a child this event removed from every parent. Recorded only while the projection is watched.
    /// </summary>
    public IReadOnlyList<Key> AffectedParentKeys => _affectedParentKeys ?? (IReadOnlyList<Key>)[];

    /// <summary>
    /// Gets the <see cref="EventType"/> of the <see cref="Event"/>.
    /// </summary>
    public EventType EventType => Event.Context.EventType;

    /// <summary>
    /// Gets the <see cref="EventSequenceNumber"/> of the <see cref="Event"/>.
    /// </summary>
    public EventSequenceNumber EventSequenceNumber => Event.Context.SequenceNumber;

    /// <summary>
    /// Whether the operation type is a join.
    /// </summary>
    public bool IsJoin => OperationType.HasFlag(ProjectionOperationType.Join);

    /// <summary>
    /// Whether the operation type is a remove.
    /// </summary>
    public bool IsRemove => OperationType.HasFlag(ProjectionOperationType.Remove);

    /// <summary>
    /// Whether the operation type affects children.
    /// </summary>
    public bool ChildrenAffected => OperationType.HasFlag(ProjectionOperationType.ChildrenAffected);

    /// <summary>
    /// Whether the event only updates an existing, initialized read model instance.
    /// </summary>
    public bool IsUpdateOnly => OperationType.HasFlag(ProjectionOperationType.UpdateOnly);

    /// <summary>
    /// Whether the event creates the read model instance for its key when there is none yet, whether or not it changes any property.
    /// </summary>
    /// <remarks>
    /// A join only enriches an instance that already exists, and an event for a child collection only reaches the root
    /// through its children. An update-only handler also cannot create an instance. For a handler that can create, an event without
    /// properties - or one whose values all match the initial state - still brings its read model into existence.
    /// </remarks>
    public bool CreatesInstance => !IsJoin && !ChildrenAffected && !IsUpdateOnly;

    /// <summary>
    /// Gets whether the root key is unresolvable because the event has no value for the key declared for every event.
    /// </summary>
    internal bool HasNoEveryEventKeyValue => _hasNoEveryEventKeyValue;

    /// <summary>
    /// Gets the ancestor mappings to evaluate on the roots matched by a child join.
    /// </summary>
    internal List<ChildJoinMappings> ChildJoinMappings { get; } = [];

    /// <summary>
    /// Gets whether a deferred child event is being replayed under the root that resolved it.
    /// </summary>
    internal bool IsResolvingFuture { get; init; }

    /// <summary>Gets the position captured for the retry step that delivered this event.</summary>
    internal EventSequenceNumber? RetryPosition { get; init; }

    /// <summary>Gets the stored position that refused this event, if any.</summary>
    internal EventSequenceNumber? RefusedBy { get; init; }

    /// <summary>
    /// Gets whether parking should treat this retry as replayed without changing the event used by the projection.
    /// </summary>
    internal bool IsReplayRetry { get; init; }

    /// <summary>
    /// Gets the dispatch that gives the event to the subscriptions of a projection.
    /// </summary>
    internal ProjectionDispatch Dispatch { get; } = new();

    /// <summary>
    /// Gets whether the event's original changeset contains writes beyond its keyed parent work.
    /// </summary>
    internal bool HasMainChanges => Changeset.HasChanges &&
        (ChildJoinMappings.Count == 0 || Changeset.Changes.Any(change => change is not Joined joined || joined.Changes.Any()));

    /// <summary>
    /// Gets whether any pending future saves must be applied.
    /// </summary>
    internal bool HasPendingFutureSaves => _pendingFutureSaves.Count > 0;

    /// <summary>
    /// Gets a value indicating whether the sink reported the write as superseded by the stored watermark.
    /// </summary>
    internal bool IsSuperseded { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the root key is unresolvable because its date or time value is unusable.
    /// </summary>
    internal bool IsTemporalKeyUnusable { get; private set; }

    /// <summary>
    /// Creates a new empty <see cref="ProjectionEventContext"/> with the given <see cref="IObjectComparer"/> and
    /// <see cref="AppendedEvent"/>.
    /// </summary>
    /// <param name="comparer">The <see cref="IObjectComparer"/>.</param>
    /// <param name="event">The <see cref="AppendedEvent"/>.</param>
    /// <returns>The <see cref="ProjectionEventContext"/>.</returns>
    public static ProjectionEventContext Empty(IObjectComparer comparer, AppendedEvent @event) => new(
        Key.Undefined,
        @event,
        new Changeset<AppendedEvent, ExpandoObject>(comparer, @event, new ExpandoObject()),
        ProjectionOperationType.None,
        false);

    /// <summary>
    /// Adds a deferred future to the context.
    /// </summary>
    /// <param name="future">The <see cref="ProjectionFuture"/> to add.</param>
    public void AddDeferredFuture(ProjectionFuture future) => TryAddDeferredFuture(future);

    /// <summary>
    /// Marks the root key as permanently unresolvable. Subsequent pipeline steps skip all processing.
    /// </summary>
    public void MarkKeyUnresolvable() => _isKeyUnresolvable = true;

    /// <summary>
    /// Tries to get the <see cref="KeyResolverResult"/> already resolved by a <see cref="KeyResolver"/> within this context.
    /// </summary>
    /// <param name="resolver">The <see cref="KeyResolver"/> that produced the result.</param>
    /// <param name="result">The memoized <see cref="KeyResolverResult"/> when present.</param>
    /// <returns>True when a memoized result exists; otherwise false.</returns>
    /// <remarks>
    /// A context represents a single event, so the memo is scoped to that event and shared across the
    /// <c language="csharp">with</c>-copies produced as the pipeline descends the projection hierarchy. The key is the
    /// <see cref="KeyResolver"/> instance: a parent projection reuses the exact resolver delegates of its
    /// descendants, so <see cref="Pipelines.Steps.HandleEvent"/> reuses the result already produced by
    /// <see cref="Pipelines.Steps.ResolveKey"/> instead of resolving the same key a second time.
    /// </remarks>
    public bool TryGetResolvedKey(KeyResolver resolver, [NotNullWhen(true)] out KeyResolverResult? result) =>
        _resolvedKeys.TryGetValue(resolver, out result);

    /// <summary>
    /// Memoizes the <see cref="KeyResolverResult"/> produced by a <see cref="KeyResolver"/> for reuse within this context.
    /// </summary>
    /// <param name="resolver">The <see cref="KeyResolver"/> that produced the result.</param>
    /// <param name="result">The <see cref="KeyResolverResult"/> to memoize.</param>
    public void MemoizeResolvedKey(KeyResolver resolver, KeyResolverResult result) =>
        _resolvedKeys[resolver] = result;

    /// <summary>
    /// Adds a failed partition to the context.
    /// </summary>
    /// <param name="failedPartition">The <see cref="FailedPartition"/> to add.</param>
    public void AddFailedPartition(FailedPartition failedPartition) => _failedPartitions.Add(failedPartition);

    /// <summary>
    /// Records parents that held a child this event removed from every parent.
    /// </summary>
    /// <param name="keys">The keys of the affected parents.</param>
    public void AddAffectedParentKeys(IEnumerable<Key> keys)
    {
        _affectedParentKeys ??= [];
        foreach (var key in keys)
        {
            if (!_affectedParentKeys.Contains(key))
            {
                _affectedParentKeys.Add(key);
            }
        }
    }

    /// <summary>
    /// Adds a pending future save that will be applied after the main changeset is saved.
    /// </summary>
    /// <param name="key">The key to use when applying the changeset.</param>
    /// <param name="changeset">The changeset containing the resolved future's changes.</param>
    public void AddPendingFutureSave(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset) =>
        _pendingFutureSaves.Add(new PendingFutureSave(key, changeset));

    /// <summary>
    /// Adds a pending save whose persisted future must remain until its write succeeds.
    /// </summary>
    /// <param name="key">The key to use when applying the changeset.</param>
    /// <param name="changeset">The changeset containing the resolved future's changes.</param>
    /// <param name="futureId">The identity of the persisted future.</param>
    public void AddPendingFutureSave(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, ProjectionFutureId futureId) =>
        _pendingFutureSaves.Add(new PendingFutureSave(key, changeset) { FutureId = futureId });

    /// <summary>
    /// Queues the future if this event and generation have not already been queued in the context.
    /// </summary>
    /// <param name="future">The future to queue.</param>
    /// <returns>Whether the future was added.</returns>
    internal bool TryAddDeferredFuture(ProjectionFuture future)
    {
        // One physical event can reach clauses pinned to different generations. Retain both futures.
        if (_deferredFutures.Exists(f => f.Event.Context.SequenceNumber == future.Event.Context.SequenceNumber &&
            (GenerationDelivery != Concepts.Observation.EventGenerationDelivery.Pinned || f.Event.Context.EventType == future.Event.Context.EventType)))
        {
            return false;
        }

        _deferredFutures.Add(future);
        return true;
    }

    /// <summary>
    /// Marks the root key as unresolvable because the event has no value for the key declared for every event.
    /// </summary>
    internal void MarkEveryEventKeyHasNoValue()
    {
        _isKeyUnresolvable = true;
        _hasNoEveryEventKeyValue = true;
    }

    /// <summary>
    /// Marks the root key as unresolvable because its date or time value is unusable.
    /// </summary>
    internal void MarkTemporalKeyUnusable()
    {
        MarkKeyUnresolvable();
        IsTemporalKeyUnusable = true;
    }

    /// <summary>
    /// Marks that the sink reported the write as superseded by the stored watermark.
    /// </summary>
    internal void MarkSuperseded() => IsSuperseded = true;
}
