// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Reactors.SideEffects;

/// <summary>
/// Represents the combined context available to a <see cref="IReactorSideEffectHandler"/> when processing
/// a value returned by a reactor handler method.
/// </summary>
/// <param name="EventContext">The <see cref="Events.EventContext"/> of the event that triggered the reactor.</param>
/// <param name="Reactor">The reactor instance that handled the event.</param>
/// <param name="Values">The <see cref="ReactorContextValues"/> carrying append-metadata resolved for the side-effect.</param>
public record ReactorContext(EventContext EventContext, object Reactor, ReactorContextValues Values)
{
    /// <summary>
    /// Gets the <see cref="IEventStore"/> the reactor is running under, when the context was produced by the
    /// Chronicle invocation pipeline.
    /// </summary>
    /// <remarks>
    /// This lets callers of the previous event-store-less <c language="csharp">CanHandle</c> contract reach the same per-store path
    /// as current callers. It is not a constructor parameter so the previous three-parameter constructor and
    /// deconstruction shape remain binary compatible.
    /// </remarks>
    public IEventStore? EventStore { get; init; }

    /// <summary>
    /// Gets the <see cref="ReactorDelivery"/> of the event that triggered the reactor, when the context was produced
    /// by the Chronicle invocation pipeline.
    /// </summary>
    /// <remarks>
    /// Built-in handlers derive the idempotency keys of the events a reactor returns from this. It is
    /// <see langword="null"/> for contexts built outside the invocation pipeline, whose events are then appended without keys.
    /// </remarks>
    public ReactorDelivery? Delivery { get; init; }

    /// <summary>
    /// Gets the logger the invocation pipeline offers side-effect handlers.
    /// </summary>
    internal ILogger? Logger { get; init; }

    /// <summary>
    /// Gets the optional scenario callback for each completed append batch. Empty batches have no append result.
    /// </summary>
    internal Action<int, IReadOnlyList<object>, AppendManyResult?>? AppendBatchCompleted { get; init; }
}
