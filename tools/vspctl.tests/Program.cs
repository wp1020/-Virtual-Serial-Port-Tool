namespace VspCtl;

internal static class Program
{
    private static int Main()
    {
        const string hardwareId = @"ROOT\VSPCTL_PORTA";
        const string portName = "COM10";
        const string friendlyName = "Virtual Serial Port (COM10)";
        const string description = "Virtual serial port endpoint COM10";

        Assert(
            DeviceNodeIdentity.Matches(
                hardwareId,
                portName,
                friendlyName,
                description,
                currentHardwareId: null,
                instanceId: @"ROOT\VSPCTL_PORTA\0000",
                currentPortName: null,
                currentFriendlyName: null,
                currentDescription: null),
            "A root-instance-only unknown device must match.");

        Assert(
            DeviceNodeIdentity.Matches(
                hardwareId,
                portName,
                friendlyName,
                description,
                currentHardwareId: null,
                instanceId: @"ROOT_VSPCTL_PORTA\0000",
                currentPortName: null,
                currentFriendlyName: null,
                currentDescription: null),
            "An underscore-normalized root instance must match.");

        Assert(
            !DeviceNodeIdentity.Matches(
                hardwareId,
                portName,
                friendlyName,
                description,
                currentHardwareId: null,
                instanceId: @"ROOT\UNRELATED_DEVICE\0000",
                currentPortName: "COM99",
                currentFriendlyName: "Other device",
                currentDescription: "Other description"),
            "An unrelated device must not match.");

        Console.WriteLine("PASS: Device-node identity matching");
        return 0;
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) {
            throw new InvalidOperationException(message);
        }
    }
}
