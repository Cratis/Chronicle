// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>A benchmark host that can measure index counterfactuals.</summary>
internal interface IShapeExplainHost
{
    /// <summary>Binds observations and index changes to one loaded fixture target.</summary>
    /// <param name="target">The loaded target.</param>
    /// <returns>The target's explain adapter.</returns>
    IShapeExplainSession OpenExplain(ShapeTarget target);
}
