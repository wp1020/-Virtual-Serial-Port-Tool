namespace VspGui;

using System.Windows;
using System.Windows.Media;

public partial class MainWindow : Window
{
    private const string ReadyMessage = "就绪。";
    private const string RefreshedMessage = "状态已刷新。";

    private static readonly Brush ConnectedBrush = new SolidColorBrush(Color.FromRgb(15, 118, 110));
    private static readonly Brush DisconnectedBrush = new SolidColorBrush(Color.FromRgb(180, 35, 24));
    private static readonly Brush NeutralBrush = new SolidColorBrush(Color.FromRgb(154, 164, 178));

    private readonly DriverControlClient driverClient = new();
    private readonly DriverInstallService installService = new();

    public MainWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => {
            try {
                InfPathInput.Text = installService.GetDefaultInfPath();
                SetConfigurationExpanded(false);
                SetInstallLogExpanded(false);
                AppendInstallLog(installService.IsAdministrator()
                    ? "已使用管理员权限运行。"
                    : "当前未以管理员身份运行。保存配置和安装驱动时将触发提权。");
                RefreshStatus();
            } catch (Exception ex) {
                App.WriteLog("MainWindow.Loaded", ex);
                MessageBox.Show(
                    $"VspGui 初始化主窗口时失败。{Environment.NewLine}{Environment.NewLine}详细信息：{ex.Message}",
                    "VspGui 启动错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                Close();
            }
        };
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        RefreshStatus();
    }

    private void EnableButton_Click(object sender, RoutedEventArgs e)
    {
        SetEnabled(true);
    }

    private void DisableButton_Click(object sender, RoutedEventArgs e)
    {
        SetEnabled(false);
    }

    private void ConfigurationToggleButton_Click(object sender, RoutedEventArgs e)
    {
        SetConfigurationExpanded(ConfigurationContent.Visibility != Visibility.Visible);
    }

    private void InstallLogToggleButton_Click(object sender, RoutedEventArgs e)
    {
        SetInstallLogExpanded(InstallLogText.Visibility != Visibility.Visible);
    }

    private void SaveConfigButton_Click(object sender, RoutedEventArgs e)
    {
        try {
            string portA = PortAInput.Text.Trim().ToUpperInvariant();
            string portB = PortBInput.Text.Trim().ToUpperInvariant();

            if (!DriverInstallService.IsValidPortName(portA)) {
                MessageText.Text = "串口 A 必须是 COM1 到 COM255。";
                return;
            }

            if (!DriverInstallService.IsValidPortName(portB)) {
                MessageText.Text = "串口 B 必须是 COM1 到 COM255。";
                return;
            }

            if (string.Equals(portA, portB, StringComparison.OrdinalIgnoreCase)) {
                MessageText.Text = "串口 A 和串口 B 不能相同。";
                return;
            }

            installService.SavePortConfiguration(portA, portB);
            PortAInput.Text = portA;
            PortBInput.Text = portB;
            MessageText.Text = "配置已保存。重启或重新安装驱动后生效。";
            AppendInstallLog($"已保存配置：PortA={portA}, PortB={portB}");
        } catch (Exception ex) when (ex is ArgumentException || ex is UnauthorizedAccessException || ex is InvalidOperationException) {
            MessageText.Text = TranslateUserMessage(ex.Message);
            AppendInstallLog(ex.Message);
        }
    }

    private async void InstallDriverButton_Click(object sender, RoutedEventArgs e)
    {
        SetBusyState(true);

        try {
            AppendInstallLog($"正在安装驱动包：{InfPathInput.Text}");
            InstallResult result = await installService.InstallDriverAsync(InfPathInput.Text);
            AppendInstallLog($"安装程序退出代码：{result.ExitCode}");
            AppendInstallLog(result.StandardOutput);

            if (!string.IsNullOrWhiteSpace(result.StandardError)) {
                AppendInstallLog(result.StandardError);
                SetInstallLogExpanded(true);
            }

            MessageText.Text = result.ExitCode == 0
                ? "驱动服务安装完成。"
                : $"驱动服务安装失败，退出代码：{result.ExitCode}。";
            RefreshStatus();
        } catch (Exception ex) when (ex is ArgumentException ||
                                     ex is UnauthorizedAccessException ||
                                     ex is InvalidOperationException ||
                                     ex is System.ComponentModel.Win32Exception ||
                                     ex is System.IO.IOException ||
                                     ex is NotSupportedException ||
                                     ex is System.Runtime.InteropServices.ExternalException) {
            MessageText.Text = TranslateUserMessage(ex.Message);
            AppendInstallLog(ex.Message);
            SetConfigurationExpanded(true);
            SetInstallLogExpanded(true);
            App.WriteLog("MainWindow.InstallDriverButton_Click", ex);
        } catch (Exception ex) {
            MessageText.Text = $"发生未预期错误：{ex.Message}";
            AppendInstallLog($"发生未预期错误：{ex}");
            SetConfigurationExpanded(true);
            SetInstallLogExpanded(true);
            App.WriteLog("MainWindow.InstallDriverButton_Click.Unexpected", ex);
        } finally {
            SetBusyState(false);
        }
    }

