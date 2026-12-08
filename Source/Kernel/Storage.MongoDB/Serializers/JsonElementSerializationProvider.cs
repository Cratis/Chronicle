// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using MongoDB.Bson.Serialization;

namespace Cratis.Chronicle.Storage.MongoDB.Serializers;

/// <summary>
/// Provides the <see cref="JsonElementSerializer"/> before the driver's class-map fallback for <see cref="JsonElement"/>.
/// </summary>
/// <param name="jsonSerializerOptions">Options for JSON serialization.</param>
public class JsonElementSerializationProvider(JsonSerializerOptions? jsonSerializerOptions = null) : IBsonSerializationProvider
{
    readonly JsonElementSerializer _serializer = new(jsonSerializerOptions ?? JsonSerializerOptions.Default);

    /// <inheritdoc/>
    public IBsonSerializer? GetSerializer(Type type) =>
        type == typeof(JsonElement) ? _serializer : null;
}
