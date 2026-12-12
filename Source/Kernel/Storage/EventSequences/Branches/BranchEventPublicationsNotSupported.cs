// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.EventSequences.Branches;

/// <summary>
/// The exception that is thrown when the storage of a branch's event log is asked for publication identities its own
/// storage does not support.
/// </summary>
public class BranchEventPublicationsNotSupported() : Exception("The event sequence storage of the branch does not support atomic publication identities.");
