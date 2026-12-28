// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ProtectedValues;

/// <summary>
/// A release could not confirm the protection keys and can be retried.
/// </summary>
/// <param name="causeType">The type name of the cause, without its potentially sensitive details.</param>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1064:Exceptions should be public", Justification = "Only signals a retry inside the kernel, and is caught there.")]
internal sealed class ProtectedValueKeysUnavailable(string causeType)
    : Exception($"Protection keys could not be read ({causeType}). The operation can be retried.");
