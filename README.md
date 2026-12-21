# CodeCraft.DependencyInjection

A lightweight Inversion of Control container for .NET, with singleton, multiton and new-instance lifetimes, and constructor, property and field injection.

## Installation

```shell
dotnet add package CodeCraft_DependencyInjection
```

Targets .NET 11.

## Quick start

```csharp
using CodeCraft.DependencyInjection;

public interface ILogger { void Log(string message); }

public class ConsoleLogger : ILogger
{
    public void Log(string message) => Console.WriteLine(message);
}

public interface IMyService { void Run(); }

public class MyService(ILogger logger) : IMyService
{
    public void Run() => logger.Log("Running");
}
```

```csharp
var ioc = IoC.Instance;
ioc.RegisterSingleton<ILogger, ConsoleLogger>();
ioc.RegisterType<IMyService, MyService>();

ioc.Resolve<IMyService>().Run();
```

## Registration

| Registered with | `Resolve` | `ResolveNewInstance` | Injection (no explicit `InjectionType`) |
|---|---|---|---|
| `RegisterType<TInterface, TImplementation>(name)` | same cached instance | new instance | new instance |
| `RegisterSingleton<TInterface, TImplementation>(name)` | same cached instance | new instance | same cached instance |
| `RegisterInstance<TInterface>(instance, name)` | your instance | new object of the same class | your instance |

With `RegisterType`, the first `Resolve<TInterface>(name)` creates the instance and every later call returns that same one. Call `ResolveNewInstance<TInterface>(name)` when you need a new one.

`name` is optional and defaults to `"default"`. Registering the same interface and name again replaces the previous registration.

## Multiton

Register several keys for one interface, then select one with `[Injection]`:

```csharp
ioc.RegisterSingleton<ILogger, FileLogger>("audit");
ioc.RegisterSingleton<ILogger, ConsoleLogger>("debug");

public class AuditService([Injection("audit")] ILogger logger) { }
```

## Injection

A constructor parameter without an attribute uses the `"default"` key and the registered lifetime. To force a lifetime:

```csharp
public class Worker([Injection("audit", InjectionType.NewInstance)] ILogger logger) { }
```

Properties and fields are injected only when marked, including private ones and those of base classes:

```csharp
public class Job
{
    [Injection]
    private readonly ILogger logger;

    [Injection("audit")]
    public ILogger Audit { get; private set; }
}
```

An optional constructor parameter keeps its default value when nothing is registered for it.

### Constructor selection

1. The constructor marked `[InjectionConstructor]`.
2. Otherwise, the parameterless constructor.
3. Otherwise, the only public constructor.
4. Otherwise, an `IocException` is thrown.

## Resolving concrete classes

`Resolve<TClass>()` on a concrete class returns a new instance each time, with its dependencies injected.

## Managing registrations

- `IsRegister<TInterface>(name)` tells whether a key is registered.
- `ReplaceByNewInstance<TInterface>(name)` replaces the cached instance.
- `RemoveInstance<TInterface>(name)` removes the registration.

When a cached instance is replaced or removed, it is disposed if it implements `IDisposable`. Instances returned by `ResolveNewInstance` or injected as new instances are yours to dispose.

## Errors

- `IocException`: unknown key, ambiguous constructor or circular dependency.
- `InvalidOperationException`: circular dependency between singletons only.
- `TypeAccessException`: invalid registration.

## Upgrading

A property or field marked `[Injection]` whose key was filled with `RegisterInstance` now receives that instance. Use `InjectionType.NewInstance` to get a new object as before.

## License

MIT. See `LICENSE.md`.