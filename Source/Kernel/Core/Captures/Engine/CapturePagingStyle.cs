// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.Engine;

/// <summary>
/// Represents how a capture finds the next page of an HTTP source.
/// </summary>
public enum CapturePagingStyle
{
    /// <summary>
    /// The source is read in one response.
    /// </summary>
    None = 0,

    /// <summary>
    /// The next page's URL is found at a path in the response, absolute or relative to the external service.
    /// </summary>
    Url = 1,

    /// <summary>
    /// A token for the next page is found at a path in the response and sent as a named query parameter.
    /// </summary>
    Token = 2,

    /// <summary>
    /// The next page's URL is the <c language="text">rel="next"</c> target of the <c language="text">Link</c> header.
    /// </summary>
    Link = 3
}
