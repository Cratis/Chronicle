// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Observation;

/// <summary>
/// Represents the token an observer activation claims in storage, which fences its checkpoint writes against a newer activation.
/// </summary>
/// <param name="Value">The token value.</param>
public record ObserverWriterToken(Guid Value) : ConceptAs<Guid>(Value)
{
    /// <summary>
    /// Gets the token representing no claim, which leaves a write unfenced.
    /// </summary>
    public static readonly ObserverWriterToken None = new(Guid.Empty);

    /// <summary>
    /// Creates a fresh token.
    /// </summary>
    /// <returns>The new <see cref="ObserverWriterToken"/>.</returns>
    public static ObserverWriterToken New() => new(Guid.NewGuid());

    /// <summary>
    /// Implicitly convert from a <see cref="Guid"/> to <see cref="ObserverWriterToken"/>.
    /// </summary>
    /// <param name="value">The value to convert from.</param>
    public static implicit operator ObserverWriterToken(Guid value) => new(value);
}
