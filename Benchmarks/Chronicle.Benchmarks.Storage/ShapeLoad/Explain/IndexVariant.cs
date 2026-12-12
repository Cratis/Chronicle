// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>Physical change used to evaluate an audit candidate.</summary>
internal enum IndexVariant
{
    /// <summary>Read without changing indexes.</summary>
    Baseline = 0,

    /// <summary>Make an existing index unavailable.</summary>
    Remove = 1,

    /// <summary>Create a temporary index.</summary>
    Create = 2
}
