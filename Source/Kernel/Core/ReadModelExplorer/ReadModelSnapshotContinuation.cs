// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Projections.Engine;

namespace Cratis.Chronicle.ReadModelExplorer;

/// <summary>Encodes continuations bound to a snapshot request and the definitions it uses.</summary>
internal static class ReadModelSnapshotContinuation
{
    const int Version = 1;
    const int MaximumTokenLength = 1024;

    /// <summary>Fingerprints the identity and range of a bounded snapshot request.</summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The event store namespace.</param>
    /// <param name="readModel">The read model identifier.</param>
    /// <param name="readModelKey">The read model key.</param>
    /// <param name="eventSequenceId">The event sequence.</param>
    /// <param name="grouping">The snapshot grouping.</param>
    /// <param name="bounds">The original request bounds.</param>
    /// <returns>The request binding hash.</returns>
    internal static string BindingFor(
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        ReadModelIdentifier readModel,
        string readModelKey,
        EventSequenceId eventSequenceId,
        ReadModelSnapshotGrouping grouping,
        ReadModelSnapshotBounds bounds) =>
        Hash($"{eventStore.Value}|{@namespace.Value}|{readModel.Value}|{readModelKey}|{eventSequenceId.Value}|{grouping}|{bounds.From}|{bounds.To}");

    /// <summary>Fingerprints the definitions that determine how the events are folded.</summary>
    /// <param name="projectionDefinition">The projection definition.</param>
    /// <param name="readModelDefinition">The read model definition.</param>
    /// <returns>The definitions' combined fingerprint.</returns>
    internal static string FingerprintFor(ProjectionDefinition projectionDefinition, ReadModelDefinition readModelDefinition) =>
        Hash(ProjectionFactory.DefinitionFingerprintFor(projectionDefinition) + ProjectionFactory.ReadModelFingerprintFor(readModelDefinition));

    /// <summary>Encodes an opaque continuation token.</summary>
    /// <param name="upper">The captured inclusive upper sequence number.</param>
    /// <param name="next">The sequence number of the first event in the next snapshot.</param>
    /// <param name="fingerprint">The definitions' fingerprint.</param>
    /// <param name="binding">The request binding hash.</param>
    /// <returns>The encoded continuation token.</returns>
    internal static string Encode(ulong upper, ulong next, string fingerprint, string binding) =>
        Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(new Token(Version, upper, next, fingerprint, binding)));

    /// <summary>Decodes a continuation token bound to the request.</summary>
    /// <param name="encoded">The token to decode.</param>
    /// <param name="binding">The expected request binding hash.</param>
    /// <returns>The decoded continuation.</returns>
    /// <exception cref="ReadModelSnapshotsRefused">The token is malformed or belongs to another request.</exception>
    internal static Token Decode(string encoded, string binding)
    {
        if (encoded.Length > MaximumTokenLength || encoded.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not ('-' or '_')))
        {
            throw InvalidToken();
        }

        try
        {
            var token = JsonSerializer.Deserialize<Token>(Base64Url.DecodeFromChars(encoded));
            return token is { Version: Version } && token.Binding == binding && !string.IsNullOrEmpty(token.Fingerprint) && token.Next <= token.Upper
                ? token
                : throw InvalidToken();
        }
        catch (FormatException)
        {
            throw InvalidToken();
        }
        catch (JsonException)
        {
            throw InvalidToken();
        }
    }

    static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    static ReadModelSnapshotsRefused InvalidToken() => new(ReadModelSnapshotRefusalReason.ContinuationInvalid, "The snapshot continuation token is invalid for this request.");

    /// <summary>The contents of a continuation token.</summary>
    /// <param name="Version">The encoding version.</param>
    /// <param name="Upper">The captured inclusive upper sequence number.</param>
    /// <param name="Next">The sequence number of the first event in the next snapshot.</param>
    /// <param name="Fingerprint">The definitions' fingerprint.</param>
    /// <param name="Binding">The request binding hash.</param>
    internal sealed record Token(
        [property: JsonPropertyName("v"), JsonRequired] int Version,
        [property: JsonPropertyName("u"), JsonRequired] ulong Upper,
        [property: JsonPropertyName("n"), JsonRequired] ulong Next,
        [property: JsonPropertyName("f"), JsonRequired] string Fingerprint,
        [property: JsonPropertyName("b"), JsonRequired] string Binding);
}
