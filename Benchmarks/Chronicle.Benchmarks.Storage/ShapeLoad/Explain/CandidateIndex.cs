// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>A physical index to remove or create in a fixture.</summary>
/// <param name="Table">Fixture relation.</param>
/// <param name="Name">Physical index name.</param>
/// <param name="Columns">Ordered columns for creation.</param>
/// <param name="Trigram">Whether to create the PostgreSQL trigram proxy.</param>
internal sealed record CandidateIndex(string Table, string Name, string[] Columns, bool Trigram = false);
