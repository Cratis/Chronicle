// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>A kernel query and its capture policy.</summary>
/// <param name="Label">The report label.</param>
/// <param name="Issue">The storage operation.</param>
/// <param name="NamedTags">Whether to capture the named-tag hydration statement.</param>
/// <param name="OccurredWindow">Whether the operation uses timestamp bounds.</param>
internal sealed record ShapeQuery(string Label, Func<IEventSequenceStorage, ShapeSample, Task> Issue, bool NamedTags = false, bool OccurredWindow = false)
{
    /// <summary>Identifies a known provider or fixture limitation before capture.</summary>
    /// <param name="provider">The fixture engine.</param>
    /// <param name="sample">Values from the loaded prefix.</param>
    /// <returns>The reason, if the shape is unavailable.</returns>
    internal string? Unavailable(StorageProvider provider, ShapeSample sample) => (provider, OccurredWindow, NamedTags, sample.Tag, Label) switch
    {
        (StorageProvider.Sqlite, true, _, _, _) => "The pinned SQLite EF provider rejects DateTimeOffset range predicates before emitting SQL.",
        (_, _, true, _, _) when sample.NamedTag is null => "No named tags occur in the loaded prefix.",
        (_, _, _, null, "tag-page" or "tag-count") => "No plain tags occur in the loaded prefix.",
        _ => null
    };
}
