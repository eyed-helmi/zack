using System;
using System.Linq;
using System.Reflection;

namespace Zack
{
    [AttributeUsage(AttributeTargets.Method)]
    class TestAttribute : Attribute { }

    static class Program
    {
        static int Main()
        {
            int failed = 0, total = 0;
            var tests = Assembly.GetExecutingAssembly().GetTypes()
                .SelectMany(t => t.GetMethods(BindingFlags.Static | BindingFlags.Public))
                .Where(m => m.GetCustomAttribute<TestAttribute>() != null);

            foreach (MethodInfo test in tests)
            {
                total++;
                try
                {
                    test.Invoke(null, null);
                }
                catch (TargetInvocationException e)
                {
                    failed++;
                    Console.WriteLine("FAIL " + test.DeclaringType.Name + "." + test.Name);
                    Console.WriteLine("     " + e.InnerException.Message.Replace("\n", "\n     "));
                }
            }

            Console.WriteLine("{0} tests, {1} failed", total, failed);
            return failed == 0 ? 0 : 1;
        }
    }

    static class Check
    {
        public static void Equal(object expected, object actual)
        {
            if (!Equals(expected, actual)) throw new Exception("expected:\n" + expected + "\nactual:\n" + actual);
        }

        public static void Throws<T>(Action action) where T : Exception
        {
            try { action(); }
            catch (T) { return; }
            throw new Exception("expected " + typeof(T).Name);
        }
    }
}
