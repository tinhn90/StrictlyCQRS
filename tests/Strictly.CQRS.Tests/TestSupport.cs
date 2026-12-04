using Microsoft.Extensions.DependencyInjection;

namespace Strictly.CQRS.Tests;

/// <summary>Records what ran, in order.</summary>
public sealed class CallLog
{
    private readonly List<string> _entries = new();

    public IReadOnlyList<string> Entries
    {
        get { lock (_entries) return _entries.ToArray(); }
    }

    public void Add(string entry)
    {
        lock (_entries) _entries.Add(entry);
    }
}

internal static class TestHost
{
    /// <summary>Builds a provider that only scans the types nested in <paramref name="fixture"/>.</summary>
    public static ServiceProvider Build(Type fixture, Action<StrictlyCqrsOptions>? configure = null, Action<IServiceCollection>? services = null)
    {
        var collection = new ServiceCollection();
        collection.AddSingleton<CallLog>();
        collection.AddLogging();
        services?.Invoke(collection);
        collection.AddStrictlyCqrs(o =>
        {
            o.RegisterServicesFromAssembly(fixture.Assembly);
            o.TypeFilter = t => IsNestedIn(t, fixture);
            configure?.Invoke(o);
        });
        return collection.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    private static bool IsNestedIn(Type type, Type fixture)
    {
        for (var t = type.DeclaringType; t is not null; t = t.DeclaringType)
        {
            if (t == fixture) return true;
        }

        return false;
    }
}
