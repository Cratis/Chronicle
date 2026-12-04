// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Registrations;

/// <summary>The bounded answer to a registration request.</summary>
public enum KernelRegistrationOutcome
{
    /// <summary>The registration did work.</summary>
    Applied = 0,

    /// <summary>No work was needed.</summary>
    Unchanged = 1,

    /// <summary>The kernel declined the registration.</summary>
    Refused = 2,

    /// <summary>The registration did not complete successfully.</summary>
    Failed = 3,

    /// <summary>The kernel accepted the request for deferred application.</summary>
    AcceptedPending = 4,

    /// <summary>The request attached to an already queued or running registration.</summary>
    Joined = 5,

    /// <summary>Registration was abandoned before application.</summary>
    Cancelled = 6,

    /// <summary>The kernel skipped a recent repeat.</summary>
    Ignored = 7
}
