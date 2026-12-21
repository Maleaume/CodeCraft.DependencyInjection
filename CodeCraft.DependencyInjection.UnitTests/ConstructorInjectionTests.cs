namespace CodeCraft.DependencyInjection.UnitTests
{
    [TestClass]
    public class ConstructorInjectionTests
    {
        public interface ILog { }
        public class FileLog : ILog { }
        public class DbLog : ILog { }

        public interface IService { ILog File { get; } ILog Db { get; } int Retries { get; } }

        public class Service(
            [Injection("ctor-file", InjectionType.Singleton)] ILog file,
            [Injection("ctor-db")] ILog db,
            int retries = 3) : IService
        {
            public ILog File => file;
            public ILog Db => db;
            public int Retries => retries;
        }

        public class TwoConstructors
        {
            public bool Injected { get; }
            public TwoConstructors() { }
            public TwoConstructors([Injection("ctor-db")] ILog log) => Injected = true;
        }

        public class Marked
        {
            public ILog Log { get; }
            public Marked() { }
            [InjectionConstructor]
            public Marked([Injection("ctor-db")] ILog log) => Log = log;
        }

        public class Ambiguous
        {
            public Ambiguous(ILog a) { }
            public Ambiguous(ILog a, ILog b) { }
        }

        public interface IFirst { }
        public interface ISecond { }
        public class First(ISecond second) : IFirst { }
        public class Second(IFirst first) : ISecond { }

        public interface IClock { }
        public class Clock : IClock { }
        public class NeedsClock(IClock clock) { public IClock Clock => clock; }
        public class NeedsNewClock([Injection(injectionType: InjectionType.NewInstance)] IClock clock) { public IClock Clock => clock; }

        [TestMethod]
        public void NoAttributeFollowsRegisteredLifetime()
        {
            IoC.Instance.RegisterSingleton<IClock, Clock>();
            var shared = IoC.Instance.Resolve<IClock>();
            Assert.AreSame(shared, IoC.Instance.Resolve<NeedsClock>().Clock);
            Assert.AreNotSame(shared, IoC.Instance.Resolve<NeedsNewClock>().Clock);

            IoC.Instance.RegisterType<IClock, Clock>();
            Assert.AreNotSame(IoC.Instance.Resolve<NeedsClock>().Clock, IoC.Instance.Resolve<NeedsClock>().Clock);
        }

        [TestMethod]
        public void RegisteredInstanceIsInjected()
        {
            var clock = new Clock();
            IoC.Instance.RegisterInstance<IClock>(clock);
            Assert.AreSame(clock, IoC.Instance.Resolve<NeedsClock>().Clock);
        }

        private static void RegisterLogs()
        {
            IoC.Instance.RegisterType<ILog, FileLog>("ctor-file");
            IoC.Instance.RegisterType<ILog, DbLog>("ctor-db");
        }

        [TestMethod]
        public void KeySelectsImplementationAndLifetime()
        {
            RegisterLogs();
            IoC.Instance.RegisterType<IService, Service>();

            var service = IoC.Instance.ResolveNewInstance<IService>();

            Assert.AreSame(IoC.Instance.Resolve<ILog>("ctor-file"), service.File);
            Assert.AreNotSame(IoC.Instance.Resolve<ILog>("ctor-db"), service.Db);
            Assert.AreEqual(3, service.Retries);
        }

        [TestMethod]
        public void ParameterlessConstructorStillWins()
            => Assert.IsFalse(IoC.Instance.Resolve<TwoConstructors>().Injected);

        [TestMethod]
        public void MarkedConstructorWins()
        {
            RegisterLogs();
            Assert.IsNotNull(IoC.Instance.Resolve<Marked>().Log);
        }

        [TestMethod]
        public void AmbiguousConstructorsThrow()
            => Assert.ThrowsExactly<IocException>(() => IoC.Instance.Resolve<Ambiguous>());

        [TestMethod]
        public void CircularDependencyThrows()
        {
            IoC.Instance.RegisterType<IFirst, First>();
            IoC.Instance.RegisterType<ISecond, Second>();
            Assert.ThrowsExactly<IocException>(() => IoC.Instance.ResolveNewInstance<IFirst>());
        }
    }
}
