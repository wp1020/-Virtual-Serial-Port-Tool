namespace VspGui;

using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Microsoft.Win32;

public sealed class DriverInstallService
{
    private const string RegistryPath = @"SOFTWARE\VirtualSerialPort";
    private const string ServiceName = "VspDriver";
    private const string ServiceDisplayName = "Virtual Serial Port Pair Driver";
    private static readonly string InstallLogDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "VspGui");
    private static readonly string InstallLogPath = Path.Combine(InstallLogDirectory, "install.log");

    public bool IsAdministrator()
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        WindowsPrincipal principal = new(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    public void SavePortConfiguration(string portA, string portB)
    {
        string normalizedPortA = NormalizePortName(portA);
        string normalizedPortB = NormalizePortName(portB);

        if (!IsValidPortName(normalizedPortA)) {
            throw new ArgumentException("Port A must be COM1 through COM255.", nameof(portA));
        }

        if (!IsValidPortName(normalizedPortB)) {
            throw new ArgumentException("Port B must be COM1 through COM255.", nameof(portB));
        }

        if (string.Equals(normalizedPortA, normalizedPortB, StringComparison.OrdinalIgnoreCase)) {
            throw new ArgumentException("Port A and Port B must be different.");
        }

        if (!IsAdministrator()) {
            throw new UnauthorizedAccessException("Administrator privileges are required to save driver configuration.");
        }

        using RegistryKey key = Registry.LocalMachine.CreateSubKey(RegistryPath, writable: true)
            ?? throw new InvalidOperationException(@"Cannot create HKLM\SOFTWARE\VirtualSerialPort.");

        key.SetValue("PortA", normalizedPortA, RegistryValueKind.String);
        key.SetValue("PortB", normalizedPortB, RegistryValueKind.String);
    }

    public async Task<InstallResult> InstallDriverAsync(string infPath)
    {
        if (!IsAdministrator()) {
            throw new UnauthorizedAccessException("Administrator privileges are required to install the driver.");
        }

        if (string.IsNullOrWhiteSpace(infPath)) {
            throw new ArgumentException("INF path is required.", nameof(infPath));
        }

        string fullInfPath = Path.GetFullPath(infPath);
        if (!File.Exists(fullInfPath)) {
            throw new FileNotFoundException("Driver INF file was not found.", fullInfPath);
        }
        string certificatePath = Path.Combine(
            Path.GetDirectoryName(fullInfPath)
                ?? throw new InvalidOperationException("Unable to resolve the driver directory from the INF path."),
            "VspDriverTest.cer");

        ResetLogsForNewInstall();
        WriteInstallLog($"Install request started. INF={fullInfPath}");
        string driverBinaryPath = GetDriverBinaryPath(fullInfPath);
        if (!File.Exists(driverBinaryPath)) {
            throw new FileNotFoundException("Driver SYS file was not found next to the INF.", driverBinaryPath);
        }

        string serviceBinaryPath = GetServiceBinaryDestinationPath();
        StringBuilder output = new();

        WriteInstallLog($"Resolved driver SYS path: {driverBinaryPath}");
        StopKernelDriverServiceIfExists(output);
        InstallDriverBinary(driverBinaryPath, serviceBinaryPath, output);
        EnsureKernelDriverServiceConfigured(serviceBinaryPath, output);
        StartKernelDriverService(output, certificatePath);
        RefreshVisiblePortNodes(output);

        string combinedOutput = output.ToString().TrimEnd();
        WriteInstallLog("Service-based installation completed." + Environment.NewLine + combinedOutput);
        return await Task.FromResult(new InstallResult(0, combinedOutput, string.Empty));
    }

    public async Task<InstallResult> UninstallDriverAsync()
    {
        if (!IsAdministrator()) {
            throw new UnauthorizedAccessException("Administrator privileges are required to install the driver.");
        }

        ResetLogsForNewInstall();
        WriteInstallLog("Uninstall request started.");
        StringBuilder output = new();

        (string portA, string portB) = LoadConfiguredPorts();
        WriteInstallLog($"Resolved configured ports. PortA={portA}, PortB={portB}");

        TryDisableForwarding(output);
        RemoveVisiblePortNodes(output, portA, portB);
        StopKernelDriverServiceIfExists(output);
        DeleteKernelDriverServiceIfExists(output);
        RemoveVisiblePortNodes(output, portA, portB);
        DeleteInstalledDriverBinary(output);

        string combinedOutput = output.ToString().TrimEnd();
        WriteInstallLog("Service-based uninstall completed." + Environment.NewLine + combinedOutput);
        return await Task.FromResult(new InstallResult(0, combinedOutput, string.Empty));
    }

    public string GetDefaultInfPath()
    {
        string baseDirectory = AppContext.BaseDirectory;
        string packagedPath = Path.Combine(baseDirectory, "driver", "vsp.inf");
        if (File.Exists(packagedPath)) {
            return packagedPath;
        }

        return Path.GetFullPath(Path.Combine(baseDirectory, "..", "..", "..", "..", "driver", "x64", "Debug", "VspDriver", "vsp.inf"));
    }

    public static bool IsValidPortName(string value)
    {
        string normalized = NormalizePortName(value);
        if (!normalized.StartsWith("COM", StringComparison.OrdinalIgnoreCase)) {
            return false;
        }

        string numberText = normalized[3..];
        if (numberText.Length == 0 || numberText.Any(character => !char.IsDigit(character))) {
            return false;
        }

        return int.TryParse(numberText, out int portNumber) && portNumber >= 1 && portNumber <= 255;
    }

    private static string NormalizePortName(string value)
    {
        return value.Trim().ToUpperInvariant();
    }

    private static string GetDriverBinaryPath(string infPath)
    {
        string directory = Path.GetDirectoryName(infPath)
            ?? throw new InvalidOperationException("Unable to resolve the driver directory from the INF path.");
        return Path.Combine(directory, "VspDriver.sys");
    }

    private static string GetServiceBinaryDestinationPath()
    {
        string windowsDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        return Path.Combine(windowsDirectory, "System32", "drivers", "VspDriver.sys");
    }

    private static void RefreshVisiblePortNodes(StringBuilder output)
    {
        (string portA, string portB) = LoadConfiguredPorts();

        try {
            string helperPath = ResolveDeviceNodeHelperPath();
            ProcessStartInfo startInfo = new()
            {
                FileName = helperPath,
                Arguments = $"sync-devnodes {portA} {portB}",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using Process process = Process.Start(startInfo)
                ?? throw new InvalidOperationException("Failed to start the Device Manager node helper.");

            string standardOutput = process.StandardOutput.ReadToEnd();
            string standardError = process.StandardError.ReadToEnd();
            process.WaitForExit();

            if (!string.IsNullOrWhiteSpace(standardOutput)) {
                WriteInstallLog("vspctl stdout:" + Environment.NewLine + standardOutput.Trim());
                output.AppendLine(standardOutput.Trim());
            }

            if (!string.IsNullOrWhiteSpace(standardError)) {
                WriteInstallLog("vspctl stderr:" + Environment.NewLine + standardError.Trim());
                output.AppendLine(standardError.Trim());
            }

            if (process.ExitCode != 0) {
                throw new InvalidOperationException(
                    $"Device Manager node helper exited with code {process.ExitCode}." +
                    (string.IsNullOrWhiteSpace(standardError) ? string.Empty : Environment.NewLine + standardError.Trim()));
            }

            string message = $"Refreshed Device Manager port nodes: {portA}, {portB}";
            WriteInstallLog(message);
            output.AppendLine(message);
        } catch (Exception ex) {
            string message = $"Warning: unable to refresh Device Manager port nodes. {ex.Message}";
            App.WriteLog("DriverInstallService.RefreshVisiblePortNodes", ex);
            WriteInstallLog(message);
            output.AppendLine(message);
        }
    }

    private static void RemoveVisiblePortNodes(StringBuilder output, string portA, string portB)
    {
        try {
            string helperPath = ResolveDeviceNodeHelperPath();
            ProcessStartInfo startInfo = new()
            {
                FileName = helperPath,
                Arguments = $"remove-devnodes {portA} {portB}",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using Process process = Process.Start(startInfo)
                ?? throw new InvalidOperationException("Failed to start the Device Manager node helper.");

            string standardOutput = process.StandardOutput.ReadToEnd();
            string standardError = process.StandardError.ReadToEnd();
            process.WaitForExit();

            if (!string.IsNullOrWhiteSpace(standardOutput)) {
                WriteInstallLog("vspctl stdout:" + Environment.NewLine + standardOutput.Trim());
                output.AppendLine(standardOutput.Trim());
            }

            if (!string.IsNullOrWhiteSpace(standardError)) {
                WriteInstallLog("vspctl stderr:" + Environment.NewLine + standardError.Trim());
                output.AppendLine(standardError.Trim());
            }

            if (process.ExitCode != 0) {
                throw new InvalidOperationException(
                    $"Device Manager node helper exited with code {process.ExitCode}." +
                    (string.IsNullOrWhiteSpace(standardError) ? string.Empty : Environment.NewLine + standardError.Trim()));
            }

            string message = $"Removed Device Manager port nodes: {portA}, {portB}";
            WriteInstallLog(message);
            output.AppendLine(message);
        } catch (Exception ex) {
            string message = $"Warning: unable to remove Device Manager port nodes. {ex.Message}";
            App.WriteLog("DriverInstallService.RemoveVisiblePortNodes", ex);
            WriteInstallLog(message);
            output.AppendLine(message);
        }
    }

    private static string ResolveDeviceNodeHelperPath()
    {
        string baseDirectory = AppContext.BaseDirectory;
        string packagedPath = Path.Combine(baseDirectory, "vspctl", "VspCtl.exe");
        if (File.Exists(packagedPath)) {
            return packagedPath;
        }

        string localBuildPath = Path.GetFullPath(Path.Combine(
            baseDirectory,
            "..", "..", "..", "..",
            "tools", "vspctl", "bin", "Release", "net8.0-windows", "VspCtl.exe"));
        if (File.Exists(localBuildPath)) {
            return localBuildPath;
        }

        throw new FileNotFoundException("The Device Manager node helper executable was not found.", packagedPath);
    }

    private static (string PortA, string PortB) LoadConfiguredPorts()
    {
        try {
            using RegistryKey? key = Registry.LocalMachine.OpenSubKey(RegistryPath, writable: false);
            string portA = NormalizePortName(key?.GetValue("PortA", "COM10")?.ToString() ?? "COM10");
            string portB = NormalizePortName(key?.GetValue("PortB", "COM11")?.ToString() ?? "COM11");

            if (!IsValidPortName(portA) || !IsValidPortName(portB) ||
                string.Equals(portA, portB, StringComparison.OrdinalIgnoreCase)) {
                return ("COM10", "COM11");
            }

            return (portA, portB);
        } catch {
            return ("COM10", "COM11");
        }
    }

    private static void InstallDriverBinary(string sourcePath, string destinationPath, StringBuilder output)
    {
        string destinationDirectory = Path.GetDirectoryName(destinationPath)
            ?? throw new InvalidOperationException("Unable to resolve the destination directory for the driver binary.");

        Directory.CreateDirectory(destinationDirectory);
        File.Copy(sourcePath, destinationPath, overwrite: true);
        string message = $"Copied driver binary to: {destinationPath}";
        WriteInstallLog(message);
        output.AppendLine(message);
    }

    private static void TryDisableForwarding(StringBuilder output)
    {
        try {
            new DriverControlClient().SetEnabled(false);
            string message = "Disabled forwarding before uninstall.";
            WriteInstallLog(message);
            output.AppendLine(message);
        } catch (Exception ex) {
            string message = $"Warning: unable to disable forwarding before uninstall. {ex.Message}";
            WriteInstallLog(message);
            output.AppendLine(message);
        }
    }

    private static void EnsureKernelDriverServiceConfigured(string binaryPath, StringBuilder output)
    {
        if (KernelDriverServiceExists()) {
            RunScCommand(
                $@"config {ServiceName} type= kernel start= demand binPath= ""{binaryPath}"" DisplayName= ""{ServiceDisplayName}""",
                output,
                "Updated existing kernel driver service configuration.");
            return;
        }

        RunScCommand(
            $@"create {ServiceName} type= kernel start= demand binPath= ""{binaryPath}"" DisplayName= ""{ServiceDisplayName}""",
            output,
            "Created kernel driver service.");
    }

    private static void StopKernelDriverServiceIfExists(StringBuilder output)
    {
        if (!KernelDriverServiceExists()) {
            string message = "Kernel driver service does not exist yet.";
            WriteInstallLog(message);
            output.AppendLine(message);
            return;
        }

        ServiceCommandResult queryResult = RunScCommand($"query {ServiceName}", output, "Queried kernel driver service state.", allowFailure: true);
        if (!queryResult.StandardOutput.Contains("RUNNING", StringComparison.OrdinalIgnoreCase)) {
            string message = "Kernel driver service is not running.";
            WriteInstallLog(message);
            output.AppendLine(message);
            return;
        }

        RunScCommand($"stop {ServiceName}", output, "Requested kernel driver service stop.", allowFailure: true);
        WaitForServiceState("STOPPED", output);
    }

    private static void DeleteKernelDriverServiceIfExists(StringBuilder output)
    {
        if (!KernelDriverServiceExists()) {
            string message = "Kernel driver service does not exist.";
            WriteInstallLog(message);
            output.AppendLine(message);
            return;
        }

        RunScCommand($"delete {ServiceName}", output, "Deleted kernel driver service.", allowFailure: true);
    }

    private static void DeleteInstalledDriverBinary(StringBuilder output)
    {
        string destinationPath = GetServiceBinaryDestinationPath();
        if (!File.Exists(destinationPath)) {
            string message = $"Installed driver binary does not exist: {destinationPath}";
            WriteInstallLog(message);
            output.AppendLine(message);
            return;
        }

        File.Delete(destinationPath);
        string deletedMessage = $"Deleted installed driver binary: {destinationPath}";
        WriteInstallLog(deletedMessage);
        output.AppendLine(deletedMessage);
    }

    private static void StartKernelDriverService(StringBuilder output, string certificatePath)
    {
        ServiceCommandResult startResult = RunScCommand($"start {ServiceName}", output, "Requested kernel driver service start.", allowFailure: true);
        if (startResult.ExitCode != 0 &&
            !startResult.StandardOutput.Contains("RUNNING", StringComparison.OrdinalIgnoreCase) &&
            !startResult.StandardOutput.Contains("1056", StringComparison.OrdinalIgnoreCase)) {
            if (startResult.StandardOutput.Contains("577", StringComparison.OrdinalIgnoreCase)) {
                throw new InvalidOperationException(
                    "Starting the kernel driver service failed because Windows did not trust the driver signature." +
                    Environment.NewLine +
                    $"Import the test certificate into Trusted Root Certification Authorities and Trusted Publishers, then retry. Certificate: {certificatePath}" +
                    Environment.NewLine +
                    startResult.StandardOutput.Trim());
            }

            throw new InvalidOperationException(
                "Starting the kernel driver service failed." +
                Environment.NewLine +
                startResult.StandardOutput.Trim());
        }

        WaitForServiceState("RUNNING", output);
    }

    private static void WaitForServiceState(string expectedState, StringBuilder output)
    {
        for (int attempt = 0; attempt < 20; attempt++) {
            ServiceCommandResult queryResult = RunScCommand($"query {ServiceName}", output, "Polled kernel driver service state.", allowFailure: true);
            if (queryResult.StandardOutput.Contains(expectedState, StringComparison.OrdinalIgnoreCase)) {
                return;
            }

            Thread.Sleep(500);
        }

        throw new TimeoutException($"Timed out waiting for the kernel driver service to reach state {expectedState}.");
    }

    private static bool KernelDriverServiceExists()
    {
        ServiceCommandResult result = RunScCommand($"query {ServiceName}", null, null, allowFailure: true);
        return result.ExitCode == 0 || !result.StandardOutput.Contains("1060", StringComparison.OrdinalIgnoreCase);
    }

    private static ServiceCommandResult RunScCommand(
        string arguments,
        StringBuilder? output,
        string? successMessage,
        bool allowFailure = false)
    {
        ProcessStartInfo startInfo = new()
        {
            FileName = "sc.exe",
            Arguments = arguments,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        using Process process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Failed to start sc.exe.");

        string standardOutput = process.StandardOutput.ReadToEnd();
        string standardError = process.StandardError.ReadToEnd();
        process.WaitForExit();

        if (!string.IsNullOrWhiteSpace(successMessage)) {
            WriteInstallLog(successMessage);
            output?.AppendLine(successMessage);
        }

        if (!string.IsNullOrWhiteSpace(standardOutput)) {
            WriteInstallLog("sc.exe stdout:" + Environment.NewLine + standardOutput.Trim());
            output?.AppendLine(standardOutput.Trim());
        }

        if (!string.IsNullOrWhiteSpace(standardError)) {
            WriteInstallLog("sc.exe stderr:" + Environment.NewLine + standardError.Trim());
            output?.AppendLine(standardError.Trim());
        }

        if (!allowFailure && process.ExitCode != 0) {
            throw new InvalidOperationException(
                $"sc.exe {arguments} failed with exit code {process.ExitCode}." +
                Environment.NewLine +
                standardOutput.Trim());
        }

        return new ServiceCommandResult(process.ExitCode, standardOutput, standardError);
    }

    private static void WriteInstallLog(string message)
    {
        try {
            Directory.CreateDirectory(InstallLogDirectory);
            string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}";
            File.AppendAllText(InstallLogPath, line, Encoding.UTF8);
        } catch {
        }
    }

    private static void ResetLogsForNewInstall()
    {
        try {
            Directory.CreateDirectory(InstallLogDirectory);

            if (File.Exists(InstallLogPath)) {
                File.Delete(InstallLogPath);
            }

            string startupLogPath = Path.Combine(InstallLogDirectory, "startup.log");
            if (File.Exists(startupLogPath)) {
                File.Delete(startupLogPath);
            }
        } catch {
        }
    }
}

public sealed record InstallResult(int ExitCode, string StandardOutput, string StandardError);
public sealed record ServiceCommandResult(int ExitCode, string StandardOutput, string StandardError);
