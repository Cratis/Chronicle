// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// The standard workload profiles embedded in the generator.
/// </summary>
public static class ShapeProfiles
{
    /// <summary>
    /// The full-sized profile name.
    /// </summary>
    public const string Full = "full";

    /// <summary>
    /// The tenth-sized profile name.
    /// </summary>
    public const string Tenth = "tenth";

    /// <summary>
    /// Gets the known profile names.
    /// </summary>
    public static ImmutableArray<string> Names { get; } = [Full, Tenth];

    /// <summary>
    /// Loads the named embedded profile.
    /// </summary>
    /// <param name="name">The profile name.</param>
    /// <returns>The loaded profile.</returns>
    /// <exception cref="ArgumentException">The name is not a known profile.</exception>
    /// <exception cref="InvalidShapeProfile">The embedded profile is missing or invalid.</exception>
    public static ShapeProfile Load(string name)
    {
        var normalized = name.ToLowerInvariant();
        if (!Names.Contains(normalized))
        {
            throw new ArgumentException($"Unknown shape profile '{name}'. Use full or tenth.");
        }

        using var stream = typeof(ShapeProfiles).Assembly.GetManifestResourceStream($"Cratis.Chronicle.Benchmarks.Shape.Profiles.{normalized}.json")
            ?? throw new InvalidShapeProfile($"Missing embedded shape profile '{normalized}'.");
        using var reader = new StreamReader(stream);
        return ShapeProfile.Parse(reader.ReadToEnd());
    }
}
