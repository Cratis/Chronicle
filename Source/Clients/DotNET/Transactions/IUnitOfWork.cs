// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Auditing;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;
using Cratis.Chronicle.Occurrences;
using Cratis.Chronicle.ReadModels;

namespace Cratis.Chronicle.Transactions;

/// <summary>
/// Represents a unit of work.
/// </summary>
public interface IUnitOfWork : IDisposable
{
    /// <summary>
    /// Gets the value indicating whether the unit of work is completed.
    /// </summary>
    /// <remarks>
    /// Unit of work being completed is semantically equal to it being disposed.
    /// </remarks>
    bool IsCompleted { get; }

    /// <summary>
    /// Gets the <see cref="CorrelationId"/> for the <see cref="IUnitOfWork"/>.
    /// </summary>
    CorrelationId CorrelationId { get; }

    /// <summary>
    /// Gets a value indicating whether the <see cref="IUnitOfWork"/> was successful.
    /// </summary>
    bool IsSuccess { get; }

    /// <summary>
    /// Gets a value indicating whether the last commit was refused temporarily, so the same work may succeed when retried.
    /// Never true when the commit had constraint or concurrency violations.
    /// </summary>
    bool IsRetryable => false;

    /// <summary>
    /// Gets the delay Chronicle suggests before retrying a temporarily refused commit, if any; null unless <see cref="IsRetryable"/> is true.
    /// </summary>
    TimeSpan? RetryAfter => null;

    /// <summary>
    /// Gets the winning receipt after a successful receipted commit.
    /// </summary>
    EffectReceiptResult? EffectReceipt => null;

    /// <summary>
    /// Gets a value indicating whether a decision read has ever been successfully enrolled in this unit of work.
    /// </summary>
    /// <remarks>
    /// Once true, the value remains true after commit, rollback, or disposal. Custom implementations that do not
    /// override this property report false by default.
    /// </remarks>
    bool HasEnrolledDecisionReads => false;

    /// <summary>
    /// Gets whether this unit permanently uses enforced read protection and a strict lifecycle.
    /// </summary>
    bool IsEnforcingReadProtection => false;

    /// <summary>
    /// Enrolls one effect key in this unit's atomic commit. Re-enrolling the same key replaces its response until completion begins.
    /// </summary>
    /// <param name="key">The occurrence effect key.</param>
    /// <param name="response">Optional plaintext JSON response without personal data.</param>
    /// <exception cref="EffectReceiptsNotSupported">Atomic receipt support is absent or unknown.</exception>
    /// <exception cref="EffectReceiptResponseTooLarge">The response exceeds 64 KiB of UTF-8 JSON.</exception>
    /// <exception cref="UnitOfWorkEffectReceiptAlreadySet">Another key is already enrolled.</exception>
    void UseEffectReceipt(EffectKey key, JsonNode? response = null) => throw new EffectReceiptsNotSupported();

    /// <summary>
    /// Refuses immediate appends in this asynchronous flow without changing read admission.
    /// The first caller owns completion only if no completion owner or enforced read protection already exists.
    /// Otherwise the frame is refusal-only and completion stays with the existing owner.
    /// Later acquisitions cannot complete the unit or end refusal.
    /// </summary>
    /// <returns>The refusal lifetime, or a borrowed frame for a nested acquisition. Commit through the existing owner when present.</returns>
    /// <exception cref="UnitOfWorkImmediateAppendRefusalNotSupported">The implementation cannot enforce append admission.</exception>
    /// <exception cref="ImmediateAppendRefusalRequiresOwner">Another unit owns the active refusal.</exception>
    ImmediateAppendRefusal RefuseImmediateAppends() => throw new UnitOfWorkImmediateAppendRefusalNotSupported(GetType());

    /// <summary>
    /// Begins invocation read protection before any event or read dependency is enrolled.
    /// Only the first caller receives the owning lifetime; subsequent leases cannot end enforcement.
    /// </summary>
    /// <returns>The invocation frame, disposed by the owning command pipeline in a finally block.</returns>
    /// <exception cref="UnitOfWorkReadProtectionNotSupported">The implementation cannot enforce read protection.</exception>
    ReadProtectionFrame EnforceReadProtection() => throw new UnitOfWorkReadProtectionNotSupported(GetType());

