// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// One reactor's marker delivery state.
/// </summary>
/// <param name="Index">The reactor's index in the cohort.</param>
/// <param name="Handled">Whether the reactor finished its handler for the marker.</param>
/// <param name="Activity">The reactor's activity read after the deadline, if one was taken.</param>
internal sealed record CalibrationMarkerDelivery(int Index, bool Handled, CalibrationReactorActivity? Activity);
