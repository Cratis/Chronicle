// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Imports;

/// <summary>The basis for the kernel's scoped append admission when closing an import.</summary>
public enum ImportAdmission
{
    /// <summary>An explicit store grant that must still hold at append time.</summary>
    ExplicitGrant = 0,

    /// <summary>An external administrator validated at admission.</summary>
    Administrator = 1,

    /// <summary>A trusted in-process caller validated at admission.</summary>
    TrustedInProcess = 2
}
