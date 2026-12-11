// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Benchmarks.Shape;

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad;

/// <summary>The deterministic prefix of a shape profile to load.</summary>
/// <param name="Profile">The uncapped shape profile.</param>
/// <param name="Namespaces">The number of namespaces to load.</param>
/// <param name="EventsPerNamespace">The number of events to load in each namespace.</param>
internal sealed record ShapeLoadPlan(ShapeProfile Profile, int Namespaces, int EventsPerNamespace)
{
    /// <summary>The largest estimated payload that can load without explicit confirmation.</summary>
    public const long UnconfirmedPayloadLimit = 512L * 1024 * 1024;

    /// <summary>Gets the catalog namespace indexes in load order.</summary>
    public IReadOnlyList<int> NamespaceIndexes => [.. Enumerable.Range(0, Namespaces)];

    /// <summary>Gets whether either limit reduces the profile.</summary>
    public bool Capped => Namespaces < Profile.Namespaces || EventsPerNamespace < Profile.Events.PerNamespace;

    /// <summary>Gets the number of events across the selected namespaces.</summary>
    public long TotalEvents => (long)Namespaces * EventsPerNamespace;

    /// <summary>Gets the total number of events in the uncapped profile.</summary>
    public long UncappedTotalEvents => (long)Profile.Namespaces * Profile.Events.PerNamespace;

    /// <summary>Gets the estimated payload in bytes, before database overhead.</summary>
    public long EstimatedPayloadBytes => (long)(Profile.Events.Payload.Sum(bucket => bucket.WeightPerMille * (bucket.MinBytes + (decimal)bucket.MaxBytes)) * TotalEvents / 2000);

    /// <summary>Gets whether the estimated payload requires explicit confirmation.</summary>
    public bool RequiresConfirmation => EstimatedPayloadBytes > UnconfirmedPayloadLimit;

    /// <summary>Creates a plan, rejecting limits outside the profile.</summary>
    /// <param name="profile">The shape profile.</param>
    /// <param name="namespaceCap">The optional namespace limit.</param>
    /// <param name="eventCap">The optional per-namespace event limit.</param>
    /// <returns>The validated plan.</returns>
    public static ShapeLoadPlan For(ShapeProfile profile, int? namespaceCap, int? eventCap) => new(
        profile,
        ValidateCap(profile.Name, "--namespaces", namespaceCap, profile.Namespaces),
        ValidateCap(profile.Name, "--events", eventCap, profile.Events.PerNamespace));

    static int ValidateCap(string profile, string flag, int? cap, int maximum) => cap switch
    {
        < 1 => throw new ArgumentException($"{flag} must be at least 1."),
        > 0 when cap > maximum => throw new ArgumentException($"{flag} cannot exceed the {profile} profile limit of {maximum}."),
        _ => cap ?? maximum
    };
}
