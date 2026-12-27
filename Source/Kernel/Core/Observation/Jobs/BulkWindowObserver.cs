// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.Projections;

namespace Cratis.Chronicle.Observation.Jobs;

/// <summary>
/// Tells which observer a job step asks the servers to flush the bulk windows of.
/// </summary>
/// <remarks>
/// The type comes from the subscription and not from the state of the step, so a step saved by an earlier version asks for the
/// right observer when it resumes. Asking for the wrong type gives no error: every server answers that it has no open window.
/// </remarks>
internal static class BulkWindowObserver
{
    /// <summary>
    /// Get the type of an observer whose writes can be held in a bulk window.
    /// </summary>
    /// <param name="subscription">The <see cref="ObserverSubscription"/> the step delivers to.</param>
    /// <returns>The <see cref="ObserverType"/>, or null when the observer never holds writes in a bulk window.</returns>
    internal static ObserverType? TypeFor(ObserverSubscription subscription)
    {
        if (subscription.SubscriberType.IsAssignableTo(typeof(IReducerObserverSubscriber)))
        {
            return ObserverType.Reducer;
        }

        return subscription.IsCollapsingProjection || subscription.SubscriberType.IsAssignableTo(typeof(IProjectionObserverSubscriber))
            ? ObserverType.Projection
            : null;
    }
}
