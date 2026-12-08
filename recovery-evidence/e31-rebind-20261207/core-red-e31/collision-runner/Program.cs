using System;
using System.IO;
using System.Reflection;
internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length != 1) throw new ArgumentException("Expected the already built CoreVerification assembly path.");
        var assembly = Assembly.LoadFrom(Path.GetFullPath(args[0]));
        var test = assembly.GetType("WoodlandTokenCollisionTests", true);
        var method = test.GetMethod("Run", BindingFlags.Public | BindingFlags.Static);
        if (method == null) throw new MissingMethodException(test.FullName, "Run");
        int checks = 0;
        Action<bool, string> require = (passed, name) =>
        {
            checks++;
            if (!passed) throw new InvalidOperationException("FAIL " + name);
            Console.WriteLine("PASS " + name);
        };
        try
        {
            method.Invoke(null, new object[] { require });
            Console.WriteLine("COLLISION DIAGNOSTIC ALL PASS: " + checks + " assertions");
            return 0;
        }
        catch (TargetInvocationException error)
        {
            Console.Error.WriteLine(error.InnerException ?? error);
            Console.Error.WriteLine("COLLISION DIAGNOSTIC FAILED after " + checks + " attempted assertions");
            return 1;
        }
    }
}
