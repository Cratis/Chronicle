// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server.Authentication;

/// <summary>
/// Why authentication refused a gRPC call.
/// </summary>
internal enum AuthenticationRefusalReason
{
    /// <summary>The call carried no access token.</summary>
    TokenMissing = 0,

    /// <summary>The access token has expired.</summary>
    TokenExpired = 1,

    /// <summary>The authority could not validate the access token.</summary>
    TokenInvalid = 2,

    /// <summary>The authority could not be reached.</summary>
    AuthorityUnreachable = 3,

    /// <summary>The refusal could not be classified.</summary>
    Unclassified = 4
}
