// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.CodeAnalysis;

/// <summary>
/// Diagnostic IDs for Chronicle analyzers.
/// </summary>
public static class DiagnosticIds
{
    /// <summary>
    /// Declared concurrency omits the event source id and applies across sources.
    /// </summary>
    public const string ConcurrencyWithoutEventSourceId = "CHR0062";

    /// <summary>
    /// A definition-linked scope guards a different stream than a routed append.
    /// </summary>
    public const string RouteScopeStreamMismatch = "CHR0063";

    /// <summary>
    /// A read model's event stream declaration is invalid.
    /// </summary>
    public const string InvalidEventStreamReadModel = "CHR0064";

    /// <summary>
    /// A read model fold method will not be discovered because of its name or instance declaration.
    /// </summary>
    public const string SelfReducerMethodWillNotBeDiscovered = "CHR0065";

    /// <summary>
    /// A node or an edge in a graph has a property that is an object.
    /// </summary>
    public const string GraphElementPropertyMustBePrimitive = "CHR0066";

    /// <summary>
    /// A node does not have exactly one key, or an edge has more than one.
    /// </summary>
    public const string GraphElementKeyMustBeDeclaredOnce = "CHR0067";

    /// <summary>
    /// A type is both a node or an edge in a graph and a read model.
    /// </summary>
    public const string GraphElementCannotBeReadModel = "CHR0068";

    /// <summary>
    /// A passive read model names a sink, but a passive read model has no sink.
    /// </summary>
    public const string SinkCannotBeCombinedWithPassive = "CHR0069";

    /// <summary>
    /// An Observes attribute is on a method that does not take an EventBatch.
    /// </summary>
    public const string ObservesOnlyOnBatchMethods = "CHR0070";

    /// <summary>
    /// A batch method declares no Observes attribute.
    /// </summary>
    public const string BatchMethodMustObserveEventTypes = "CHR0071";

    /// <summary>
    /// An event type reaches more than one method of a reactor.
    /// </summary>
    public const string EventTypeMustReachOneMethod = "CHR0072";

    /// <summary>
    /// A per-event method takes a BatchContext.
    /// </summary>
    public const string BatchContextOnlyOnBatchMethods = "CHR0073";

    /// <summary>
    /// A reactor batch method returns something other than Task or void.
    /// </summary>
    public const string ReactorBatchMethodMustReturnTaskOrVoid = "CHR0074";

    /// <summary>
    /// A reducer has more than one batch method, or a batch method and per-event methods.
    /// </summary>
    public const string ReducerBatchMethodMustBeItsOnlyMethod = "CHR0075";

    /// <summary>
    /// A batch method has a signature Chronicle cannot call.
    /// </summary>
    public const string BatchMethodSignatureMustMatchAllowed = "CHR0076";

    /// <summary>
    /// A batch method matches on an event type it does not observe.
    /// </summary>
    public const string BatchMethodMatchesUnobservedEventType = "CHR0077";

    /// <summary>
    /// A graph view is anchored at a type that is not a node.
    /// </summary>
    public const string GraphViewRootMustBeNode = "CHR0078";

    /// <summary>
    /// A relation of a graph view follows a type that is not an edge.
    /// </summary>
    public const string GraphViewRelationMustFollowEdge = "CHR0079";

    /// <summary>
    /// A relation of a graph view leads to a type that is not a view.
    /// </summary>
    public const string GraphViewRelationTargetMustBeView = "CHR0080";

    /// <summary>
    /// A graph view is also a node or an edge.
    /// </summary>
    public const string GraphViewCannotBeNodeOrEdge = "CHR0081";

    /// <summary>
    /// Event type must have EventType attribute when appended to event sequence.
    /// </summary>
    public const string EventTypeMustHaveAttributeWhenAppended = "CHR0001";

    /// <summary>
    /// Declarative projection generic arguments must have EventType attribute.
    /// </summary>
    public const string DeclarativeProjectionEventTypeMustHaveAttribute = "CHR0002";

    /// <summary>
    /// Model bound projection attributes must reference types with EventType attribute.
    /// </summary>
    public const string ModelBoundProjectionEventTypeMustHaveAttribute = "CHR0003";

