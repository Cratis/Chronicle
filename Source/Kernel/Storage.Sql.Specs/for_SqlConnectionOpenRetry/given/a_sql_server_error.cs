// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Microsoft.Data.SqlClient;

namespace Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.given;

public static class a_sql_server_error
{
    public static SqlException WithNumbers(params int[] numbers)
    {
        // SqlClient exposes no public constructor for a provider error.
        var errors = (SqlErrorCollection)Activator.CreateInstance(typeof(SqlErrorCollection), nonPublic: true)!;
        var constructor = typeof(SqlError).GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance).MinBy(ctor => ctor.GetParameters().Length)!;
        var add = typeof(SqlErrorCollection).GetMethod("Add", BindingFlags.NonPublic | BindingFlags.Instance)!;
        foreach (var number in numbers)
        {
            var arguments = constructor.GetParameters().Select((parameter, index) => Argument(parameter.ParameterType, index == 0 ? number : 0)).ToArray();
            add.Invoke(errors, [constructor.Invoke(arguments)]);
        }

        var create = typeof(SqlException).GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
            .Single(method => method.Name == "CreateException" && method.GetParameters().Length == 2);
        return (SqlException)create.Invoke(null, [errors, "16.0"])!;
    }

    static object? Argument(Type type, int number)
    {
        if (type == typeof(string)) return "connection open failed";
        if (type == typeof(int)) return number;
        return type.IsValueType ? Activator.CreateInstance(type) : null;
    }
}
