namespace VspCtl;

using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

internal sealed class SoftwareDeviceNodeManager
{
    private static readonly Guid PortsClassGuid = new("{4D36E978-E325-11CE-BFC1-08002BE10318}");
    private const string PortsClassName = "Ports";

    public void RefreshPortNodes(string portA, string portB)
    {
        using DeviceInfoSet deviceInfoSet = DeviceInfoSet.Open(PortsClassGuid);
        EnsurePortNode(deviceInfoSet, "ROOT\\VSPCTL_PORTA", portA, "Virtual serial port pair endpoint A");
        EnsurePortNode(deviceInfoSet, "ROOT\\VSPCTL_PORTB", portB, "Virtual serial port pair endpoint B");
    }

    public void RemovePortNodes(string portA, string portB)
    {
        RemovePortNode("ROOT\\VSPCTL_PORTA", portA);
        RemovePortNode("ROOT\\VSPCTL_PORTB", portB);
    }

    private static void EnsurePortNode(DeviceInfoSet deviceInfoSet, string hardwareId, string portName, string location)
    {
        string friendlyName = $"Virtual Serial Port ({portName})";
        string description = $"Virtual serial port endpoint {portName}";

        List<SP_DEVINFO_DATA> matches = FindMatchingDevices(deviceInfoSet, hardwareId, portName, friendlyName, description);
        if (matches.Count > 0) {
            SP_DEVINFO_DATA deviceInfoData = matches[0];
            RemoveDuplicateDevices(deviceInfoSet, matches, friendlyName);
            UpdatePortNode(deviceInfoSet, ref deviceInfoData, hardwareId, portName, friendlyName, description, location);
            Console.WriteLine($"Updated Device Manager port node: {friendlyName}");
            return;
        }

        CreatePortNode(deviceInfoSet, hardwareId, portName, friendlyName, description, location);
        Console.WriteLine($"Created Device Manager port node: {friendlyName}");
    }

    private static void RemovePortNode(string hardwareId, string portName)
    {
        string friendlyName = $"Virtual Serial Port ({portName})";
        string description = $"Virtual serial port endpoint {portName}";
        bool removedAny = false;

        while (true) {
            using DeviceInfoSet deviceInfoSet = DeviceInfoSet.OpenAllClasses();
            if (!TryFindFirstMatchingDevice(deviceInfoSet, hardwareId, portName, friendlyName, description, out SP_DEVINFO_DATA device)) {
                break;
            }

            if (!SetupDiRemoveDevice(deviceInfoSet.Handle, ref device)) {
                throw new Win32Exception(Marshal.GetLastWin32Error(), $"Failed to remove device node for {friendlyName}.");
            }

            removedAny = true;
            Console.WriteLine($"Removed Device Manager port node: {friendlyName}");
        }

        if (!removedAny) {
            Console.WriteLine($"No Device Manager port node found: {friendlyName}");
        }
    }

    private static List<SP_DEVINFO_DATA> FindMatchingDevices(
        DeviceInfoSet deviceInfoSet,
        string hardwareId,
        string portName,
        string friendlyName,
        string description)
    {
        uint index = 0;
        List<SP_DEVINFO_DATA> matches = [];

        while (true) {
            SP_DEVINFO_DATA candidate = SP_DEVINFO_DATA.Create();
            if (!SetupDiEnumDeviceInfo(deviceInfoSet.Handle, index, ref candidate)) {
                int error = Marshal.GetLastWin32Error();
                if (error == ERROR_NO_MORE_ITEMS) {
                    break;
                }

                throw new Win32Exception(error, "Failed to enumerate device info elements.");
            }

            string? currentHardwareId = TryGetDeviceRegistryProperty(deviceInfoSet, ref candidate, SPDRP_HARDWAREID);
            string? currentFriendlyName = TryGetDeviceRegistryProperty(deviceInfoSet, ref candidate, SPDRP_FRIENDLYNAME);
            string? currentDescription = TryGetDeviceRegistryProperty(deviceInfoSet, ref candidate, SPDRP_DEVICEDESC);
            string? currentPortName = TryReadRegistryValue(deviceInfoSet, ref candidate, "PortName");
            string? instanceId = TryGetDeviceInstanceId(deviceInfoSet, ref candidate);
            if (DeviceNodeIdentity.Matches(
                hardwareId,
                portName,
                friendlyName,
                description,
                currentHardwareId,
                instanceId,
                currentPortName,
                currentFriendlyName,
                currentDescription)) {
                matches.Add(candidate);
            }

            index++;
        }

        return matches;
    }

