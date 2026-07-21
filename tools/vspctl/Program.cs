namespace VspCtl;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length == 0) {
            PrintUsage();
            return 2;
        }

        try {
            return args[0].ToLowerInvariant() switch {
                "status" => RunStatus(args),
                "enable" => RunSetEnabled(args, true),
                "disable" => RunSetEnabled(args, false),
                "sync-devnodes" => RunSyncDevNodes(args),
                "remove-devnodes" => RunRemoveDevNodes(args),
                "send" => RunSend(args),
                "read" => RunRead(args),
                "loopback-test" => RunLoopbackTest(args),
                _ => UnknownCommand(args[0]),
            };
        } catch (Exception ex) when (ex is InvalidOperationException || ex is TimeoutException || ex is UnauthorizedAccessException || ex is IOException || ex is System.ComponentModel.Win32Exception || ex is DllNotFoundException || ex is TypeLoadException) {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static int RunStatus(string[] args)
    {
        if (args.Length != 1) {
            PrintUsage();
            return 2;
        }

        Console.WriteLine(DriverStatusClient.QueryStatus());
        return 0;
    }

    private static int RunSetEnabled(string[] args, bool enabled)
    {
        if (args.Length != 1) {
            PrintUsage();
            return 2;
        }

        DriverStatusClient.SetEnabled(enabled);
        Console.WriteLine(enabled ? "Virtual serial port pair enabled." : "Virtual serial port pair disabled.");
        return 0;
    }

    private static int RunSend(string[] args)
    {
        if (args.Length != 3) {
            PrintUsage();
            return 2;
        }

        SerialPortTester.Send(args[1], args[2]);
        Console.WriteLine($"Sent {args[2].Length} character(s) to {args[1]}.");
        return 0;
    }

    private static int RunRead(string[] args)
    {
        if (args.Length != 2) {
            PrintUsage();
            return 2;
        }

        Console.WriteLine(SerialPortTester.Read(args[1]));
        return 0;
    }

    private static int RunSyncDevNodes(string[] args)
    {
        if (args.Length != 3) {
            PrintUsage();
            return 2;
        }

        new SoftwareDeviceNodeManager().RefreshPortNodes(args[1], args[2]);
        Console.WriteLine($"Refreshed Device Manager port nodes: {args[1]}, {args[2]}");
        return 0;
    }

    private static int RunRemoveDevNodes(string[] args)
    {
        if (args.Length != 3) {
            PrintUsage();
            return 2;
        }

        new SoftwareDeviceNodeManager().RemovePortNodes(args[1], args[2]);
        Console.WriteLine($"Removed Device Manager port nodes: {args[1]}, {args[2]}");
        return 0;
    }

    private static int RunLoopbackTest(string[] args)
    {
        if (args.Length != 3) {
            PrintUsage();
            return 2;
        }

        SerialPortTester.LoopbackTest(args[1], args[2]);
        Console.WriteLine("PASS");
        Console.WriteLine($"{args[1]} -> {args[2]}");
        Console.WriteLine($"{args[2]} -> {args[1]}");
        return 0;
    }

    private static int UnknownCommand(string command)
    {
        Console.Error.WriteLine($"Unknown command: {command}");
        PrintUsage();
        return 2;
    }

    private static void PrintUsage()
    {
        Console.Error.WriteLine("Usage:");
        Console.Error.WriteLine("  vspctl status");
        Console.Error.WriteLine("  vspctl enable");
        Console.Error.WriteLine("  vspctl disable");
        Console.Error.WriteLine("  vspctl sync-devnodes <portA> <portB>");
        Console.Error.WriteLine("  vspctl remove-devnodes <portA> <portB>");
        Console.Error.WriteLine("  vspctl send <port> <text>");
        Console.Error.WriteLine("  vspctl read <port>");
        Console.Error.WriteLine("  vspctl loopback-test <portA> <portB>");
    }
}
