using System;
using System.Linq;
using System.Reflection;

namespace TaskbarLogiBattery.Tests
{
    // Console test runner. test.bat compiles the app's sources together with this folder and runs the result;
    // the process exits with 1 when a test fails. Every static class in this namespace with a public static
    // All() method is a group of tests, so adding a file to this folder is enough.
    static class Runner
    {
        static int passed, failed;

        static int Main(string[] args)
        {
            try { Console.OutputEncoding = new System.Text.UTF8Encoding(false); }   // no byte order mark in the CI log
            catch (Exception) { }

            // "Tests.exe --<tool> <arguments>" runs a helper instead: a public static Tool(string[]) method of the
            // class named like the tool, e.g. --iconsheet out.png.
            if (args.Length > 0 && args[0].StartsWith("--")) return RunTool(args[0].Substring(2), args.Skip(1).ToArray());

            foreach (MethodInfo group in Methods("All").OrderBy(m => m.DeclaringType.Name)) group.Invoke(null, null);

            Console.WriteLine();
            Console.WriteLine(passed + " passed, " + failed + " failed, 0 skipped");
            return failed > 0 || passed == 0 ? 1 : 0;
        }

        static System.Collections.Generic.IEnumerable<MethodInfo> Methods(string name)
        {
            return typeof(Runner).Assembly.GetTypes()
                .Where(t => t.Namespace == typeof(Runner).Namespace && t != typeof(Runner))
                .Select(t => t.GetMethod(name, BindingFlags.Public | BindingFlags.Static))
                .Where(m => m != null);
        }

        static int RunTool(string tool, string[] arguments)
        {
            MethodInfo method = Methods("Tool").FirstOrDefault(m => string.Equals(m.DeclaringType.Name, tool, StringComparison.OrdinalIgnoreCase));
            if (method == null)
            {
                Console.WriteLine("Unknown tool: " + tool);
                return 2;
            }
            method.Invoke(null, new object[] { arguments });
            return 0;
        }

        public static void Test(string name, Action body)
        {
            try
            {
                body();
                passed++;
                Console.WriteLine("ok    " + name);
            }
            catch (Exception ex)
            {
                failed++;
                Console.WriteLine("FAIL  " + name + ": " + ex.Message);
            }
        }

        public static void Equal<T>(T expected, T actual, string what)
        {
            if (!Equals(expected, actual))
                throw new Exception(what + ": expected <" + expected + "> but was <" + actual + ">");
        }

        public static void True(bool condition, string what)
        {
            if (!condition) throw new Exception(what);
        }
    }
}
