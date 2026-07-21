namespace VspGui;

public sealed record DriverStatusSnapshot(
    bool IsConnected,
    bool IsEnabled,
    string PortAName,
    string PortBName,
    bool PortAOpen,
    bool PortBOpen,
    ulong PortATxBytes,
    ulong PortARxBytes,
    ulong PortBTxBytes,
    ulong PortBRxBytes,
    ulong OverflowCount,
    string? ErrorMessage
);
