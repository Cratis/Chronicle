// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Reactors.Clients;

/// <summary>
/// Delegate that gets called when events are to be observed.
/// </summary>
/// <param name="partition"><see cref="Key"/> for the partition.</param>
/// <param name="events">Collection of <see cref="AppendedEvent"/> to observe.</param>
/// <param name="taskCompletionSource"><see cref="TaskCompletionSource{T}"/> to return <see cref="ObserverSubscriberResult"/> to.</param>
/// <param name="deliverWithin">How long the kernel waits for the result, or null when it waits without a deadline.</param>
/// <param name="origin">The <see cref="ObservationOrigin"/> the events came from.</param>
/// <param name="traceParent">The W3C trace parent for the delivery, if available.</param>
public delegate void ReactorEventsObserver(Key partition, IEnumerable<AppendedEvent> events, TaskCompletionSource<ObserverSubscriberResult> taskCompletionSource, TimeSpan? deliverWithin = null, ObservationOrigin origin = ObservationOrigin.Unknown, string? traceParent = null);
