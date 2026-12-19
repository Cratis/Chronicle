// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// The evidence written when a marker is not handled by every reactor before its deadline.
/// </summary>
/// <param name="Appended">Whether the marker append was acknowledged, including as an idempotency conflict.</param>
/// <param name="Reactors">Each reactor's delivery state and its activity read after the deadline.</param>
internal sealed record CalibrationMarkerDiagnostics(bool Appended, IReadOnlyList<CalibrationMarkerDelivery> Reactors)
{
    /// <summary>Gets the indexes of the reactors that did not handle the marker.</summary>
    public IReadOnlyList<int> Missed => Reactors.Where(reactor => !reactor.Handled).Select(reactor => reactor.Index).ToArray();

    /// <summary>Pairs the delivery state of each reactor with its activity reading.</summary>
    /// <param name="appended">Whether the marker append was acknowledged.</param>
    /// <param name="handled">Whether each reactor, by cohort index, handled the marker.</param>
    /// <param name="activities">The activity readings taken after the deadline.</param>
    /// <returns>The marker diagnostics.</returns>
    internal static CalibrationMarkerDiagnostics From(bool appended, IReadOnlyList<bool> handled, IReadOnlyList<CalibrationReactorActivity> activities) =>
        new(appended, handled.Select((isHandled, index) => new CalibrationMarkerDelivery(index, isHandled, activities.FirstOrDefault(activity => activity.Index == index))).ToArray());
}