    /// <summary>
    /// Allows explicit reads without permitting immediate appends or removing existing dependencies.
    /// </summary>
    /// <param name="allowance">Advisory reads or reads contributed before exposure.</param>
    /// <param name="reason">The explicit reason for the region.</param>
    /// <returns>The flow-local read region.</returns>
    /// <exception cref="UnitOfWorkReadProtectionNotSupported">The implementation cannot support allowances.</exception>
    IDisposable AllowReads(ReadAllowance allowance, string reason) => throw new UnitOfWorkReadProtectionNotSupported(GetType());

    /// <summary>
    /// Suspends the read regions this asynchronous flow inherited, without ending read protection.
    /// </summary>
    /// <remarks>
    /// A read region flows with the asynchronous context, so a region opened by an outer invocation also covers a
    /// nested invocation it runs. A host that runs nested invocations under the same read protection suspends the
    /// inherited regions at the start of the nested one: reads are then refused as if no region were open, while
    /// regions opened inside the suspension apply as usual. Disposing the returned scope restores the inherited
    /// regions. Suspensions nest.
    /// </remarks>
    /// <returns>The suspension, disposed by the host when the nested invocation ends.</returns>
    /// <exception cref="UnitOfWorkReadProtectionNotSupported">The implementation cannot support read regions.</exception>
    IDisposable SuspendReadRegions() => throw new UnitOfWorkReadProtectionNotSupported(GetType());

    /// <summary>
    /// Atomically validates target, staged overlap and distinct contributions before enrolling a read.
    /// </summary>
    /// <param name="contribution">The stream or aggregate dependency.</param>
    /// <exception cref="UnitOfWorkReadProtectionNotSupported">The implementation cannot enroll contributions.</exception>
    void EnrolContributedRead(ContributedRead contribution) => throw new UnitOfWorkReadProtectionNotSupported(GetType());

    /// <summary>
    /// Gets the append conditions captured by the trusted commit.
    /// </summary>
    /// <returns>The immutable append-condition descriptions.</returns>
    IReadOnlyList<AppendCondition> GetAppendConditions() => [];

    /// <summary>
    /// Add an event that has occurred to the <see cref="IUnitOfWork"/>.
    /// </summary>
    /// <param name="eventSequenceId">The <see cref="EventSequenceId"/> for the event.</param>
    /// <param name="eventSourceId">The <see cref="EventSourceId"/> for the event.</param>
    /// <param name="event">The event that has occurred.</param>
    /// <param name="causation">The <see cref="Causation"/> for the event.</param>
    /// <param name="eventStreamType">Optional <see cref="EventStreamType"/> for the event, will default to the All stream if not set.</param>
    /// <param name="eventStreamId">Optional <see cref="EventStreamId"/> for the event, will default to Default is not set.</param>
    /// <param name="eventSourceType">Optional <see cref="EventSourceType"/> for the event, will default to Default is not set.</param>
    /// <param name="concurrencyScope">Optional <see cref="ConcurrencyScope"/> for the event, will default to NotSet if not set.</param>
    /// <param name="tags">Optional dynamic tags to associate with the event.</param>
    /// <param name="occurred">Optional timestamp for when the event occurred.</param>
    /// <param name="subject">Optional subject identifying what the event is about.</param>
    void AddEvent(
        EventSequenceId eventSequenceId,
        EventSourceId eventSourceId,
        object @event,
        Causation causation,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        EventSourceType? eventSourceType = default,
        ConcurrencyScope? concurrencyScope = default,
        IEnumerable<string>? tags = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default);