    /// <summary>
    /// Reactor method parameters after the event must be the EventContext, a read model, or a service.
    /// </summary>
    public const string ReactorMethodSignatureMustMatchAllowed = "CHR0004";

    /// <summary>
    /// Reactor event parameter must have EventType attribute.
    /// </summary>
    public const string ReactorEventParameterMustHaveAttribute = "CHR0005";

    /// <summary>
    /// Reducer method signature must match allowed signatures.
    /// </summary>
    public const string ReducerMethodSignatureMustMatchAllowed = "CHR0006";

    /// <summary>
    /// Reducer event parameter must have EventType attribute.
    /// </summary>
    public const string ReducerEventParameterMustHaveAttribute = "CHR0007";

    /// <summary>
    /// Reactor event types must all be from the same event store.
    /// </summary>
    public const string ReactorEventTypesMustBeFromSameEventStore = "CHR0008";

    /// <summary>
    /// Reducer event types must all be from the same event store.
    /// </summary>
    public const string ReducerEventTypesMustBeFromSameEventStore = "CHR0009";

    /// <summary>
    /// Model-bound projection event types must all be from the same event store.
    /// </summary>
    public const string ModelBoundProjectionEventTypesMustBeFromSameEventStore = "CHR0010";

    /// <summary>
    /// Declarative projection event types must all be from the same event store.
    /// </summary>
    public const string DeclarativeProjectionEventTypesMustBeFromSameEventStore = "CHR0011";

    /// <summary>
    /// Event types should avoid nullable properties.
    /// </summary>
    public const string EventTypeShouldAvoidNullableProperties = "CHR0012";

    /// <summary>
    /// Reactor cannot combine EventStore attribute with an explicit event sequence.
    /// </summary>
    public const string ReactorCannotCombineEventStoreWithExplicitEventSequence = "CHR0013";

    /// <summary>
    /// Reducer cannot combine EventStore attribute with an explicit event sequence.
    /// </summary>
    public const string ReducerCannotCombineEventStoreWithExplicitEventSequence = "CHR0014";

    /// <summary>
    /// Projection must not have side effects (inject ICommandPipeline or IEventLog).
    /// </summary>
    public const string ProjectionMustNotHaveSideEffects = "CHR0015";

    /// <summary>
    /// Projection Define() method must not contain imperative code.
    /// </summary>
    public const string ProjectionDefineMustNotContainImperativeCode = "CHR0016";

    /// <summary>
    /// Constraint must not have side effects (inject ICommandPipeline or IEventLog).
    /// </summary>
    public const string ConstraintMustNotHaveSideEffects = "CHR0017";

    /// <summary>
    /// Constraint Define() method must not contain imperative code.
    /// </summary>
    public const string ConstraintDefineMustNotContainImperativeCode = "CHR0018";

    /// <summary>
    /// Projection expression lambdas must only access members (no method calls, computations, or conditionals).
    /// </summary>
    public const string ProjectionExpressionLambdaMustOnlyAccessMembers = "CHR0019";

    /// <summary>
    /// Constraint expression lambdas must only access members (no method calls, computations, or conditionals).
    /// </summary>
    public const string ConstraintExpressionLambdaMustOnlyAccessMembers = "CHR0020";

    /// <summary>
    /// Event types should be declared as record types for immutability.
    /// </summary>
    public const string EventTypeShouldBeRecordType = "CHR0021";

    /// <summary>
    /// Reactor methods that return event side effects must be marked with [OnceOnly] attribute.
    /// </summary>
    public const string ReactorReturningEventsMustBeOnceOnly = "CHR0022";

    /// <summary>
    /// A [ChildrenFrom] collection that omits parentKey has an ambiguous parent key inference.
    /// </summary>
    public const string AmbiguousChildrenParentKey = "CHR0023";

    /// <summary>
    /// A model-bound read model property has no provable mapping source (no mapping attribute and no
    /// subscribed event carrying a same-named property for AutoMap to bind).
    /// </summary>
    public const string ReadModelPropertyMustHaveMappingSource = "CHR0024";

