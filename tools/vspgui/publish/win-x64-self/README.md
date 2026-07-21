# 虚拟串口工具

> 备注：**本工具目前仅在 Windows 11 环境中完成安装与功能验证**。

## 这是什么

这是一个用于创建虚拟串口对的工具。当前默认串口为：

- `COM10`
- `COM11`

安装成功后，可在 GUI 中手动启用转发，实现：

- `COM10 -> COM11`
- `COM11 -> COM10`

## 先看这个

首次使用前，需要先完成 2 件事：

1. 开启 Windows 测试签名模式
2. 导入测试证书

## 3 分钟快速使用

### 1. 开启测试签名模式

以管理员身份打开 PowerShell，执行：

```powershell
bcdedit /set testsigning on
```

执行后重启电脑。

### 2. 导入测试证书

重启后，以管理员身份打开 PowerShell，在当前目录执行：

```powershell
Import-Certificate `
  -FilePath ".\driver\VspDriverTest.cer" `
  -CertStoreLocation "Cert:\LocalMachine\Root"

Import-Certificate `
  -FilePath ".\driver\VspDriverTest.cer" `
  -CertStoreLocation "Cert:\LocalMachine\TrustedPublisher"
```

### 3. 运行 GUI

右键：

- `VspGui.exe`

选择：

- “以管理员身份运行”

### 4. 安装驱动

在 GUI 中点击：

- 「安装或更新驱动」

安装成功后，应看到：

- 虚拟串口已创建
- 默认状态为“已停用”

### 5. 手动启用转发

如需开始转发，再点击：

- 「启用转发」

注意：安装完成后**不会自动启用转发**，需要用户手动控制。

## 卸载

如需移除虚拟串口，在 GUI 中点击：

- 「卸载串口」

它会删除：

- 虚拟串口节点
- `VspDriver` 驱动服务
- 系统中的驱动文件

它**不会删除**：

- 测试证书
- 当前目录中的发布文件

## 常见问题

### 提示“Windows 无法验证此文件的数字签名”

请检查：

1. 是否已执行 `bcdedit /set testsigning on`
2. 是否已经重启系统
3. 证书是否已导入到：
   - `LocalMachine\Root`
   - `LocalMachine\TrustedPublisher`

### 安装后无法启用转发

请检查：

1. 是否以管理员身份运行 `VspGui.exe`
2. 驱动是否已安装成功
3. `COM10`、`COM11` 是否已出现在系统串口列表中

## 更详细的说明

完整使用文档见顶层文件：

- [使用说明.md](../../../使用说明.md)
