// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server.Authentication;

/// <summary>
/// Carries the reason a token was refused from the validation that knows it to the handler that logs it, for the length of one request.
/// </summary>
internal static class RefusedCallCapture
{
    const string Key = "Cratis.Chronicle.RefusedCall";

    /// <summary>
    /// Records why the token of the request was refused. The first reason recorded wins.
    /// </summary>
    /// <param name="context">The <see cref="HttpContext"/> of the request.</param>
    /// <param name="reason">The reason, one of <see cref="RefusedCallReasons"/>.</param>
    /// <param name="detail">A detail that is a type or an error code, never a message or a value from the request.</param>
    internal static void Record(HttpContext context, string reason, string detail) =>
        context.Items.TryAdd(Key, (reason, detail));

    /// <summary>
    /// Gets the reason recorded for the request.
    /// </summary>
    /// <param name="context">The <see cref="HttpContext"/> of the request.</param>
    /// <returns>The reason and detail, or null when none was recorded.</returns>
    internal static (string Reason, string Detail)? Recorded(HttpContext context) =>
        context.Items.TryGetValue(Key, out var value) && value is (string reason, string detail) ? (reason, detail) : null;
}
