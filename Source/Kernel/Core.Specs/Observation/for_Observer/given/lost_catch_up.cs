// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// The failure of a lost catch-up, as it is stored.
/// </summary>
public static class lost_catch_up
{
    /// <summary>
    /// The stored failure text. It is written out here on purpose: a changed text must break the specs.
    /// </summary>
    public const string StoredText = "The catch-up of this partition stopped and there is no reliable record of where it has to continue, so events may be missing. For a reactor, replay the partition. For a projection or a reducer, replay the whole observer, because replaying one partition does not rebuild its read model. Until then it can not be retried and its quarantine can not be cleared. If the observer can not be replayed, clearing all its failed partitions is the only way out, and the missing events are then never handled.";
}