    /// <summary>
    /// Adds an ordered batch of events and independently labeled concurrency scopes to the <see cref="IUnitOfWork"/>.
    /// </summary>
    /// <param name="eventSequenceId">The <see cref="EventSequenceId"/> for the events.</param>
    /// <param name="events">The events to add, in commit order.</param>
    /// <param name="concurrencyScopes">The concurrency scopes to validate with the batch.</param>
    /// <remarks>
    /// Both inputs are materialized before this method returns. Single-event enrollments and the events of each
    /// call to this method are committed in the order they were enrolled, across event sources, in one append operation.
    /// A concurrency-scope key can be an independent label when its scope does not narrow by event-source ID.
    /// For event-target labels, a missing or <see cref="ConcurrencyScope.NotSet"/> scope retains the configured strategy.
    /// An independent non-target label must use a concrete exact scope or <see cref="ConcurrencyScope.None"/>.
    /// </remarks>
    /// <exception cref="ConcurrencyScopeLabelMustBeSpecified">Thrown when an event target or scope label is unspecified, blank, or whitespace.</exception>
    /// <exception cref="ConcurrencyScopeEventSourceIdDoesNotMatchLabel">Thrown when a scope narrows by an event source different from its label.</exception>
    /// <exception cref="DuplicateConcurrencyScopeForEventSourceId">Thrown when more than one scope has the same label in one enrollment.</exception>
    /// <exception cref="ConflictingConcurrencyScopesForLabel">Thrown when a label already has a different explicit scope in this unit of work.</exception>
    /// <exception cref="IndependentConcurrencyScopeMustBeExplicit">Thrown when an independent non-target label does not have a concrete exact scope or <see cref="ConcurrencyScope.None"/>.</exception>
    /// <exception cref="UnitOfWorkCannotSpanEventSequences">Thrown when this unit of work is already bound to another event sequence.</exception>
    /// <exception cref="UnitOfWorkBatchEnrollmentNotSupported">Thrown when an alternate unit-of-work implementation does not support ordered batch enrollment.</exception>
    void AddEvents(
        EventSequenceId eventSequenceId,
        IEnumerable<EventForEventSourceId> events,
        IEnumerable<KeyValuePair<EventSourceId, ConcurrencyScope>> concurrencyScopes) =>
        throw new UnitOfWorkBatchEnrollmentNotSupported(GetType());

    /// <summary>
    /// Enrolls events to append when they are due. They are committed with the events of the unit of work in one
    /// transaction, so the events and the schedules exist together or not at all.
    /// </summary>
    /// <param name="eventSequenceId">The event sequence.</param>
    /// <param name="schedules">The scheduled events. A pending schedule of the same key is replaced.</param>
    /// <exception cref="UnitOfWorkSchedulesNotSupported">Thrown when this unit of work cannot commit them with its events.</exception>
    void AddScheduledEvents(EventSequenceId eventSequenceId, IEnumerable<ScheduledEvent> schedules) =>
        throw new UnitOfWorkSchedulesNotSupported($"'{GetType().FullName}' does not support scheduled appends.");

    /// <summary>
    /// Enrolls an event with its scope origin. Alternate implementations retain their existing enrollment behavior.
    /// </summary>
    /// <param name="eventSequenceId">The event sequence.</param>
    /// <param name="eventSourceId">The event source.</param>
    /// <param name="event">The event.</param>
    /// <param name="causation">The causation.</param>
    /// <param name="options">The enrollment options.</param>
    /// <exception cref="ConcurrencyScopeOriginNotValidForEvents">The origin is reserved for reads.</exception>
    void AddEventWithOptions(EventSequenceId eventSequenceId, EventSourceId eventSourceId, object @event, Causation causation, EventEnrollmentOptions options)
    {
        ConcurrencyScopeOriginNotValidForEvents.ThrowIfNotValid(options.Origin);
        var namedTags = options.NamedTags?.ToArray() ?? [];
        if (namedTags.Length != 0)
        {
            AddEventWithNamedTags(eventSequenceId, eventSourceId, @event, namedTags, causation, options.EventStreamType, options.EventStreamId, options.EventSourceType, options.ConcurrencyScope, options.Tags, options.Occurred, options.Subject);
        }
        else
        {
            AddEvent(eventSequenceId, eventSourceId, @event, causation, options.EventStreamType, options.EventStreamId, options.EventSourceType, options.ConcurrencyScope, options.Tags, options.Occurred, options.Subject);
        }
    }

    /// <summary>
    /// Enrolls an ordered batch with the origin of its supplied scopes.
    /// </summary>
    /// <param name="eventSequenceId">The event sequence.</param>
    /// <param name="events">The ordered events.</param>
    /// <param name="concurrencyScopes">The supplied scopes.</param>
    /// <param name="origin">The scope contribution.</param>
    /// <exception cref="ConcurrencyScopeOriginNotValidForEvents">The origin is reserved for reads.</exception>
    void AddEvents(EventSequenceId eventSequenceId, IEnumerable<EventForEventSourceId> events, IEnumerable<KeyValuePair<EventSourceId, ConcurrencyScope>> concurrencyScopes, ConcurrencyScopeOrigin origin)
    {
        ConcurrencyScopeOriginNotValidForEvents.ThrowIfNotValid(origin);
        AddEvents(eventSequenceId, events, concurrencyScopes);
    }

