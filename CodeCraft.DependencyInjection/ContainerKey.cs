using System;

namespace CodeCraft.DependencyInjection
{
    public record struct ContainerKey
    {
        public Type InterfaceType { get; set; }
        public string Name { get; set; }
    }
}
