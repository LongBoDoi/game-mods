using System;
using System.Collections.Generic;
using System.Linq;

namespace RelayCoop
{
    // A piece of co-op (players, movables, appliances, ...). Every non-abstract class implementing it is
    // created once at startup; Init() is where it registers its message handlers (Session.On) and
    // subscribes to Session events. All calls are wrapped so one module failing never stops the others.
    public interface IModule
    {
        void Init();
        void Update();
        void LateUpdate();
        void OnGUI();
    }

    public abstract class Module : IModule
    {
        public virtual void Init() { }
        public virtual void Update() { }
        public virtual void LateUpdate() { }
        public virtual void OnGUI() { }
    }

    internal static class Modules
    {
        private static readonly List<IModule> all = new List<IModule>();

        internal static void Init()
        {
            var types = typeof(Modules).Assembly.GetTypes()
                .Where(t => typeof(IModule).IsAssignableFrom(t) && !t.IsAbstract && !t.IsInterface)
                .OrderBy(t => t.FullName);
            foreach (var t in types)
            {
                try
                {
                    var m = (IModule)Activator.CreateInstance(t);
                    m.Init();
                    all.Add(m);
                }
                catch (Exception e) { Log.Error($"Module {t.Name} failed to start, that part of co-op is off: {e}"); }
            }
            Log.Info($"Modules: {string.Join(", ", all.Select(m => m.GetType().Name))}");
        }

        internal static T Get<T>() where T : class, IModule => all.OfType<T>().FirstOrDefault();

        internal static void Update() { foreach (var m in all) Guard.Run(m.GetType().Name + ".Update", m.Update); }
        internal static void LateUpdate() { foreach (var m in all) Guard.Run(m.GetType().Name + ".LateUpdate", m.LateUpdate); }
        internal static void OnGUI() { foreach (var m in all) Guard.Run(m.GetType().Name + ".OnGUI", m.OnGUI); }
    }
}