    private async void UninstallDriverButton_Click(object sender, RoutedEventArgs e)
    {
        MessageBoxResult confirm = MessageBox.Show(
            "确认卸载当前虚拟串口吗？这将删除设备管理器端口节点并移除 VspDriver 服务，但不会删除测试证书。",
            "确认卸载串口",
            MessageBoxButton.OKCancel,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.OK) {
            return;
        }

        SetBusyState(true);

        try {
            AppendInstallLog("正在卸载虚拟串口……");
            InstallResult result = await installService.UninstallDriverAsync();
            AppendInstallLog($"卸载程序退出代码：{result.ExitCode}");
            AppendInstallLog(result.StandardOutput);

            if (!string.IsNullOrWhiteSpace(result.StandardError)) {
                AppendInstallLog(result.StandardError);
            }

            SetConfigurationExpanded(true);
            SetInstallLogExpanded(true);
            MessageText.Text = "虚拟串口已卸载。";
            RefreshStatus();
        } catch (Exception ex) when (ex is ArgumentException ||
                                     ex is UnauthorizedAccessException ||
                                     ex is InvalidOperationException ||
                                     ex is System.ComponentModel.Win32Exception ||
                                     ex is System.IO.IOException ||
                                     ex is NotSupportedException ||
                                     ex is System.Runtime.InteropServices.ExternalException ||
                                     ex is TimeoutException) {
            MessageText.Text = $"卸载失败：{TranslateUserMessage(ex.Message)}";
            AppendInstallLog(ex.Message);
            SetConfigurationExpanded(true);
            SetInstallLogExpanded(true);
            App.WriteLog("MainWindow.UninstallDriverButton_Click", ex);
        } catch (Exception ex) {
            MessageText.Text = $"卸载失败：{ex.Message}";
            AppendInstallLog($"卸载发生未预期错误：{ex}");
            SetConfigurationExpanded(true);
            SetInstallLogExpanded(true);
            App.WriteLog("MainWindow.UninstallDriverButton_Click.Unexpected", ex);
        } finally {
            SetBusyState(false);
        }
    }

    private void SetEnabled(bool enabled)
    {
        DriverStatusSnapshot status = driverClient.QueryStatus();
        if (!status.IsConnected) {
            MessageText.Text = enabled
                ? "请先安装并启动虚拟串口驱动，再启用转发。"
                : "虚拟串口驱动未安装或未运行。";
            RefreshStatus();
            return;
        }

        try {
            driverClient.SetEnabled(enabled);
            MessageText.Text = enabled ? "虚拟串口转发已启用。" : "虚拟串口转发已停用。";
        } catch (Exception ex) when (ex is InvalidOperationException || ex is UnauthorizedAccessException) {
            MessageText.Text = TranslateUserMessage(ex.Message);
        }

        RefreshStatus();
    }

    private void RefreshStatus()
    {
        DriverStatusSnapshot status = driverClient.QueryStatus();

        ConnectionIndicator.Fill = status.IsConnected ? ConnectedBrush : DisconnectedBrush;
        ConnectionText.Text = status.IsConnected ? @"已连接到 \\.\VspControl" : "驱动控制设备不可用";

        EnabledText.Text = status.IsConnected ? FormatEnabled(status.IsEnabled) : "-";
        PortATitleText.Text = status.PortAName;
        PortBTitleText.Text = status.PortBName;
        PortAOpenText.Text = status.IsConnected ? FormatOpen(status.PortAOpen) : "-";
        PortBOpenText.Text = status.IsConnected ? FormatOpen(status.PortBOpen) : "-";
        PortATxText.Text = status.PortATxBytes.ToString("N0");
        PortARxText.Text = status.PortARxBytes.ToString("N0");
        PortBTxText.Text = status.PortBTxBytes.ToString("N0");
        PortBRxText.Text = status.PortBRxBytes.ToString("N0");
        OverflowText.Text = status.OverflowCount.ToString("N0");

        EnableButton.IsEnabled = !IsBusy() && status.IsConnected && !status.IsEnabled;
        DisableButton.IsEnabled = !IsBusy() && status.IsConnected && status.IsEnabled;

        if (!status.IsConnected) {
            if (string.IsNullOrWhiteSpace(MessageText.Text) ||
                MessageText.Text == ReadyMessage ||
                MessageText.Text == RefreshedMessage ||
                MessageText.Text == "驱动未连接。") {
                MessageText.Text = TranslateUserMessage(status.ErrorMessage) ?? "驱动未连接。";
            }

            ConnectionIndicator.Fill = NeutralBrush;
        } else if (string.IsNullOrWhiteSpace(MessageText.Text) || MessageText.Text == ReadyMessage) {
            MessageText.Text = RefreshedMessage;
        }
    }

    private static string FormatEnabled(bool enabled)
    {
        return enabled ? "已启用" : "已停用";
    }

