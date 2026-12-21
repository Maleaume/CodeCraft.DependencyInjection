using CodeCraft.DependencyInjection.Relfection;
using CodeCraft.DependencyInjection.Validator;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace CodeCraft.DependencyInjection
{
    public class IoC : Singleton<IoC>
    {
        private readonly IConsistencyValidator ConcistencyValidator = new ConsistencyValidator();
        private readonly IoCContainer LazyImplementations = new IoCContainer();
        private readonly IInjectedMemberService InjectedMemberService = new InjectedMembersService();

        // Keys registered as singleton. Any other key gives a new instance on injection.
        private readonly ConcurrentDictionary<ContainerKey, bool> SingletonKeys = new ConcurrentDictionary<ContainerKey, bool>();

        [ThreadStatic]
        private static HashSet<Type> resolving;

        public bool IsRegister<Interface>(string name = "default")
        {
            var registerKey = GenerateRegisterKey<Interface>(name);
            return LazyImplementations.IsRegistered(registerKey);
        }

        private ContainerKey GenerateRegisterKey<Interface>(string name)
           => GenerateRegisterKey(typeof(Interface), name);

        private ContainerKey GenerateRegisterKey(Type interfaceType, string name)
            => new ContainerKey
            {
                InterfaceType = interfaceType,
                Name = name
            };

        public void RegisterSingleton<Interface, Implementation>(string name = "default")
            where Interface : class
            where Implementation : class
        {
            RegisterType<Interface, Implementation>(name);
            SingletonKeys[GenerateRegisterKey<Interface>(name)] = true;
        }

        public void RegisterType<Interface, Implementation>(string name = "default")
            where Interface : class
            where Implementation : class
        {
            if (!ConcistencyValidator.CheckConsistency<Interface, Implementation>()) throw new TypeAccessException();

            var registerKey = GenerateRegisterKey<Interface>(name);
            LazyImplementations[registerKey] = (typeof(Implementation), CreateLazyInstance<Interface>(name));
            SingletonKeys.TryRemove(registerKey, out _);
        }

        private Lazy<object> CreateLazyInstance<Interface>(string name)
            => new Lazy<object>(() => ResolveNewInstance<Interface>(name));

        public T Resolve<T>(string name = "default")
            => typeof(T).IsInterface ? (T)Resolve(GenerateRegisterKey<T>(name)) : (T)Instanciate(typeof(T));


        private object Resolve(ContainerKey registerKey) => LazyImplementations[registerKey].LazyInstance.Value;

        private T Instanciate<T>(string name) => (T)Instanciate(GenerateRegisterKey<T>(name));

        private object Instanciate(ContainerKey registerKey)
        {
            try
            {
                var implementation = LazyImplementations[registerKey].ImplementationType;
                return Instanciate(implementation);
            }
            catch (KeyNotFoundException ex)
            {
                throw new IocException($"the key: {registerKey.InterfaceType.Name}(\"{registerKey.Name}\") does not exist in  container.", ex);
            }
        }

        private object Instanciate(Type implementation)
        {
            var instance = Construct(implementation);
            // Dependencies By Injection.
            ResolveDependencies(implementation, () =>
            {
                SetInjectedFields(instance, implementation);
                SetInjectedProperties(instance, implementation);
                return instance;
            });
            return instance;
        }

        private object Construct(Type implementation)
        {
            var constructor = SelectConstructor(implementation);
            if (constructor == null || constructor.GetParameters().Length == 0)
                return Activator.CreateInstance(implementation);

            var arguments = ResolveDependencies(implementation,
                () => constructor.GetParameters().Select(ResolveParameter).ToArray());
            return constructor.Invoke(arguments);
        }

        /// <summary>
        /// Order: [InjectionConstructor], then the parameterless one (previous behavior),
        /// then the only public constructor.
        /// </summary>
        private static ConstructorInfo SelectConstructor(Type implementation)
        {
            var constructors = implementation.GetConstructors();

            var marked = constructors.Where(c => c.IsDefined(typeof(InjectionConstructorAttribute), false)).ToArray();
            if (marked.Length > 1)
                throw new IocException($"{implementation.FullName} has several [InjectionConstructor] constructors.");
            if (marked.Length == 1) return marked[0];

            var parameterless = constructors.FirstOrDefault(c => c.GetParameters().Length == 0);
            if (parameterless != null || implementation.IsValueType) return parameterless;

            if (constructors.Length == 1) return constructors[0];

            throw new IocException(constructors.Length == 0
                ? $"{implementation.FullName} has no public constructor."
                : $"{implementation.FullName} has several constructors: mark one with [InjectionConstructor].");
        }

        private object ResolveParameter(ParameterInfo parameter)
        {
            var attribute = parameter.GetCustomAttribute<InjectionAttribute>() ?? new InjectionAttribute();
            var key = GenerateRegisterKey(parameter.ParameterType, attribute.Name);

            // An optional parameter keeps its default value when nothing is registered for it.
            if (parameter.HasDefaultValue && !LazyImplementations.IsRegistered(key))
                return parameter.DefaultValue;

            if (!parameter.ParameterType.IsInterface)
                throw new IocException($"Cannot inject parameter '{parameter.Name}' of {parameter.Member.DeclaringType.FullName}: {parameter.ParameterType.Name} is not an interface.");

            return Resolve(attribute.InjectionType, key);
        }

        /// <summary>
        /// Fails with a readable exception on circular dependencies, instead of a StackOverflow.
        /// </summary>
        private static TResult ResolveDependencies<TResult>(Type implementation, Func<TResult> resolve)
        {
            if (resolving == null) resolving = new HashSet<Type>();
            if (!resolving.Add(implementation))
                throw new IocException($"Circular dependency detected on {implementation.FullName}.");
            try
            {
                return resolve();
            }
            finally
            {
                resolving.Remove(implementation);
            }
        }

        private object Resolve(InjectionType injectionType, ContainerKey key)
        {
            switch (injectionType)
            {
                case InjectionType.Singleton: return Resolve(key);
                case InjectionType.NewInstance: return ResolveNewInstance(key);
                case InjectionType.Registered:
                    return SingletonKeys.ContainsKey(key) ? Resolve(key) : ResolveNewInstance(key);
                default: throw new ArgumentException();
            }
        }

        public void ReplaceByNewInstance<T>(string name = "default") => ReplaceByNewInstance<T>(GenerateRegisterKey<T>(name));

        private void ReplaceByNewInstance<T>(ContainerKey registerKey)
        {
            RegisterInstance((T)ResolveNewInstance(registerKey), registerKey);
        }

        public T ResolveNewInstance<T>(string name = "default") => (T)ResolveNewInstance(GenerateRegisterKey<T>(name));

        private object ResolveNewInstance(ContainerKey registerKey)
        {
            // Instanciate already injects fields and properties.
            return Instanciate(registerKey);
        }

        void SetInjectedFields(object instance, Type implementation)
        {
            foreach (var kp in InjectedMemberService.GetInjectedFields(implementation))
            {
                var registerParamKey = GenerateRegisterKey(kp.MembersInfos.FieldType, kp.InjectionAttribute.Name);
                var value = Resolve(kp.InjectionAttribute.InjectionType, registerParamKey);
                kp.MembersInfos.SetValue(instance, value);
            }
        }

        void SetInjectedProperties(object instance, Type implementation)
        {
            foreach (var kp in InjectedMemberService.GetInjectedProperties(implementation))
            {
                var registerParamKey = GenerateRegisterKey(kp.MembersInfos.PropertyType, kp.InjectionAttribute.Name);
                var value = Resolve(kp.InjectionAttribute.InjectionType, registerParamKey);
                kp.MembersInfos.SetValue(instance, value);
            }
        }

        public void RegisterInstance<Interface>(Interface implementation, string name = "default")
        {
            if (Equals(implementation, default(Interface))) throw new ArgumentNullException("implementation", "Implementation cannot be null");
            var registerKey = GenerateRegisterKey<Interface>(name);
            RegisterInstance(implementation, registerKey);
            SingletonKeys[registerKey] = true;
        }

        private void RegisterInstance<Interface>(Interface implementation, ContainerKey registerKey)
        {
            LazyImplementations[registerKey] = (implementation.GetType(), new Lazy<object>(() => implementation));
        }

        public void RemoveInstance<Interface>(string name = "default")
        {
            RemoveInstance(GenerateRegisterKey<Interface>(name));
        }

        private void RemoveInstance(ContainerKey registerKey)
        {
            LazyImplementations.Remove(registerKey);
            SingletonKeys.TryRemove(registerKey, out _);
        }
    }
}
