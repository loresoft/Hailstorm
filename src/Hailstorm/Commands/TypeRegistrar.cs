using Spectre.Console.Cli;

namespace Hailstorm.Commands;

/// <summary>
/// Resolves commands from the host services. Types that are not registered are created by Spectre.Console.Cli.
/// </summary>
/// <param name="services">The services of the host.</param>
internal sealed class TypeRegistrar(IServiceProvider services) : ITypeRegistrar, ITypeResolver
{
    /// <inheritdoc />
    public ITypeResolver Build() => this;

    /// <inheritdoc />
    public object? Resolve(Type? type) => type is null ? null : services.GetService(type);

    // not needed, all services are registered with the host
    public void Register(Type service, Type implementation) { }

    public void RegisterInstance(Type service, object implementation) { }

    public void RegisterLazy(Type service, Func<object> factory) { }
}
