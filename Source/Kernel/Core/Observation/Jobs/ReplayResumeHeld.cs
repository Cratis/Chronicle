// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs;

/// <summary>
/// Refuses to resume a replay without a verified context for its read model.
/// </summary>
/// <param name="innerException">The error that prevented verification, if any.</param>
internal sealed class ReplayResumeHeld(Exception? innerException = null)
    : InvalidOperationException("The observer replay does not have a usable replay context.", innerException);
