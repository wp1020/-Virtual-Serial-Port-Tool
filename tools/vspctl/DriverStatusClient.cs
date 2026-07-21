namespace VspCtl;

using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

internal static class DriverStatusClient
{
    private const string ControlDevicePath = @"\\.\VspControl";
    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint FileShareRead = 0x00000001;
    private const uint FileShareWrite = 0x00000002;
    private const uint OpenExisting = 3;
    private const uint FileAttributeNormal = 0x00000080;

    private const uint FileDeviceVsp = 0x8000;
    private const uint MethodBuffered = 0;
    private const uint FileReadData = 0x0001;
    private const uint FileWriteData = 0x0002;

    private static readonly uint IoctlVspQueryStatus = CtlCode(FileDeviceVsp, 0x802, MethodBuffered, FileReadData);
    private static readonly uint IoctlVspSetEnabled = CtlCode(FileDeviceVsp, 0x803, MethodBuffered, FileReadData | FileWriteData);

    public static string QueryStatus()
    {
        VspStatusInfo status = QueryStatusInfo();

        return string.Join(
            Environment.NewLine,
            "Virtual serial port status:",
            $"  Pair count: {status.PortPairCount}",
            $"  Enabled: {(status.Enabled == 0 ? "No" : "Yes")}",
            $"  {status.GetPortAName()} open: {(status.PortAOpen == 0 ? "No" : "Yes")}",
            $"  {status.GetPortBName()} open: {(status.PortBOpen == 0 ? "No" : "Yes")}",
            $"  {status.GetPortAName()} TX/RX: {status.PortATxBytes}/{status.PortARxBytes} bytes",
            $"  {status.GetPortBName()} TX/RX: {status.PortBTxBytes}/{status.PortBRxBytes} bytes",
            $"  Overflow count: {status.OverflowCount}"
        );
    }

    public static void SetEnabled(bool enabled)
    {
        using SafeFileHandle handle = OpenControlDevice();
        VspEnableInfo input = new() { Enabled = enabled ? 1U : 0U };
        SendStruct(handle, IoctlVspSetEnabled, input);
    }

    private static VspStatusInfo QueryStatusInfo()
    {
        using SafeFileHandle handle = OpenControlDevice();
        return ReceiveStruct<VspStatusInfo>(handle, IoctlVspQueryStatus);
    }

    private static SafeFileHandle OpenControlDevice()
    {
        SafeFileHandle handle = CreateFile(
            ControlDevicePath,
            GenericRead | GenericWrite,
            FileShareRead | FileShareWrite,
            IntPtr.Zero,
            OpenExisting,
            FileAttributeNormal,
            IntPtr.Zero
        );

        if (handle.IsInvalid) {
            throw new InvalidOperationException(
                $"Cannot open {ControlDevicePath}: {new Win32Exception(Marshal.GetLastWin32Error()).Message}"
            );
        }

        return handle;
    }

    private static T ReceiveStruct<T>(SafeFileHandle handle, uint ioctl) where T : struct
    {
        int size = Marshal.SizeOf<T>();
        byte[] output = new byte[size];

        if (!DeviceIoControl(handle, ioctl, null, 0, output, output.Length, out uint bytesReturned, IntPtr.Zero)) {
            throw new InvalidOperationException(new Win32Exception(Marshal.GetLastWin32Error()).Message);
        }

        if (bytesReturned < size) {
            throw new InvalidOperationException($"Device returned {bytesReturned} byte(s), expected {size}.");
        }

        GCHandle pinned = GCHandle.Alloc(output, GCHandleType.Pinned);
        try {
            return Marshal.PtrToStructure<T>(pinned.AddrOfPinnedObject());
        } finally {
            pinned.Free();
        }
    }

    private static void SendStruct<T>(SafeFileHandle handle, uint ioctl, T value) where T : struct
    {
        int size = Marshal.SizeOf<T>();
        byte[] input = new byte[size];
        IntPtr buffer = Marshal.AllocHGlobal(size);

        try {
            Marshal.StructureToPtr(value, buffer, false);
            Marshal.Copy(buffer, input, 0, size);

            if (!DeviceIoControl(handle, ioctl, input, input.Length, null, 0, out _, IntPtr.Zero)) {
                throw new InvalidOperationException(new Win32Exception(Marshal.GetLastWin32Error()).Message);
            }
        } finally {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static uint CtlCode(uint deviceType, uint function, uint method, uint access)
    {
        return (deviceType << 16) | (access << 14) | (function << 2) | method;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct VspStatusInfo
    {
        public uint PortPairCount;
        public uint Enabled;
        public uint PortAOpen;
        public uint PortBOpen;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 16)]
        public string PortAName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 16)]
        public string PortBName;
        public ulong PortATxBytes;
        public ulong PortARxBytes;
        public ulong PortBTxBytes;
        public ulong PortBRxBytes;
        public ulong OverflowCount;

        public readonly string GetPortAName()
        {
            return string.IsNullOrWhiteSpace(PortAName) ? "COM10" : PortAName;
        }

        public readonly string GetPortBName()
        {
            return string.IsNullOrWhiteSpace(PortBName) ? "COM11" : PortBName;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct VspEnableInfo
    {
        public uint Enabled;
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateFile(
        string fileName,
        uint desiredAccess,
        uint shareMode,
        IntPtr securityAttributes,
        uint creationDisposition,
        uint flagsAndAttributes,
        IntPtr templateFile
    );

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(
        SafeFileHandle device,
        uint ioControlCode,
        byte[]? inBuffer,
        int inBufferSize,
        byte[]? outBuffer,
        int outBufferSize,
        out uint bytesReturned,
        IntPtr overlapped
    );
}