    /// <summary>
    /// Attaches a contributor for the lifetime of an enrollment scope, such as one command invocation.
    /// </summary>
    /// <param name="contributor">The contributor to consult before enrollment.</param>
    /// <returns>A handle that removes only this registration on disposal.</returns>
    /// <exception cref="UnitOfWorkEnrollmentContributorsNotSupported">The implementation does not support contributors.</exception>
    /// <exception cref="UnitOfWorkMutatedDuringEnrollment">A contributor attempted to change registrations.</exception>
    IDisposable AddEnrollmentContributor(IUnitOfWorkEnrollmentContributor contributor) =>
        throw new UnitOfWorkEnrollmentContributorsNotSupported(GetType());

    /// <summary>Enroll a protected read as a commit dependency.</summary>
    /// <param name="read">The protected read.</param>
    /// <exception cref="UnitOfWorkDecisionReadsNotSupported">This implementation does not support decision reads.</exception>
    void AddDecisionRead(IDecisionRead read) => throw new UnitOfWorkDecisionReadsNotSupported(GetType());

    /// <summary>Gets the decision conflicts that refused the commit.</summary>
    /// <returns>Decision conflicts, if any, with the first conflicting event when the kernel reported it.</returns>
    IEnumerable<DecisionConflict> GetDecisionConflicts() => [];

    /// <summary>
    /// Add an event with structured named tags.
    /// </summary>
    /// <param name="eventSequenceId">The event sequence.</param>
    /// <param name="eventSourceId">The event source.</param>
    /// <param name="event">The event.</param>
    /// <param name="namedTags">Structured named tags.</param>
    /// <param name="causation">The causation.</param>
    /// <param name="eventStreamType">Optional stream type.</param>
    /// <param name="eventStreamId">Optional stream id.</param>
    /// <param name="eventSourceType">Optional source type.</param>
    /// <param name="concurrencyScope">Optional concurrency scope.</param>
    /// <param name="tags">Optional plain tags.</param>
    /// <param name="occurred">Optional occurred time.</param>
    /// <param name="subject">Optional subject.</param>
    /// <exception cref="UnitOfWorkNamedTagsNotSupported">The implementation cannot carry nonempty named tags.</exception>
    void AddEventWithNamedTags(
        EventSequenceId eventSequenceId,
        EventSourceId eventSourceId,
        object @event,
        IEnumerable<NamedTag> namedTags,
        Causation causation,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        EventSourceType? eventSourceType = default,
        ConcurrencyScope? concurrencyScope = default,
        IEnumerable<string>? tags = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default)
    {
        if (namedTags.Any())
        {
            throw new UnitOfWorkNamedTagsNotSupported(GetType());
        }

        AddEvent(eventSequenceId, eventSourceId, @event, causation, eventStreamType, eventStreamId, eventSourceType, concurrencyScope, tags, occurred, subject);
    }

    /// <summary>
    /// Get the events that have occurred in the <see cref="IUnitOfWork"/>.
    /// </summary>
    /// <returns>A collection of events.</returns>
    IEnumerable<object> GetEvents();

    /// <summary>
    /// Gets any constraint violations that occurred in the <see cref="IUnitOfWork"/>.
    /// </summary>
    /// <returns>A collection of <see cref="ConstraintViolation"/>.</returns>
    IEnumerable<ConstraintViolation> GetConstraintViolations();

    /// <summary>
    /// Gets any concurrency violations thar occurred in the <see cref="IUnitOfWork"/>.
    /// </summary>
    /// <returns>A collection of <see cref="ConcurrencyViolation"/>.</returns>
    IEnumerable<ConcurrencyViolation> GetConcurrencyViolations();

    /// <summary>
    /// Get any errors that have occurred while attempting to commit in the <see cref="IUnitOfWork"/>.
    /// </summary>
    /// <returns>A collection of <see cref="AppendError"/>.</returns>
    IEnumerable<AppendError> GetAppendErrors();

    /// <summary>
    /// Commit the <see cref="IUnitOfWork"/>.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    Task Commit();

    /// <summary>
    /// Rollback the <see cref="IUnitOfWork"/>.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    Task Rollback();

    /// <summary>
    /// Set callback to be called when completed.
    /// </summary>
    /// <param name="callback">The callback to call.</param>
    void OnCompleted(Action<IUnitOfWork> callback);

    /// <summary>
    /// Try to get the <see cref="EventSequenceNumber"/> of the last committed event.
    /// </summary>
    /// <param name="eventSequenceNumber">The outputted <see cref="EventSequenceNumber"/> of the last committed event.</param>
    /// <returns>True if events were committed, false if not.</returns>
    bool TryGetLastCommittedEventSequenceNumber([NotNullWhen(true)] out EventSequenceNumber? eventSequenceNumber);
}
