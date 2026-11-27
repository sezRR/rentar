using Microsoft.AspNetCore.Http;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Xunit;

namespace Rentar.ArchitectureTests;

/// <summary>
/// v2 answers with response records of its own, never with domain types, so changing an entity cannot change a v2 body
/// by accident. v1 still answers with entities, as it always has.
/// </summary>
public class V2ResponseTests
{
    public static TheoryData<string> PresentationAssemblies()
    {
        return new TheoryData<string>(RentarAssembly.All
            .Where(assembly => assembly is { IsModule: true, Layer: "Presentation" })
            .Select(assembly => assembly.Name));
    }

    [Theory]
    [MemberData(nameof(PresentationAssemblies))]
    public void V2Endpoints_AnswerWithoutDomainTypes(string assemblyName)
    {
        var handlers = RentarAssembly.Parse(assemblyName).Load().GetTypes()
            .Where(type => type.Namespace?.EndsWith(".Endpoints.V2", StringComparison.Ordinal) == true)
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Where(method => typeof(IResult).IsAssignableFrom(Unwrapped(method.ReturnType)));

        var leaks = handlers
            .SelectMany(handler => DomainTypesIn(Unwrapped(handler.ReturnType), [])
                .Select(type => $"{handler.DeclaringType!.Name}.{handler.Name} answers with {type.FullName}"))
            .Distinct();

        Assert.Empty(leaks);
    }

    private static Type Unwrapped(Type type)
    {
        return type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Task<>) ? type.GetGenericArguments()[0] : type;
    }

    /// <summary>
    /// The domain types a body of <paramref name="type"/> carries: the type itself, its type arguments, and for the
    /// solution's own types their properties, at any depth. Enums are written as names, so they may come from a domain.
    /// </summary>
    private static IEnumerable<Type> DomainTypesIn(Type type, HashSet<Type> seen)
    {
        if (type.IsEnum || !seen.Add(type))
        {
            return [];
        }

        if (type.IsArray)
        {
            return DomainTypesIn(type.GetElementType()!, seen);
        }

        var assembly = type.Assembly.GetName().Name!;
        if (!assembly.StartsWith("Rentar.", StringComparison.Ordinal))
        {
            return type.GetGenericArguments().SelectMany(argument => DomainTypesIn(argument, seen)).ToList();
        }

        if (RentarAssembly.Parse(assembly).Layer == "Domain")
        {
            return [type];
        }

        return type.GetGenericArguments()
            .Concat(type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(property => property.PropertyType))
            .SelectMany(member => DomainTypesIn(member, seen))
            .ToList();
    }
}
