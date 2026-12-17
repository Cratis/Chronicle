// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// The exception that is thrown when new source sequences are still appearing after the merge drains its writers.
/// </summary>
/// <param name="scope">The <see cref="BranchScope"/> being merged.</param>
public class BranchMergeDrainDidNotStabilize(BranchScope scope)
    : Exception($"Merging '{scope}' was rejected because its source event sequences did not stabilize. Nothing was merged.");