    private static bool TryFindFirstMatchingDevice(
        DeviceInfoSet deviceInfoSet,
        string hardwareId,
        string portName,
        string friendlyName,
        string description,
        out SP_DEVINFO_DATA match)
    {
        uint index = 0;

        while (true) {
            SP_DEVINFO_DATA candidate = SP_DEVINFO_DATA.Create();
            if (!SetupDiEnumDeviceInfo(deviceInfoSet.Handle, index, ref candidate)) {
                int error = Marshal.GetLastWin32Error();
                if (error == ERROR_NO_MORE_ITEMS) {
                    match = default;
                    return false;
                }

                throw new Win32Exception(error, "Failed to enumerate device info elements.");
            }

            string? currentHardwareId = TryGetDeviceRegistryProperty(deviceInfoSet, ref candidate, SPDRP_HARDWAREID);
            string? currentFriendlyName = TryGetDeviceRegistryProperty(deviceInfoSet, ref candidate, SPDRP_FRIENDLYNAME);
            string? currentDescription = TryGetDeviceRegistryProperty(deviceInfoSet, ref candidate, SPDRP_DEVICEDESC);
            string? currentPortName = TryReadRegistryValue(deviceInfoSet, ref candidate, "PortName");
            string? instanceId = TryGetDeviceInstanceId(deviceInfoSet, ref candidate);

            if (DeviceNodeIdentity.Matches(
                hardwareId,
                portName,
                friendlyName,
                description,
                currentHardwareId,
                instanceId,
                currentPortName,
                currentFriendlyName,
                currentDescription)) {
                match = candidate;
                return true;
            }

            index++;
        }
    }

    private static void RemoveDuplicateDevices(DeviceInfoSet deviceInfoSet, List<SP_DEVINFO_DATA> matches, string friendlyName)
    {
        if (matches.Count <= 1) {
            return;
        }

        for (int index = 1; index < matches.Count; index++) {
            SP_DEVINFO_DATA duplicate = matches[index];
            if (!SetupDiRemoveDevice(deviceInfoSet.Handle, ref duplicate)) {
                throw new Win32Exception(Marshal.GetLastWin32Error(), $"Failed to remove duplicate device node for {friendlyName}.");
            }

            Console.WriteLine($"Removed duplicate Device Manager port node: {friendlyName}");
        }
    }

    private static void CreatePortNode(
        DeviceInfoSet deviceInfoSet,
        string hardwareId,
        string portName,
        string friendlyName,
        string description,
        string location)
    {
        Guid classGuid = PortsClassGuid;
        SP_DEVINFO_DATA deviceInfoData = SP_DEVINFO_DATA.Create();
        if (!SetupDiCreateDeviceInfo(
            deviceInfoSet.Handle,
            PortsClassName,
            ref classGuid,
            friendlyName,
            IntPtr.Zero,
            DICD_GENERATE_ID,
            ref deviceInfoData)) {
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"Failed to create a device info element for {friendlyName}.");
        }

        SetPreRegisterProperties(deviceInfoSet, ref deviceInfoData, hardwareId, friendlyName, description, location);

