// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>The issued shape did not produce usable plan evidence.</summary>
/// <param name="message">Description of the evidence failure.</param>
internal sealed class ExplainFailure(string message) : Exception(message);
