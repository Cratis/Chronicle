// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Reactors.SideEffects;

namespace Cratis.Chronicle.Reactors;

/// <summary>
/// An ordered sequence of event batches returned by a reactor. Each batch is appended all-or-none.
/// </summary>
/// <remarks>
/// The first rejected batch stops the sequence without rolling back earlier batches. With idempotent appends,
/// redelivery does not append those earlier batches again. Keep the batch and event order stable on redelivery.
/// </remarks>
[ReactorSideEffect]
public sealed class AppendBatches
{
    AppendBatches(IReadOnlyList<IReadOnlyList<object>> batches) => Batches = batches;

    /// <summary>
    /// Gets the batches in append order, including empty batches.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<object>> Batches { get; }

    /// <summary>
    /// Creates an ordered sequence of batches. Each batch can contain bare events or events with an explicit destination.
    /// </summary>
    /// <param name="batches">The batches, each containing bare events, <see cref="EventForEventSourceId"/> instances, or both.</param>
    /// <returns>The batches to append, in the specified order.</returns>
    public static AppendBatches Of(params IEnumerable<object>[] batches) =>
        new(batches.Select(batch => (IReadOnlyList<object>)batch.ToImmutableList()).ToImmutableList());
}
