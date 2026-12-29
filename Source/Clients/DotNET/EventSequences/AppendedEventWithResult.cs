// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// Represents an event that was appended to an event sequence together with the result of the operation.
/// </summary>
/// <param name="Event">The <see cref="AppendedEvent"/> that was appended.</param>
/// <param name="Result">The <see cref="AppendResult"/> describing success, violations, or errors.</param>
public record AppendedEventWithResult(AppendedEvent Event, AppendResult Result)
{
    /// <summary>
    /// Gets the string tags submitted for the event, in order. Duplicates in the event's own tags and the call's tags are kept.
    /// An empty list means the event was submitted without tags; <see langword="null"/> means the tags were not captured.
    /// </summary>
    /// <remarks>
    /// Includes the distinct static tags on the event type, the event's own <see cref="EventForEventSourceId.Tags"/>, and string tags given to the append call, in that order.
    /// A single-source batch shares the distinct static tags of all its event types, followed by the call's string tags.
    /// Named tags, including those submitted through <c language="csharp">AppendWithNamedTags</c> or <c language="csharp">AppendManyWithNamedTags</c>, are not included;
    /// they are available on <c language="csharp">Event.Context.NamedTags</c>.
    /// </remarks>
    public IReadOnlyList<string>? SubmittedTags { get; init; }
}
