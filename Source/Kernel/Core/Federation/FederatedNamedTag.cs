// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation;

/// <summary>
/// A named tag carried with an event over a federation link.
/// </summary>
/// <param name="Name">The name of the tag, such as <c language="text">audience</c>.</param>
/// <param name="Value">The opaque value of the tag.</param>
public record FederatedNamedTag(string Name, string Value);
