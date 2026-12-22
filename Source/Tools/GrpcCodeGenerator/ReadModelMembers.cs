// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;

namespace Cratis.Chronicle.Tools.GrpcCodeGenerator;

/// <summary>
/// Reads the members a read model declares for its generated message besides its constructor parameters.
/// </summary>
/// <remarks>
/// Both the interface and the implementation generator read them from here, so the message and its mapping agree.
/// </remarks>
public static class ReadModelMembers
{
    const string ContractMemberAttributeName = "ContractMemberAttribute";

    /// <summary>
    /// Gets the properties opted in with the contract member attribute, in declaration order.
    /// </summary>
    /// <param name="readModelType">The read model type.</param>
    /// <returns>The opted-in properties.</returns>
    public static IEnumerable<PropertyInfo> OptedInPropertiesOf(Type readModelType) =>
        readModelType
            .GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(property => property.CanRead && IsOptedIn(property))
            .OrderBy(property => property.MetadataToken);

    static bool IsOptedIn(PropertyInfo property) =>
        property.GetCustomAttributesData().Any(attribute =>
        {
            try
            {
                return attribute.AttributeType.Name == ContractMemberAttributeName;
            }
            catch (Exception)
            {
                // An unrelated attribute whose assembly the isolated context cannot resolve.
                return false;
            }
        });
}
