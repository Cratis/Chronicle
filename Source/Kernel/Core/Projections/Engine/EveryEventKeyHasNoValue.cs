// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine;

/// <summary>
/// Represents an <see cref="UnresolvableKey"/> for an event that has no value for the key declared for every event.
/// </summary>
/// <remarks>
/// Subscribing to every event type makes this expected, so it is reported once for each event type rather than for each event.
/// </remarks>
internal sealed record EveryEventKeyHasNoValue : UnresolvableKey;
