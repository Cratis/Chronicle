// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Distinguishes the sink's claim field from a field declared by a read model.
/// </summary>
internal static class MongoSinkClaimField
{
    /// <summary>
    /// Checks whether the schema permits the sink to store its own claims.
    /// </summary>
    /// <param name="schema">The schema of the read model.</param>
    /// <returns>True if the model does not declare the claim field.</returns>
    internal static bool IsReserved(JsonSchema schema) =>
        !schema.GetFlattenedPropertiesByExactName().Keys.Any(name => string.Equals(name, WellKnownProperties.Claims, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Checks whether a root-relative property path belongs to the claim field.
    /// </summary>
    /// <param name="path">The property path.</param>
    /// <returns>True if the path targets the claim field or any of its descendants.</returns>
    internal static bool Contains(PropertyPath path) => string.Equals(path.Segments.FirstOrDefault()?.Value, WellKnownProperties.Claims, StringComparison.Ordinal);
}
