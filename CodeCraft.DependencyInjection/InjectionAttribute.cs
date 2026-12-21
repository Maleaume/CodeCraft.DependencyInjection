using System;

namespace CodeCraft.DependencyInjection
{
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Parameter, AllowMultiple = false, Inherited = true)]
    public class InjectionAttribute(string name = "default", InjectionType injectionType = InjectionType.Registered) : Attribute
    {
        public string Name { get; } = name;
        public InjectionType InjectionType { get; } = injectionType;
    }

    /// <summary>
    /// Selects the constructor used by the container when a class has several of them.
    /// </summary>
    [AttributeUsage(AttributeTargets.Constructor, AllowMultiple = false, Inherited = false)]
    public sealed class InjectionConstructorAttribute : Attribute
    {
    }


    public enum InjectionType
    {
        NewInstance,
        Singleton,
        /// <summary>
        /// Uses the lifetime chosen at registration.
        /// </summary>
        Registered
    }
}
