namespace VspGui;

using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

internal sealed class SoftwareDeviceNodeManager
{
    private static readonly Guid PortsClassGuid = new("{4D36E978-E325-11CE-BFC1-08002BE10318}");
    private static readonly Guid DevicePropertySetGuid = new("A45C254E-DF1C-4EFD-8020-67D146A850E0");
    private static readonly Guid NamePropertySetGuid = new("B725F130-47EF-101A-A5F1-02608C9EEBAC");
    private const string EnumeratorName = "VspGui";
    private const string RootParentInstanceId = @"HTREE\ROOT\0";
    private const string Manufacturer = "Virtual Serial Port";

    public async Task RefreshPortNodesAsync(string portA, string portB, CancellationToken cancellationToken = default)
    {
        await CreateOrUpdatePortNodeAsync(
            instanceId: "PortA",
            hardwareId: "VSPGUI\\PORTA",
            portName: portA,
            location: "Virtual serial port pair endpoint A",
            cancellationToken).ConfigureAwait(false);

        await CreateOrUpdatePortNodeAsync(
            instanceId: "PortB",
            hardwareId: "VSPGUI\\PORTB",
            portName: portB,
            location: "Virtual serial port pair endpoint B",
            cancellationToken).ConfigureAwait(false);
    }

    private static async Task CreateOrUpdatePortNodeAsync(
        string instanceId,
        string hardwareId,
        string portName,
        string location,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        string friendlyName = $"Virtual Serial Port ({portName})";
        string description = $"Virtual serial port endpoint {portName}";
        string hardwareIds = hardwareId + "\0\0";

        SW_DEVICE_CREATE_INFO createInfo = new()
        {
            cbSize = (uint)Marshal.SizeOf<SW_DEVICE_CREATE_INFO>(),
            pszInstanceId = instanceId,
            pszzHardwareIds = hardwareIds,
            pszzCompatibleIds = null,
            pContainerId = IntPtr.Zero,
            CapabilityFlags = (uint)(SW_DEVICE_CAPABILITIES.SWDeviceCapabilitiesRemovable | SW_DEVICE_CAPABILITIES.SWDeviceCapabilitiesSilentInstall),
            pszDeviceDescription = description,
            pszDeviceLocation = location,
            pSecurityDescriptor = IntPtr.Zero
        };

        using PropertyList properties = new();
        properties.AddString(CreateDevicePropertyKey(9), "Ports");
        properties.AddGuid(CreateDevicePropertyKey(10), PortsClassGuid);
        properties.AddString(CreateDevicePropertyKey(13), Manufacturer);
        properties.AddString(CreateDevicePropertyKey(14), friendlyName);
        properties.AddString(CreateDevicePropertyKey(15), location);
        properties.AddString(CreateNamePropertyKey(10), friendlyName);

        TaskCompletionSource<string> completionSource = new(TaskCreationOptions.RunContinuationsAsynchronously);
        SwDeviceCreateCallback callback = null!;
        callback = (handle, createResult, context, deviceInstanceId) =>
        {
            GCHandle gcHandle = GCHandle.FromIntPtr(context);
            TaskCompletionSource<string> callbackCompletion = (TaskCompletionSource<string>)gcHandle.Target!;

            try {
                if (createResult < 0) {
                    callbackCompletion.TrySetException(new Win32Exception(createResult, $"SwDeviceCreate failed for {friendlyName}. HRESULT=0x{createResult:X8}"));
                    return;
                }

                callbackCompletion.TrySetResult(deviceInstanceId ?? string.Empty);
            } finally {
                gcHandle.Free();
            }
        };

        GCHandle completionHandle = GCHandle.Alloc(completionSource);
        IntPtr contextPointer = GCHandle.ToIntPtr(completionHandle);

        IntPtr deviceHandle = IntPtr.Zero;
        try {
            int hr = SwDeviceCreate(
                EnumeratorName,
                RootParentInstanceId,
                ref createInfo,
                (uint)properties.Count,
                properties.Buffer,
                callback,
                contextPointer,
                out deviceHandle);

            if (hr < 0) {
                completionHandle.Free();
                throw new Win32Exception(hr, $"SwDeviceCreate could not start for {friendlyName}. HRESULT=0x{hr:X8}");
            }

            using CancellationTokenRegistration registration = cancellationToken.Register(() => completionSource.TrySetCanceled(cancellationToken));
            await completionSource.Task.ConfigureAwait(false);

            hr = SwDeviceSetLifetime(deviceHandle, SW_DEVICE_LIFETIME.SWDeviceLifetimeParentPresent);
            if (hr < 0) {
                throw new Win32Exception(hr, $"SwDeviceSetLifetime failed for {friendlyName}. HRESULT=0x{hr:X8}");
            }
            GC.KeepAlive(callback);
            GC.KeepAlive(properties);
        } finally {
            if (deviceHandle != IntPtr.Zero && deviceHandle != new IntPtr(-1)) {
                SwDeviceClose(deviceHandle);
            }
        }
    }

