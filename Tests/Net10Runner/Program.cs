using System;
using System.Diagnostics;
using System.Reflection;
using nanoFramework.TestFramework;

internal static class Program
{
    private static string FirstFrame(Exception e)
    {
        foreach (string line in (e.StackTrace ?? "").Split('\n'))
        {
            if (line.Contains("Tests.") && !line.Contains("Shim")) return line.Trim();
        }

        return "";
    }

    private static int Main(string[] args)
    {
        int failed = 0;
        string filter = args.Length > 0 ? args[0] : null;

        foreach (Type type in typeof(Program).Assembly.GetTypes())
        {
            if (type.GetCustomAttribute<TestClassAttribute>() == null)
            {
                continue;
            }

            foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (method.GetCustomAttribute<TestMethodAttribute>() == null)
                {
                    continue;
                }

                string name = type.FullName + "." + method.Name + ".0";

                if (filter != null && !name.Contains(filter))
                {
                    continue;
                }

                try
                {
                    object instance = Activator.CreateInstance(type);

                    foreach (MethodInfo setup in type.GetMethods())
                    {
                        if (setup.GetCustomAttribute<SetupAttribute>() != null) setup.Invoke(instance, null);
                    }

                    Stopwatch watch = Stopwatch.StartNew();
                    method.Invoke(instance, null);

                    foreach (MethodInfo cleanup in type.GetMethods())
                    {
                        if (cleanup.GetCustomAttribute<CleanupAttribute>() != null) cleanup.Invoke(instance, null);
                    }

                    Console.WriteLine("Test passed," + name + "," + watch.ElapsedTicks);
                }
                catch (Exception e)
                {
                    failed++;
                    Exception inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                    Console.WriteLine("Test failed," + name + "," + inner.GetType().Name + ": " + inner.Message + " @ " + FirstFrame(inner));
                }
            }
        }

        Console.WriteLine("Done. failed=" + failed);
        Environment.Exit(failed);
        return failed;
    }
}
