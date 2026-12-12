// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>A fixture-only index change that restores state when disposed.</summary>
internal interface IIndexToggle : IAsyncDisposable
{
    /// <summary>Applies the temporary index change.</summary>
    /// <returns>The apply task.</returns>
    Task Apply();
}
