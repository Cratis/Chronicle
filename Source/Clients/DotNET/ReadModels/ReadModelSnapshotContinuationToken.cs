// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels;

/// <summary>An opaque continuation returned by a bounded read model snapshot query.</summary>
/// <param name="Value">The token value.</param>
public record ReadModelSnapshotContinuationToken(string Value) : ConceptAs<string>(Value);
