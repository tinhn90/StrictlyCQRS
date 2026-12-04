using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Strictly.CQRS.Internal;

internal static class HandlerScanner
{
    public static void Register(IServiceCollection services, StrictlyCqrsRegistry registry, StrictlyCqrsOptions options)
    {
        var errors = new List<string>();
        var requestTypes = new List<Type>();

        foreach (var assembly in options.Assemblies)
        {
            foreach (var type in GetLoadableTypes(assembly))
            {
                if (type.IsAbstract || type.IsInterface || type.ContainsGenericParameters) continue;
                if (options.TypeFilter is not null && !options.TypeFilter(type)) continue;

                if (typeof(IBaseRequest).IsAssignableFrom(type)) requestTypes.Add(type);
                if (type.IsClass) RegisterHandler(services, registry, options.HandlerLifetime, type, errors);
            }
        }

        if (options.ValidateHandlers)
        {
            foreach (var requestType in requestTypes)
            {
                if (!RequestKind.TryResolve(requestType, out var kind, out var error))
                {
                    errors.Add(error!);
                    continue;
                }

                var handlerInterface = kind.HandlerInterface(requestType);
                if (!registry.RequestHandlers.ContainsKey(requestType) && !services.Any(d => d.ServiceType == handlerInterface))
                {
                    errors.Add($"{requestType} has no handler. Add a class implementing {Describe(handlerInterface)}.");
                }
            }
        }

        if (errors.Count > 0)
        {
            throw new InvalidOperationException(
                "Strictly.CQRS registration failed:" + Environment.NewLine + string.Join(Environment.NewLine, errors.Distinct().Select(e => " - " + e)));
        }
    }

    private static void RegisterHandler(IServiceCollection services, StrictlyCqrsRegistry registry, ServiceLifetime lifetime, Type type, List<string> errors)
    {
        foreach (var iface in type.GetInterfaces())
        {
            if (!iface.IsGenericType) continue;
            var definition = iface.GetGenericTypeDefinition();

            if (definition == typeof(ICommandHandler<>) || definition == typeof(ICommandHandler<,>) || definition == typeof(IQueryHandler<,>))
            {
                var requestType = iface.GetGenericArguments()[0];
                if (registry.RequestHandlers.TryGetValue(requestType, out var existing))
                {
                    if (existing != type)
                    {
                        errors.Add($"{requestType} has more than one handler: {existing} and {type}. A command or query must have exactly one handler.");
                    }

                    continue;
                }

                registry.RequestHandlers[requestType] = type;
                services.Add(new ServiceDescriptor(iface, type, lifetime));
            }
            else if (definition == typeof(INotificationHandler<>))
            {
                services.TryAddEnumerable(new ServiceDescriptor(iface, type, lifetime));
            }
        }
    }

    private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.Where(t => t is not null)!;
        }
    }

    private static string Describe(Type type) =>
        type.IsGenericType
            ? $"{type.Name[..type.Name.IndexOf('`')]}<{string.Join(", ", type.GetGenericArguments().Select(Describe))}>"
            : type.Name;
}
