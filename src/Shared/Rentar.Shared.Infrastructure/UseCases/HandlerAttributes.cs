using Autofac.Features.Decorators;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Rentar.Shared.Infrastructure.UseCases;

/// <summary>
/// Reads the attributes on the <c>HandleAsync</c> of the handler a decorator wraps: the handler class itself, not a
/// decorator applied before.
/// </summary>
internal static class HandlerAttributes
{
    public static IReadOnlyList<T> Of<T>(IDecoratorContext context) where T : Attribute
    {
        return Of<T>(context.ImplementationType);
    }

    public static IReadOnlyList<T> Of<T>(Type handlerType) where T : Attribute
    {
        // Each handler implements one handler interface, so it has one public HandleAsync.
        return handlerType.GetMethod("HandleAsync")?.GetCustomAttributes<T>(inherit: false).ToList() ?? [];
    }

    public static bool Has<T>(IDecoratorContext context) where T : Attribute
    {
        return Of<T>(context).Count > 0;
    }
}
