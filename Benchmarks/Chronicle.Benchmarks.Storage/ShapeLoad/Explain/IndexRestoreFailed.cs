// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>Index restoration failed and the run must stop.</summary>
/// <param name="message">Description of the restore failure.</param>
/// <param name="inner">The underlying engine failure, if any.</param>
internal sealed class IndexRestoreFailed(string message, Exception? inner = null) : Exception(message, inner);