    /// <summary>
    /// An explicitly sourced read model property is overwritten by AutoMap from another subscribed event
    /// that carries an identically named property.
    /// </summary>
    public const string AutoMapSameNamePropertyCollision = "CHR0025";

    /// <summary>
    /// A redundant [Key] attribute is placed on a property whose type derives from EventSourceId&lt;T&gt;.
    /// </summary>
    public const string KeyOrSubjectOnEventSourceId = "CHR0026";

    /// <summary>
    /// A command both implements ICanProvideEventStreamId and carries a non-null [EventStreamId] attribute.
    /// </summary>
    public const string AmbiguousEventStreamId = "CHR0027";

    /// <summary>
    /// A projection Define() calls .AutoMap(), which is already the default and therefore redundant.
    /// </summary>
    public const string RedundantAutoMapCall = "CHR0028";

    /// <summary>
    /// A projection .Set(x =&gt; x.P).To(e =&gt; e.P) maps a property from an identically named event property,
    /// which AutoMap already does, and is therefore redundant.
    /// </summary>
    public const string RedundantSetToWithMatchingNames = "CHR0029";

    /// <summary>
    /// A [ChildrenFrom] child collection property has no matching event property and no explicit mapping, so it auto-maps to nothing.
    /// </summary>
    public const string ChildrenCollectionPropertyAutoMapsToNothing = "CHR0030";

    /// <summary>
    /// A reactor declares mutable instance state (a non-readonly field or a settable property).
    /// </summary>
    public const string ReactorMustNotHaveMutableState = "CHR0031";

    /// <summary>
    /// A reactor injects a storage primitive (e.g. IMongoCollection&lt;T&gt;) directly.
    /// </summary>
    public const string ReactorMustNotAccessStorageDirectly = "CHR0032";

    /// <summary>
    /// A [PII] attribute is placed on a property or parameter whose type derives from EventSourceId&lt;T&gt;.
    /// </summary>
    public const string PiiOnEventSourceId = "CHR0034";

    /// <summary>
    /// A read model declares a property whose name Chronicle reserves for compliance subject tracking.
    /// </summary>
    public const string ReservedSubjectProperty = "CHR0035";

    /// <summary>
    /// A reducer declares mutable instance state or injects a storage primitive directly.
    /// </summary>
    public const string ReducerMustNotHaveMutableState = "CHR0036";

    /// <summary>
    /// The event type generations referenced by an event type migration must share one explicit [EventType] id.
    /// </summary>
    public const string MigrationGenerationEventTypeId = "CHR0037";

    /// <summary>
    /// An awaitable-returning testing assertion is discarded rather than awaited, so it can never fail.
    /// </summary>
    public const string NonAwaitedAssertion = "CHR0039";

    /// <summary>
    /// One member carries several [SetFromContext] or [SetFromEventSourceId] mappings for the same event type, so all but the last are discarded.
    /// </summary>
    public const string DuplicateSetFromContextForSameEventType = "CHR0040";

    /// <summary>
    /// An event-metadata filter attribute is applied to a projection, which cannot filter on event metadata.
    /// </summary>
    public const string InertEventFilterOnProjection = "CHR0041";

    /// <summary>
    /// A read model property is written by both a local mapping and a join, and the joined value always takes precedence.
    /// </summary>
    public const string JoinOverridesLocalWrite = "CHR0042";

    /// <summary>
    /// A projection redirects its resolved document key and carries a [PII] value onto a document whose stored
    /// compliance subject is not provably the value owner's.
    /// </summary>
    public const string KeyRedirectionPii = "CHR0043";

    /// <summary>
    /// An event stream metadata attribute is applied to an event type, where nothing reads it.
    /// </summary>
    public const string InertEventFilterOnEventType = "CHR0045";

    /// <summary>
    /// A passive read model's projection redirects the root document key away from the event's own event source id.
    /// </summary>
    public const string PassiveProjectionKeyRedirection = "CHR0046";

