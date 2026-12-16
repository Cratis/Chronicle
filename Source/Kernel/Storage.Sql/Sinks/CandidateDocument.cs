// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <summary>
/// The columns needed to inspect a candidate root for a child identity.
/// </summary>
/// <param name="Key">The root key.</param>
/// <param name="Json">The JSON column holding the children.</param>
internal sealed record CandidateDocument(object? Key, string? Json);
