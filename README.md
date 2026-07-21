# Virtual Serial Port Tool

A Windows virtual serial port pair toolset with:

- a KMDF kernel driver
- a WPF GUI installer and controller
- a small CLI helper

Default virtual port pair:

- `COM10`
- `COM11`

Current capabilities:

- install, update, and uninstall the virtual serial ports
- show port nodes in Device Manager
- manually enable or disable forwarding
- keep forwarding disabled by default after install or driver restart

> Note: this project has only been installed and validated on **Windows 11** so far.

## Quick Start

1. Enable Windows test signing mode and reboot:

   ```powershell
   bcdedit /set testsigning on
   ```

2. Import the test certificate from the release package:

   ```powershell
   Import-Certificate `
     -FilePath ".\driver\VspDriverTest.cer" `
     -CertStoreLocation "Cert:\LocalMachine\Root"

   Import-Certificate `
     -FilePath ".\driver\VspDriverTest.cer" `
     -CertStoreLocation "Cert:\LocalMachine\TrustedPublisher"
   ```

3. Run `VspGui.exe` as Administrator.
4. Click `安装或更新驱动`.
5. Click `启用转发` only when you want data forwarding to start.

Release package:

- `tools/vspgui/publish/win-x64-self`

Key files:

- `VspGui.exe`
- `driver\VspDriver.sys`
- `driver\vsp.inf`
- `driver\vspdriver.cat`
- `driver\VspDriverTest.cer`
- `vspctl\VspCtl.exe`

Documentation:

- Detailed guide: [使用说明.md](使用说明.md)

---

# 虚拟串口工具

这是一个用于创建和管理虚拟串口对的 Windows 工具集，包含：

- `driver`：KMDF 虚拟串口驱动
- `tools/vspgui`：图形界面管理工具
- `tools/vspctl`：辅助命令行工具

当前默认串口对为：

- `COM10`
- `COM11`

## 当前状态

- 已支持安装、更新、卸载虚拟串口
- 已支持设备管理器端口节点显示
- 已支持手动启用/停用串口转发
- 安装或更新驱动后，转发默认保持停用

> 备注：**本项目目前仅在 Windows 11 环境中完成安装与功能验证**，未在 Windows 10、Windows Server 或其他系统版本上做兼容性测试。

## 快速开始

1. 打开顶层 [使用说明.md](使用说明.md)
2. 先开启测试签名模式并重启系统
3. 导入测试证书
4. 以管理员身份运行最终发布包中的 `VspGui.exe`

当前最终发布包目录：

- `tools/vspgui/publish/win-x64-self`

## 发布包主要文件

- `VspGui.exe`
- `driver\VspDriver.sys`
- `driver\vsp.inf`
- `driver\vspdriver.cat`
- `driver\VspDriverTest.cer`
- `vspctl\VspCtl.exe`

## 文档入口

- 详细使用说明：[使用说明.md](使用说明.md)
