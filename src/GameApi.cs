using System;
using System.Collections.Generic;
using System.Reflection;

namespace DQ8MRSaveManager
{
    // The game's types live in Assembly-CSharp, which the mod does not reference at build time.
    // Reaching them by name keeps the mod loading even if a game or toolkit update moves something;
    // a missing piece just logs a warning instead of crashing.
    internal static class GameApi
    {
        private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        private static readonly Dictionary<string, Type> types = new Dictionary<string, Type>();

        // Nested types use '+', for example "StorageAccessor+SaveFileHeader".
        public static Type Find(string name)
        {
            Type found;
            if (types.TryGetValue(name, out found)) return found;
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                string asmName = asm.GetName().Name;
                if (asmName != "Assembly-CSharp" && asmName != "Assembly-CSharp-firstpass") continue;
                found = asm.GetType(name);
                if (found != null) break;
            }
            types[name] = found;
            return found;
        }

        public static object Invoke(object target, Type type, string name, params object[] args)
        {
            Type start = target != null ? target.GetType() : type;
            if (start == null) throw new MissingMethodException("(missing type)." + name);
            for (Type t = start; t != null; t = t.BaseType)
            {
                foreach (MethodInfo m in t.GetMethods(All))
                {
                    if (m.Name != name || m.GetParameters().Length != args.Length) continue;
                    return m.Invoke(m.IsStatic ? null : target, args);
                }
            }
            throw new MissingMethodException(start.Name + "." + name);
        }

        public static object Get(object target, Type type, string name)
        {
            Type start = target != null ? target.GetType() : type;
            if (start == null) throw new MissingFieldException("(missing type)", name);
            for (Type t = start; t != null; t = t.BaseType)
            {
                FieldInfo f = t.GetField(name, All);
                if (f != null) return f.GetValue(f.IsStatic ? null : target);
                PropertyInfo p = t.GetProperty(name, All);
                if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(p.GetGetMethod(true).IsStatic ? null : target, null);
            }
            throw new MissingFieldException(start.Name, name);
        }

        // Runs a read and turns any failure into a short "?(Reason)" so one bad value never stops a log line.
        public static string Safe(Func<object> read)
        {
            try
            {
                object value = read();
                return value == null ? "null" : value.ToString();
            }
            catch (Exception e)
            {
                Exception inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                return "?(" + inner.GetType().Name + ")";
            }
        }
    }
}