    private static DEVPROPKEY CreateDevicePropertyKey(uint propertyId)
    {
        return new DEVPROPKEY
        {
            fmtid = DevicePropertySetGuid,
            pid = propertyId
        };
    }

    private static DEVPROPKEY CreateNamePropertyKey(uint propertyId)
    {
        return new DEVPROPKEY
        {
            fmtid = NamePropertySetGuid,
            pid = propertyId
        };
    }

    [DllImport("Cfgmgr32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SwDeviceCreate(
        string pszEnumeratorName,
        string pszParentDeviceInstance,
        ref SW_DEVICE_CREATE_INFO pCreateInfo,
        uint cPropertyCount,
        [In] DEVPROPERTY[]? pProperties,
        SwDeviceCreateCallback pCallback,
        IntPtr pContext,
        out IntPtr phSwDevice);

    [DllImport("Cfgmgr32.dll", ExactSpelling = true)]
    private static extern void SwDeviceClose(IntPtr hSwDevice);

    [DllImport("Cfgmgr32.dll", ExactSpelling = true)]
    private static extern int SwDeviceSetLifetime(IntPtr hSwDevice, SW_DEVICE_LIFETIME lifetime);

    [UnmanagedFunctionPointer(CallingConvention.Winapi, CharSet = CharSet.Unicode)]
    private delegate void SwDeviceCreateCallback(
        IntPtr hSwDevice,
        int createResult,
        IntPtr pContext,
        [MarshalAs(UnmanagedType.LPWStr)] string? pszDeviceInstanceId);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SW_DEVICE_CREATE_INFO
    {
        public uint cbSize;
        [MarshalAs(UnmanagedType.LPWStr)] public string pszInstanceId;
        [MarshalAs(UnmanagedType.LPWStr)] public string? pszzHardwareIds;
        [MarshalAs(UnmanagedType.LPWStr)] public string? pszzCompatibleIds;
        public IntPtr pContainerId;
        public uint CapabilityFlags;
        [MarshalAs(UnmanagedType.LPWStr)] public string? pszDeviceDescription;
        [MarshalAs(UnmanagedType.LPWStr)] public string? pszDeviceLocation;
        public IntPtr pSecurityDescriptor;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DEVPROPKEY
    {
        public Guid fmtid;
        public uint pid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DEVPROPERTY
    {
        public DEVPROPKEY CompKey;
        public uint Type;
        public uint BufferSize;
        public IntPtr Buffer;
    }

    [Flags]
    private enum SW_DEVICE_CAPABILITIES : uint
    {
        SWDeviceCapabilitiesNone = 0x00000000,
        SWDeviceCapabilitiesRemovable = 0x00000001,
        SWDeviceCapabilitiesSilentInstall = 0x00000002
    }

    private enum SW_DEVICE_LIFETIME
    {
        SWDeviceLifetimeHandle = 0,
        SWDeviceLifetimeParentPresent = 1
    }

    private sealed class PropertyList : IDisposable
    {
        private readonly List<DEVPROPERTY> properties = [];
        private readonly List<IntPtr> allocatedBuffers = [];

        public int Count => properties.Count;
        public DEVPROPERTY[] Buffer => [.. properties];

        public void AddString(DEVPROPKEY key, string value)
        {
            byte[] bytes = Encoding.Unicode.GetBytes(value + "\0");
            IntPtr buffer = Marshal.AllocHGlobal(bytes.Length);
            Marshal.Copy(bytes, 0, buffer, bytes.Length);
            allocatedBuffers.Add(buffer);
            properties.Add(new DEVPROPERTY
            {
                CompKey = key,
                Type = 0x00000012,
                BufferSize = (uint)bytes.Length,
                Buffer = buffer
            });
        }

        public void AddGuid(DEVPROPKEY key, Guid value)
        {
            IntPtr buffer = Marshal.AllocHGlobal(Marshal.SizeOf<Guid>());
            Marshal.StructureToPtr(value, buffer, fDeleteOld: false);
            allocatedBuffers.Add(buffer);
            properties.Add(new DEVPROPERTY
            {
                CompKey = key,
                Type = 0x0000000D,
                BufferSize = (uint)Marshal.SizeOf<Guid>(),
                Buffer = buffer
            });
        }

        public void Dispose()
        {
            foreach (IntPtr buffer in allocatedBuffers) {
                Marshal.FreeHGlobal(buffer);
            }

            allocatedBuffers.Clear();
            properties.Clear();
        }
    }
}
