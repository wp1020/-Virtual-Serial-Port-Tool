namespace VspCtl;

internal static class DeviceNodeIdentity
{
    private const string FriendlyNamePrefix = "Virtual Serial Port (";
    private const string DescriptionPrefix = "Virtual serial port endpoint ";

    public static bool Matches(
        string hardwareId,
        string portName,
        string friendlyName,
        string description,
        string? currentHardwareId,
        string? instanceId,
        string? currentPortName,
        string? currentFriendlyName,
        string? currentDescription)
    {
        bool hardwareMatches = string.Equals(currentHardwareId, hardwareId, StringComparison.OrdinalIgnoreCase);
        bool instanceMatches =
            instanceId?.IndexOf(hardwareId, StringComparison.OrdinalIgnoreCase) >= 0 ||
            instanceId?.IndexOf(hardwareId.Replace('\\', '_'), StringComparison.OrdinalIgnoreCase) >= 0;
        bool identityMatches =
            string.Equals(currentFriendlyName, friendlyName, StringComparison.OrdinalIgnoreCase) ||
            (string.Equals(currentPortName, portName, StringComparison.OrdinalIgnoreCase) &&
             string.Equals(currentDescription, description, StringComparison.OrdinalIgnoreCase)) ||
            (string.Equals(currentPortName, portName, StringComparison.OrdinalIgnoreCase) &&
             currentFriendlyName?.StartsWith(FriendlyNamePrefix, StringComparison.OrdinalIgnoreCase) == true) ||
            (string.Equals(currentPortName, portName, StringComparison.OrdinalIgnoreCase) &&
             currentDescription?.StartsWith(DescriptionPrefix, StringComparison.OrdinalIgnoreCase) == true);

        return hardwareMatches || instanceMatches || identityMatches;
    }
}
