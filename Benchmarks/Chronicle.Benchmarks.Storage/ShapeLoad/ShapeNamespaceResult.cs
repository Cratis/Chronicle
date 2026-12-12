// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad;

/// <summary>Measured results for one loaded namespace.</summary>
/// <param name="Namespace">The catalog namespace name.</param>
/// <param name="Location">The physical storage location.</param>
/// <param name="Events">The event count.</param>
/// <param name="Tail">The persisted tail sequence number.</param>
/// <param name="ContentBytes">UTF-8 payload bytes.</param>
/// <param name="NamedTags">The number of named tags.</param>
/// <param name="ElapsedSeconds">Advisory generation and append time in seconds.</param>
/// <param name="DataBytes">Provider data size, inclusive of indexes if not separately reported.</param>
/// <param name="IndexBytes">Provider index size, or -1 when unavailable.</param>
/// <param name="SizeSource">How bytes were measured.</param>
/// <param name="Digest">The digest of the loaded event prefix.</param>
internal sealed record ShapeNamespaceResult(
    string Namespace,
    string Location,
    int Events,
    ulong Tail,
    long ContentBytes,
    long NamedTags,
    double ElapsedSeconds,
    long DataBytes,
    long IndexBytes,
    string SizeSource,
    string Digest)
{
    /// <summary>Gets the total measured bytes.</summary>
    public long MeasuredBytes => DataBytes + Math.Max(0, IndexBytes);

    /// <summary>Gets the measured bytes per event.</summary>
    public double BytesPerEvent => (double)MeasuredBytes / Events;

    /// <summary>Gets the advisory generation and append rate.</summary>
    public double EventsPerSecond => ElapsedSeconds > 0 ? Events / ElapsedSeconds : 0;
}
