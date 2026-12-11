// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// Defines the size and distributions of a synthetic Chronicle workload.
/// </summary>
/// <param name="Name">The profile name.</param>
/// <param name="CatalogSeed">The definition seed, independent of the event seed.</param>
/// <param name="Namespaces">The number of namespaces.</param>
/// <param name="EventTypes">The number of event types.</param>
/// <param name="Constraints">The number of constraints.</param>
/// <param name="Reactors">The number of reactors.</param>
/// <param name="Reducers">The number of reducers.</param>
/// <param name="Projections">The number of projections.</param>
/// <param name="ReadModels">The number of read models.</param>
/// <param name="EventSourceTypes">The number of event source groups.</param>
/// <param name="Observers">The observer fan-in and projection complexity.</param>
/// <param name="ConstraintUniqueEventTypePerMille">The share of constraints that enforce event type uniqueness.</param>
/// <param name="EventTypeProperties">The event type property range.</param>
/// <param name="ReadModelProperties">The read model property range.</param>
/// <param name="ExplicitEventSourceTypePerMille">The share of groups with a non-default event source type.</param>
/// <param name="StreamGroupsPerMille">The share of groups with named streams.</param>
/// <param name="StreamTypes">The number of named stream types.</param>
/// <param name="StreamsPerSource">The number of named stream IDs per source.</param>
/// <param name="SubjectGroupsPerMille">The share of groups with subjects.</param>
/// <param name="Events">The event stream settings.</param>
public sealed record ShapeProfile(
    string Name,
    ulong CatalogSeed,
    int Namespaces,
    int EventTypes,
    int Constraints,
    int Reactors,
    int Reducers,
    int Projections,
    int ReadModels,
    int EventSourceTypes,
    ShapeObserverSettings Observers,
    int ConstraintUniqueEventTypePerMille,
    ShapePropertyRange EventTypeProperties,
    ShapePropertyRange ReadModelProperties,
    int ExplicitEventSourceTypePerMille,
    int StreamGroupsPerMille,
    int StreamTypes,
    int StreamsPerSource,
    int SubjectGroupsPerMille,
    ShapeEventSettings Events)
{
    /// <summary>
    /// The version of the workload generator used in profile hashes.
    /// </summary>
    public const int GeneratorVersion = 1;

    static readonly JsonSerializerOptions _canonicalOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    /// <summary>
    /// Gets the versioned hash of the canonical profile JSON.
    /// </summary>
    [JsonIgnore]
    public string Hash => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
        string.Create(CultureInfo.InvariantCulture, $"{GeneratorVersion}\n") + JsonSerializer.Serialize(this, _canonicalOptions))));

    /// <summary>
    /// Gets the observer count across all namespaces.
    /// </summary>
    [JsonIgnore]
    public int TotalObservers => Namespaces * (Reactors + Reducers + Projections);

    /// <summary>
    /// Parses and validates a camel-case profile document.
    /// </summary>
    /// <param name="json">The profile JSON.</param>
    /// <returns>The validated profile.</returns>
    /// <exception cref="InvalidShapeProfile">The document does not describe a valid workload.</exception>
    public static ShapeProfile Parse(string json)
    {
        ShapeProfile profile;
        try
        {
            profile = JsonSerializer.Deserialize<ShapeProfile>(json, _canonicalOptions)
                ?? throw new InvalidShapeProfile("A shape profile is required.");
        }
        catch (JsonException exception)
        {
            throw new InvalidShapeProfile("Invalid shape profile JSON.", exception);
        }

        profile.Validate();
        return profile;
    }

    /// <summary>
    /// Checks whether a per-mille share can be used as a probability.
    /// </summary>
    /// <param name="share">The share to validate.</param>
    /// <exception cref="InvalidShapeProfile">The share is outside the valid range.</exception>
    internal static void ValidateShare(int share)
    {
        if (share is < 0 or > 1000)
        {
            throw new InvalidShapeProfile("Per-mille shares must be between zero and 1000.");
        }
    }

    void Validate()
    {
        if (Namespaces <= 0 || EventTypes <= 0 || Constraints < 0 || Reactors <= 0 || Reducers <= 0 ||
            Projections <= 0 || ReadModels <= 0 || EventSourceTypes <= 0 || StreamTypes <= 0 || StreamsPerSource <= 0)
        {
            throw new InvalidShapeProfile("Artifact, namespace and stream counts must be positive, except constraints may be zero.");
        }

        if (ReadModels < (long)Projections + Reducers || EventSourceTypes > EventTypes)
        {
            throw new InvalidShapeProfile("Each projection and reducer needs a read model, and each source type needs an event type.");
        }

        if (EventTypeProperties is not { Min: > 0 } || ReadModelProperties is not { Min: > 0 } ||
            EventTypeProperties.Min > EventTypeProperties.Max || ReadModelProperties.Min > ReadModelProperties.Max)
        {
            throw new InvalidShapeProfile("Property ranges must be positive and ordered.");
        }

        if (Observers is not { ReactorEventTypes: > 0, ReducerEventTypes: > 0, ProjectionEventTypes: > 0, ProjectionChildEvery: > 0, ProjectionJoinEvery: > 0 })
        {
            throw new InvalidShapeProfile("Observer counts and projection intervals must be positive.");
        }

        if (Events is null)
        {
            throw new InvalidShapeProfile("Event settings are required.");
        }

        Events.Validate();
        ValidateShare(ConstraintUniqueEventTypePerMille);
        ValidateShare(ExplicitEventSourceTypePerMille);
        ValidateShare(StreamGroupsPerMille);
        ValidateShare(SubjectGroupsPerMille);
    }
}
