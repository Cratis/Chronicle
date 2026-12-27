// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Represents an announcement of changed read models that got no answer.
/// </summary>
/// <param name="Server">The server that did not answer, or an empty string when the servers could not be found.</param>
/// <param name="Reason">Why there was no answer.</param>
public record UnansweredAnnouncement(string Server, Exception Reason);
