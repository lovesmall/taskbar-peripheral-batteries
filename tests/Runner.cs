using System;

namespace TaskbarLogiBattery.Tests
{
    // Console test runner. test.bat compiles the app's sources together with this folder and runs the result;
    // the process exits with 1 when a test fails.
    static class Runner
    {
        static int passed, failed;

        static int Main(string[] args)
        {
            try { Console.OutputEncoding = new System.Text.UTF8Encoding(false); }   // no byte order mark in the CI log
            catch (Exception) { }

            if (args.Length == 2 && args[0] == "--sheet")
            {
                IconSheet.Save(args[1]);
                return 0;
            }

            LanguageTests.All();
            DeviceIconTests.All();
            XInputTests.All();
            RenameTests.All();
            HidppTests.All();
            ProbeTests.All();

            Console.WriteLine();
            Console.WriteLine(passed + " passed, " + failed + " failed, 0 skipped");
            return failed > 0 ? 1 : 0;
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
