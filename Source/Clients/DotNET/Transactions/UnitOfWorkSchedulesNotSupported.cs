// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Transactions;

/// <summary>
/// The exception that is thrown when a unit of work cannot commit scheduled appends with its events.
/// </summary>
/// <param name="reason">Why the unit of work cannot commit them together.</param>
public class UnitOfWorkSchedulesNotSupported(string reason)
    : Exception($"The unit of work cannot commit scheduled appends with its events: {reason}");