    /// <summary>
    /// Retired. A model-bound clear declaration that projection construction never applies.
    /// </summary>
    /// <remarks>
    /// Both declarations this reported - a null <c language="csharp">[SetValue]</c> and a member-level <c language="csharp">[ClearWith]</c> - are a
    /// working scalar clear as of the feature that retired the rule, so every reading of it became false. The id is
    /// kept reserved rather than reused: anyone who suppressed it did so to accept a clear that did nothing, and
    /// that suppression must never silently carry over to a different rule.
    /// </remarks>
    public const string InertClearDeclaration = "CHR0047";

    /// <summary>
    /// A clear is declared for a read model member that cannot hold null.
    /// </summary>
    public const string ClearOnNonNullableMember = "CHR0048";

    /// <summary>
    /// A type marked with [EventTypeGenerationFor&lt;T&gt;] references a type that is not itself marked with
    /// [EventType].
    /// </summary>
    public const string EventTypeGenerationForMustReferenceEventType = "CHR0049";

    /// <summary>
    /// A type is marked with both [EventType] and [EventTypeGenerationFor&lt;T&gt;].
    /// </summary>
    public const string EventTypeGenerationForCannotCombineWithEventType = "CHR0050";

    /// <summary>
    /// A reducer method declares its current read model parameter as non-nullable.
    /// </summary>
    public const string ReducerCurrentReadModelMustBeNullable = "CHR0051";

    /// <summary>
    /// [Encrypted] cannot be applied to an EventSourceId&lt;T&gt;.
    /// </summary>
    public const string EncryptedOnEventSourceId = "CHR0052";

    /// <summary>
    /// A property or type resolves both [PII] and [Encrypted] compliance metadata.
    /// </summary>
    public const string PIIAndEncryptedCombined = "CHR0053";

    /// <summary>
    /// A reactor method has a return type that the runtime cannot discover as a handler.
    /// </summary>
    public const string ReactorMethodReturnTypeMustBeSupported = "CHR0054";

    /// <summary>
    /// A typed event-source filter references a stream that its event source does not declare.
    /// </summary>
    public const string UnknownEventStreamOnTypedEventSourceFilter = "CHR0055";

    /// <summary>
    /// Explicit event metadata routing contradicts a typed event-source filter.
    /// </summary>
    public const string ExplicitRoutingContradictsTypedEventSourceFilter = "CHR0056";

    /// <summary>
    /// A type implements multiple closed projection or reducer interfaces.
    /// </summary>
    public const string MultipleArtifactInterfaces = "CHR0057";

    /// <summary>
    /// A static self-reducer method has a near-miss signature.
    /// </summary>
    public const string SelfReducerMethodSignatureMustMatchAllowed = "CHR0058";

    /// <summary>
    /// A self-reducer lifecycle hook has an invalid declaration shape.
    /// </summary>
    public const string SelfReducerLifecycleHookSignatureMustMatchAllowed = "CHR0059";

    /// <summary>
    /// Self-reducer handlers have definite declaration-level ambiguity.
    /// </summary>
    public const string SelfReducerMethodMustBeUnambiguous = "CHR0060";

    /// <summary>
    /// A self-reducer read model has conflicting visible builder ownership.
    /// </summary>
    public const string ReadModelBuilderOwnershipMustBeUnambiguous = "CHR0061";

    /// <summary>
    /// A scenario terminal task is discarded.
    /// </summary>
    public const string NonAwaitedScenarioTerminal = "CHR0082";

    /// <summary>
    /// An otherwise eligible reactor handler returns async void.
    /// </summary>
    public const string ReactorMethodMustNotBeAsyncVoid = "CHR0083";

    /// <summary>
    /// An event type at generation 2 or higher is missing a migrator for one or more of its generation steps.
    /// </summary>
    public const string EventTypeGenerationMustHaveMigrator = "CHR0084";

    /// <summary>
    /// An external service sink is combined with the passive or the named sink attribute, which each decide where the read model is stored.
    /// </summary>
    public const string ExternalServiceSinkConflicts = "CHR0085";

    /// <summary>
    /// A gRPC external service write operation is declared without stating whether repeating it is safe.
    /// </summary>
    public const string GrpcOperationIdempotencyNotStated = "CHR0086";
}