    private static string FormatOpen(bool open)
    {
        return open ? "已打开" : "已关闭";
    }

    private void SetConfigurationExpanded(bool expanded)
    {
        ConfigurationContent.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        ConfigurationToggleButton.Content = expanded ? "收起配置" : "展开配置";
    }

    private void SetInstallLogExpanded(bool expanded)
    {
        InstallLogText.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        InstallLogToggleButton.Content = expanded ? "收起详细日志" : "查看详细日志";
    }

    private void AppendInstallLog(string message)
    {
        if (string.IsNullOrWhiteSpace(message)) {
            return;
        }

        if (!string.IsNullOrEmpty(InstallLogText.Text)) {
            InstallLogText.AppendText(Environment.NewLine);
        }

        InstallLogText.AppendText(message.Trim());
        InstallLogText.ScrollToEnd();
    }

    private void SetBusyState(bool busy)
    {
        SaveConfigButton.IsEnabled = !busy;
        InstallDriverButton.IsEnabled = !busy;
        UninstallDriverButton.IsEnabled = !busy;
        ConfigurationToggleButton.IsEnabled = !busy;
        InstallLogToggleButton.IsEnabled = !busy;

        if (busy) {
            EnableButton.IsEnabled = false;
            DisableButton.IsEnabled = false;
        } else {
            RefreshStatus();
        }
    }

    private bool IsBusy()
    {
        return !SaveConfigButton.IsEnabled ||
               !InstallDriverButton.IsEnabled ||
               !UninstallDriverButton.IsEnabled;
    }

    private static string? TranslateUserMessage(string? message)
    {
        if (string.IsNullOrWhiteSpace(message)) {
            return message;
        }

        return message switch
        {
            "Port A must be COM1 through COM255." => "串口 A 必须是 COM1 到 COM255。",
            "Port B must be COM1 through COM255." => "串口 B 必须是 COM1 到 COM255。",
            "Port A and Port B must be different." => "串口 A 和串口 B 不能相同。",
            "Administrator privileges are required to save driver configuration." => "保存驱动配置需要管理员权限。",
            "Administrator privileges are required to install the driver." => "安装驱动需要管理员权限。",
            "INF path is required." => "必须提供 INF 文件路径。",
            "Driver INF file was not found." => "未找到驱动 INF 文件。",
            "Driver SYS file was not found next to the INF." => "在 INF 同目录下未找到驱动 SYS 文件。",
            "Driver control device unavailable" => "驱动控制设备不可用",
            "Driver is not connected." => "驱动未连接。",
            "Kernel driver service does not exist yet." => "内核驱动服务尚不存在。",
            "Kernel driver service is not running." => "内核驱动服务当前未运行。",
            "Kernel driver service does not exist." => "内核驱动服务不存在。",
            _ => TranslateMessageByPrefix(message)
        };
    }

    private static string TranslateMessageByPrefix(string message)
    {
        if (message.StartsWith(@"Cannot open \\.\VspControl:", StringComparison.Ordinal)) {
            return @"无法打开驱动控制设备 \\.\VspControl：" + message[@"Cannot open \\.\VspControl:".Length..].TrimStart();
        }

        if (message.StartsWith("Device returned ", StringComparison.Ordinal)) {
            return "驱动返回的数据长度异常：" + message;
        }

        if (message.StartsWith("Timed out waiting for the kernel driver service to reach state ", StringComparison.Ordinal)) {
            return "等待内核驱动服务进入目标状态超时。";
        }

        if (message.StartsWith("Starting the kernel driver service failed because Windows did not trust the driver signature.", StringComparison.Ordinal)) {
            return "启动内核驱动服务失败，因为 Windows 不信任当前驱动签名。";
        }

        if (message.StartsWith("Starting the kernel driver service failed.", StringComparison.Ordinal)) {
            return "启动内核驱动服务失败。";
        }

        if (message.StartsWith("Device Manager node helper exited with code ", StringComparison.Ordinal)) {
            return "设备管理器节点助手执行失败。" + Environment.NewLine + message;
        }

        if (message.StartsWith("Installed driver binary does not exist:", StringComparison.Ordinal)) {
            return "系统驱动文件不存在：" + message["Installed driver binary does not exist:".Length..].Trim();
        }

        if (message.StartsWith("Deleted installed driver binary:", StringComparison.Ordinal)) {
            return "已删除系统驱动文件：" + message["Deleted installed driver binary:".Length..].Trim();
        }

        if (message.StartsWith("Removed Device Manager port nodes:", StringComparison.Ordinal)) {
            return "已移除设备管理器端口节点：" + message["Removed Device Manager port nodes:".Length..].Trim();
        }

        if (message.StartsWith("Disabled forwarding before uninstall.", StringComparison.Ordinal)) {
            return "卸载前已停用转发。";
        }

        if (message.StartsWith("Warning: unable to disable forwarding before uninstall.", StringComparison.Ordinal)) {
            return "卸载前停用转发失败。";
        }

        return message;
    }
}
