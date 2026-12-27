// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Integration.for_Reducers.when_replaying;

/// <summary>
/// The read model <see cref="GatedCountingReducer"/> builds.
/// </summary>
/// <param name="Count">The number of events seen.</param>
public record ReplayedCount(int Count);
