// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ProtoBuf.Meta;

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// Computes canonical SHA-256 digests of synthetic workloads.
/// </summary>
public static class ShapeDigest
{
    /// <summary>
    /// Hashes the events in enumeration order without retaining them.
    /// </summary>
    /// <param name="events">The event stream to hash.</param>
    /// <returns>The lowercase hexadecimal digest.</returns>
    public static string Of(IEnumerable<ShapeEvent> events)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var @event in events)
        {
            var tags = string.Join(',', @event.Tags);
            var namedTags = string.Join(',', @event.NamedTags.Select(tag => $"{tag.Name}={tag.Value}"));
            var occurred = @event.Occurred.ToString("O", CultureInfo.InvariantCulture);
            Add(hash, $"{@event.Namespace}|{@event.Position}|{@event.EventSequenceId}|{@event.EventTypeId}|{@event.EventTypeGeneration}|{@event.EventSourceType}|{@event.EventSourceId}|{@event.EventStreamType}|{@event.EventStreamId}|{tags}|{namedTags}|{@event.Subject}|{@event.CorrelationId:D}|{occurred}|");
            Add(hash, @event.Content);
            Add(hash, "\n");
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    /// <summary>
    /// Hashes each catalog definition in canonical order.
    /// </summary>
    /// <param name="catalog">The catalog to hash.</param>
    /// <returns>The lowercase hexadecimal digest.</returns>
    internal static string Of(ShapeCatalog catalog)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var name in catalog.Namespaces)
        {
            Add(hash, $"{name}\n");
        }

        foreach (var type in catalog.EventTypes)
        {
            Add(hash, string.Create(CultureInfo.InvariantCulture, $"{type.Id}|{type.Generation}|{type.EventSourceTypeIndex}|{type.Properties}|{type.Schema}\n"));
        }

        foreach (var group in catalog.EventSourceTypes)
        {
            Add(hash, string.Create(CultureInfo.InvariantCulture, $"{group.Name}|{group.Index}|{group.IsExplicit}|{group.StreamType}|{group.CarriesSubjects}|{Join(group.EventTypeIds)}\n"));
        }

        foreach (var model in catalog.ReadModels)
        {
            Add(hash, string.Create(CultureInfo.InvariantCulture, $"{model.Identifier}|{model.Properties}\n"));
        }

        foreach (var projection in catalog.Projections)
        {
            Add(hash, $"{projection.Identifier}|{projection.ReadModel}|{Join(projection.EventTypeIds)}|{Join(projection.ChildEventTypeIds)}|{Join(projection.JoinEventTypeIds)}\n");
        }

        foreach (var reducer in catalog.Reducers)
        {
            Add(hash, $"{reducer.Identifier}|{reducer.ReadModel}|{Join(reducer.EventTypeIds)}\n");
        }

        foreach (var reactor in catalog.Reactors)
        {
            Add(hash, $"{reactor.Identifier}|{Join(reactor.EventTypeIds)}\n");
        }

        foreach (var constraint in catalog.Constraints)
        {
            Add(hash, $"{constraint.Name}|{constraint.Kind}|{Join(constraint.EventTypeIds)}|{constraint.Property}\n");
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    /// <summary>
    /// Counts and hashes registration requests in enumeration order, framing each protobuf payload by type and length.
    /// </summary>
    /// <param name="messages">The registration requests to measure.</param>
    /// <returns>The message count, wire byte count, and lowercase hexadecimal digest.</returns>
    internal static ShapeMessageMeasure Measure(IEnumerable<object> messages)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var stream = new MemoryStream();
        var count = 0;
        var bytes = 0L;
        foreach (var message in messages)
        {
            RuntimeTypeModel.Default.Serialize(stream, message);
            var length = (int)stream.Length;
            Add(hash, string.Create(CultureInfo.InvariantCulture, $"{message.GetType().FullName}|{length}\n"));
            hash.AppendData(stream.GetBuffer().AsSpan(0, length));
            bytes += length;
            count++;
            stream.SetLength(0);
        }

        return new(count, bytes, Convert.ToHexStringLower(hash.GetHashAndReset()));
    }

    static string Join(IEnumerable<string> values) => string.Join(',', values);

    static void Add(IncrementalHash hash, string value) => hash.AppendData(Encoding.UTF8.GetBytes(value));
}