        if (!SetupDiCallClassInstaller(DIF_REGISTERDEVICE, deviceInfoSet.Handle, ref deviceInfoData)) {
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"Failed to register the device node for {friendlyName}.");
        }

        SetPostRegisterProperties(deviceInfoSet, ref deviceInfoData, portName, friendlyName, description, location);
    }

    private static void UpdatePortNode(
        DeviceInfoSet deviceInfoSet,
        ref SP_DEVINFO_DATA deviceInfoData,
        string hardwareId,
        string portName,
        string friendlyName,
        string description,
        string location)
    {
        SetPreRegisterProperties(deviceInfoSet, ref deviceInfoData, hardwareId, friendlyName, description, location);
        SetPostRegisterProperties(deviceInfoSet, ref deviceInfoData, portName, friendlyName, description, location);
    }

    private static void SetPreRegisterProperties(
        DeviceInfoSet deviceInfoSet,
        ref SP_DEVINFO_DATA deviceInfoData,
        string hardwareId,
        string friendlyName,
        string description,
        string location)
    {
        SetDeviceRegistryProperty(deviceInfoSet, ref deviceInfoData, SPDRP_HARDWAREID, BuildMultiSz(hardwareId));
        SetDeviceRegistryProperty(deviceInfoSet, ref deviceInfoData, SPDRP_FRIENDLYNAME, BuildSz(friendlyName));
        SetDeviceRegistryProperty(deviceInfoSet, ref deviceInfoData, SPDRP_DEVICEDESC, BuildSz(description));
        SetDeviceRegistryProperty(deviceInfoSet, ref deviceInfoData, SPDRP_LOCATION_INFORMATION, BuildSz(location));
    }

    private static void SetPostRegisterProperties(
        DeviceInfoSet deviceInfoSet,
        ref SP_DEVINFO_DATA deviceInfoData,
        string portName,
        string friendlyName,
        string description,
        string location)
    {
        SetDeviceStringProperty(deviceInfoSet, ref deviceInfoData, DEVPKEY_Device_FriendlyName, friendlyName);
        SetDeviceStringProperty(deviceInfoSet, ref deviceInfoData, DEVPKEY_NAME, friendlyName);
        SetDeviceStringProperty(deviceInfoSet, ref deviceInfoData, DEVPKEY_Device_DeviceDesc, description);
        SetDeviceStringProperty(deviceInfoSet, ref deviceInfoData, DEVPKEY_Device_LocationInfo, location);
        SetDeviceRegistryProperty(deviceInfoSet, ref deviceInfoData, SPDRP_FRIENDLYNAME, BuildSz(friendlyName));
        SetDeviceRegistryProperty(deviceInfoSet, ref deviceInfoData, SPDRP_DEVICEDESC, BuildSz(description));
        SetDeviceRegistryProperty(deviceInfoSet, ref deviceInfoData, SPDRP_LOCATION_INFORMATION, BuildSz(location));

        using RegistryKey deviceKey = OpenDeviceRegistryKey(deviceInfoSet, ref deviceInfoData);
        deviceKey.SetValue("PortName", portName, RegistryValueKind.String);
        deviceKey.SetValue("FriendlyName", friendlyName, RegistryValueKind.String);
    }

    private static void SetDeviceStringProperty(
        DeviceInfoSet deviceInfoSet,
        ref SP_DEVINFO_DATA deviceInfoData,
        DEVPROPKEY propertyKey,
        string value)
    {
        byte[] data = BuildSz(value);
        if (!SetupDiSetDeviceProperty(
            deviceInfoSet.Handle,
            ref deviceInfoData,
            ref propertyKey,
            DEVPROP_TYPE_STRING,
            data,
            (uint)data.Length,
            0)) {
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"Failed to set device property {propertyKey.pid}.");
        }
    }

    private static void SetDeviceRegistryProperty(
        DeviceInfoSet deviceInfoSet,
        ref SP_DEVINFO_DATA deviceInfoData,
        uint property,
        byte[] data)
    {
        if (!SetupDiSetDeviceRegistryProperty(deviceInfoSet.Handle, ref deviceInfoData, property, data, (uint)data.Length)) {
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"Failed to set registry property 0x{property:X}.");
        }
    }

    private static RegistryKey OpenDeviceRegistryKey(DeviceInfoSet deviceInfoSet, ref SP_DEVINFO_DATA deviceInfoData)
    {
        IntPtr keyHandle = SetupDiOpenDevRegKey(
            deviceInfoSet.Handle,
            ref deviceInfoData,
            DICS_FLAG_GLOBAL,
            0,
            DIREG_DEV,
            KEY_READ | KEY_WRITE);
        if (keyHandle == IntPtr.Zero || keyHandle == INVALID_HANDLE_VALUE) {
            keyHandle = SetupDiCreateDevRegKey(
                deviceInfoSet.Handle,
                ref deviceInfoData,
                DICS_FLAG_GLOBAL,
                0,
                DIREG_DEV,
                IntPtr.Zero,
                null);
        }

        if (keyHandle == IntPtr.Zero || keyHandle == INVALID_HANDLE_VALUE) {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to open or create the device registry key.");
        }

        SafeRegistryHandle safeHandle = new(keyHandle, ownsHandle: true);
        return RegistryKey.FromHandle(safeHandle, RegistryView.Default);
    }

    private static RegistryKey? TryOpenDeviceRegistryKey(DeviceInfoSet deviceInfoSet, ref SP_DEVINFO_DATA deviceInfoData)
    {
        IntPtr keyHandle = SetupDiOpenDevRegKey(
            deviceInfoSet.Handle,
            ref deviceInfoData,
            DICS_FLAG_GLOBAL,
            0,
            DIREG_DEV,
            KEY_READ);
        if (keyHandle == IntPtr.Zero || keyHandle == INVALID_HANDLE_VALUE) {
            return null;
        }

        SafeRegistryHandle safeHandle = new(keyHandle, ownsHandle: true);
        return RegistryKey.FromHandle(safeHandle, RegistryView.Default);
    }

    private static string? TryGetDeviceRegistryProperty(DeviceInfoSet deviceInfoSet, ref SP_DEVINFO_DATA deviceInfoData, uint property)
    {
        byte[] buffer = new byte[512];
        if (!SetupDiGetDeviceRegistryProperty(
            deviceInfoSet.Handle,
            ref deviceInfoData,
            property,
            out _,
            buffer,
            (uint)buffer.Length,
            out uint requiredSize)) {
            int error = Marshal.GetLastWin32Error();
            if (error == ERROR_INVALID_DATA || error == ERROR_NOT_FOUND) {
                return null;
            }

            if (error != ERROR_INSUFFICIENT_BUFFER) {
                throw new Win32Exception(error, $"Failed to query registry property 0x{property:X}.");
            }

            buffer = new byte[requiredSize];
            if (!SetupDiGetDeviceRegistryProperty(
                deviceInfoSet.Handle,
                ref deviceInfoData,
                property,
                out _,
                buffer,
                (uint)buffer.Length,
                out requiredSize)) {
                throw new Win32Exception(Marshal.GetLastWin32Error(), $"Failed to query registry property 0x{property:X}.");
            }
        }

        string value = Encoding.Unicode.GetString(buffer).TrimEnd('\0');
        if (string.IsNullOrWhiteSpace(value)) {
            return null;
        }

        int separator = value.IndexOf('\0');
        return separator >= 0 ? value[..separator] : value;
    }

    private static string? TryGetDeviceInstanceId(DeviceInfoSet deviceInfoSet, ref SP_DEVINFO_DATA deviceInfoData)
    {
        uint requiredSize = 0;
        if (!SetupDiGetDeviceInstanceId(deviceInfoSet.Handle, ref deviceInfoData, null, 0, out requiredSize)) {
            int error = Marshal.GetLastWin32Error();
            if (error != ERROR_INSUFFICIENT_BUFFER) {
                return null;
            }
        }

        StringBuilder buffer = new((int)requiredSize);
        if (!SetupDiGetDeviceInstanceId(deviceInfoSet.Handle, ref deviceInfoData, buffer, requiredSize, out _)) {
            return null;
        }

        return buffer.ToString();
    }

    private static string? TryReadRegistryValue(DeviceInfoSet deviceInfoSet, ref SP_DEVINFO_DATA deviceInfoData, string name)
    {
        try {
            using RegistryKey? deviceKey = TryOpenDeviceRegistryKey(deviceInfoSet, ref deviceInfoData);
            return deviceKey?.GetValue(name)?.ToString();
        } catch {
            return null;
        }
    }

    private static byte[] BuildSz(string value)
    {
        return Encoding.Unicode.GetBytes(value + "\0");
    }

    private static byte[] BuildMultiSz(string value)
    {
        return Encoding.Unicode.GetBytes(value + "\0\0");
    }

    private sealed class DeviceInfoSet : IDisposable
    {
        public IntPtr Handle { get; }

        private DeviceInfoSet(IntPtr handle)
        {
            Handle = handle;
        }

        public static DeviceInfoSet Open(Guid classGuid)
        {
            IntPtr handle = SetupDiGetClassDevs(ref classGuid, null, IntPtr.Zero, 0);
            if (handle == INVALID_HANDLE_VALUE) {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to open the device info list.");
            }

            return new DeviceInfoSet(handle);
        }

        public static DeviceInfoSet OpenAllClasses()
        {
            IntPtr handle = SetupDiGetClassDevs(IntPtr.Zero, null, IntPtr.Zero, DIGCF_ALLCLASSES);
            if (handle == INVALID_HANDLE_VALUE) {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to open the all-classes device info list.");
            }

            return new DeviceInfoSet(handle);
        }

        public void Dispose()
        {
            if (Handle != INVALID_HANDLE_VALUE) {
                SetupDiDestroyDeviceInfoList(Handle);
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SP_DEVINFO_DATA
    {
        public uint cbSize;
        public Guid ClassGuid;
        public uint DevInst;
        public UIntPtr Reserved;

        public static SP_DEVINFO_DATA Create()
        {
            return new SP_DEVINFO_DATA
            {
                cbSize = (uint)Marshal.SizeOf<SP_DEVINFO_DATA>()
            };
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DEVPROPKEY
    {
        public Guid fmtid;
        public uint pid;

        public DEVPROPKEY(Guid formatId, uint propertyId)
        {
            fmtid = formatId;
            pid = propertyId;
        }
    }

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevs(ref Guid ClassGuid, string? Enumerator, IntPtr hwndParent, uint Flags);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevs(IntPtr ClassGuid, string? Enumerator, IntPtr hwndParent, uint Flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr DeviceInfoSet);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiCreateDeviceInfo(
        IntPtr DeviceInfoSet,
        string DeviceName,
        ref Guid ClassGuid,
        string? DeviceDescription,
        IntPtr hwndParent,
        uint CreationFlags,
        ref SP_DEVINFO_DATA DeviceInfoData);

    [DllImport("setupapi.dll", EntryPoint = "SetupDiSetDeviceRegistryPropertyW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiSetDeviceRegistryProperty(
        IntPtr DeviceInfoSet,
        ref SP_DEVINFO_DATA DeviceInfoData,
        uint Property,
        byte[] PropertyBuffer,
        uint PropertyBufferSize);

    [DllImport("setupapi.dll", EntryPoint = "SetupDiGetDeviceRegistryPropertyW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiGetDeviceRegistryProperty(
        IntPtr DeviceInfoSet,
        ref SP_DEVINFO_DATA DeviceInfoData,
        uint Property,
        out uint PropertyRegDataType,
        byte[] PropertyBuffer,
        uint PropertyBufferSize,
        out uint RequiredSize);

    [DllImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiCallClassInstaller(
        uint InstallFunction,
        IntPtr DeviceInfoSet,
        ref SP_DEVINFO_DATA DeviceInfoData);

    [DllImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiRemoveDevice(
        IntPtr DeviceInfoSet,
        ref SP_DEVINFO_DATA DeviceInfoData);

    [DllImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiEnumDeviceInfo(
        IntPtr DeviceInfoSet,
        uint MemberIndex,
        ref SP_DEVINFO_DATA DeviceInfoData);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern IntPtr SetupDiOpenDevRegKey(
        IntPtr DeviceInfoSet,
        ref SP_DEVINFO_DATA DeviceInfoData,
        uint Scope,
        uint HwProfile,
        uint KeyType,
        uint samDesired);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SetupDiCreateDevRegKey(
        IntPtr DeviceInfoSet,
        ref SP_DEVINFO_DATA DeviceInfoData,
        uint Scope,
        uint HwProfile,
        uint KeyType,
        IntPtr InfHandle,
        string? InfSectionName);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiGetDeviceInstanceId(
        IntPtr DeviceInfoSet,
        ref SP_DEVINFO_DATA DeviceInfoData,
        StringBuilder? DeviceInstanceId,
        uint DeviceInstanceIdSize,
        out uint RequiredSize);

    [DllImport("setupapi.dll", EntryPoint = "SetupDiSetDevicePropertyW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiSetDeviceProperty(
        IntPtr DeviceInfoSet,
        ref SP_DEVINFO_DATA DeviceInfoData,
        ref DEVPROPKEY PropertyKey,
        uint PropertyType,
        byte[] PropertyBuffer,
        uint PropertyBufferSize,
        uint Flags);

    private static readonly IntPtr INVALID_HANDLE_VALUE = new(-1);
    private static readonly DEVPROPKEY DEVPKEY_NAME = new(new Guid("B725F130-47EF-101A-A5F1-02608C9EEBAC"), 10);
    private static readonly DEVPROPKEY DEVPKEY_Device_DeviceDesc = new(new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), 2);
    private static readonly DEVPROPKEY DEVPKEY_Device_FriendlyName = new(new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), 14);
    private static readonly DEVPROPKEY DEVPKEY_Device_LocationInfo = new(new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), 15);
    private const uint DICD_GENERATE_ID = 0x00000001;
    private const uint DIGCF_ALLCLASSES = 0x00000004;
    private const uint DIF_REGISTERDEVICE = 0x00000019;
    private const uint DICS_FLAG_GLOBAL = 0x00000001;
    private const uint DIREG_DEV = 0x00000001;
    private const uint DEVPROP_TYPE_STRING = 0x00000012;
    private const uint KEY_READ = 0x20019;
    private const uint KEY_WRITE = 0x20006;
    private const int ERROR_NO_MORE_ITEMS = 259;
    private const int ERROR_INVALID_DATA = 13;
    private const int ERROR_NOT_FOUND = 1168;
    private const int ERROR_INSUFFICIENT_BUFFER = 122;
    private const uint SPDRP_DEVICEDESC = 0x00000000;
    private const uint SPDRP_HARDWAREID = 0x00000001;
    private const uint SPDRP_FRIENDLYNAME = 0x0000000C;
    private const uint SPDRP_LOCATION_INFORMATION = 0x0000000D;
}
