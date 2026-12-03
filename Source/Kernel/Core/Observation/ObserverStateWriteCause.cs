// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation;

/// <summary>
/// The trigger for an observer state snapshot save.
/// </summary>
internal enum ObserverStateWriteCause
{
    /// <summary>Transitions and any other untagged save.</summary>
    Other = 0,

    /// <summary>A debounced progress advance reached its batch interval or was flushed.</summary>
    DebouncedProgress = 1,

    /// <summary>A delivery's in-flight marker was written before dispatch or settlement.</summary>
    InFlightMarker = 2,

    /// <summary>The outcome of a delivery required a save.</summary>
    AfterHandling = 3
}
