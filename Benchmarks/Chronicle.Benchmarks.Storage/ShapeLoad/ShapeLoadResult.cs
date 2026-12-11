// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad;

/// <summary>The measurements across loaded namespaces.</summary>
/// <param name="Namespaces">The namespace reports.</param>
/// <param name="Targets">The corresponding provider targets.</param>
internal sealed record ShapeLoadResult(IReadOnlyList<ShapeNamespaceResult> Namespaces, IReadOnlyList<ShapeTarget> Targets)
{
    /// <summary>Gets the total number of events.</summary>
    public long Events => Namespaces.Sum(item => (long)item.Events);

    /// <summary>Gets the total number of named tags.</summary>
    public long NamedTags => Namespaces.Sum(item => item.NamedTags);

    /// <summary>Gets the total UTF-8 payload bytes.</summary>
    public long ContentBytes => Namespaces.Sum(item => item.ContentBytes);

    /// <summary>Gets total measured data bytes.</summary>
    public long DataBytes => Namespaces.Sum(item => item.DataBytes);

    /// <summary>Gets total measured index bytes, or -1 when not reported separately.</summary>
    public long IndexBytes => Namespaces.Any(item => item.IndexBytes < 0) ? -1 : Namespaces.Sum(item => item.IndexBytes);

    /// <summary>Gets total measured data and index bytes.</summary>
    public long MeasuredBytes => Namespaces.Sum(item => item.MeasuredBytes);

    /// <summary>Gets the aggregate bytes per event.</summary>
    public double BytesPerEvent => (double)MeasuredBytes / Events;

    /// <summary>Gets the sum of advisory namespace load times.</summary>
    public double ElapsedSeconds => Namespaces.Sum(item => item.ElapsedSeconds);

    /// <summary>Gets the aggregate advisory generation and append rate.</summary>
    public double EventsPerSecond => ElapsedSeconds > 0 ? Events / ElapsedSeconds : 0;
}
