// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.ModelBound;

/// <summary>
/// The exception that is thrown when model-bound mappings disagree on the ordered parts of a composite key.
/// </summary>
/// <param name="target">The collection or join whose mappings disagree.</param>
/// <param name="expected">The composite key expression from the first mapping.</param>
/// <param name="actual">The conflicting composite key expression.</param>
public class ConflictingCompositeKeyParts(string target, string expected, string actual)
    : Exception($"Composite keys for {target} must list the same paths in the same order. Found '{expected}' and '{actual}'.");
