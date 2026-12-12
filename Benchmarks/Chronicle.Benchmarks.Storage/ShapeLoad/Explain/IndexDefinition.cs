// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>Canonical definition and availability of one index.</summary>
/// <param name="Table">The owning relation.</param>
/// <param name="Name">Physical index name.</param>
/// <param name="Keys">Engine-supplied definition.</param>
/// <param name="Unavailable">Whether hidden, disabled, or invalid.</param>
/// <param name="Protected">Whether it protects a key or constraint.</param>
internal sealed record IndexDefinition(string Table, string Name, string Keys, bool Unavailable, bool Protected = false);
