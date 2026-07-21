using System.IO.Ports;

namespace VspCtl;

internal static class SerialPortTester
{
    private const int DefaultBaudRate = 115200;
    private const int DefaultTimeoutMs = 1000;
    private const string LoopbackPayload = "vsp-loopback-test";

    public static void Send(string portName, string text)
    {
        using SerialPort port = OpenPort(portName);
        port.Write(text);
    }

    public static string Read(string portName)
    {
        using SerialPort port = OpenPort(portName);
        return port.ReadExistingOrByte();
    }

    public static void LoopbackTest(string portAName, string portBName)
    {
        using SerialPort portA = OpenPort(portAName);
        using SerialPort portB = OpenPort(portBName);

        portA.Write(LoopbackPayload);
        string receivedByB = portB.ReadExact(LoopbackPayload.Length);
        if (!string.Equals(receivedByB, LoopbackPayload, StringComparison.Ordinal)) {
            throw new InvalidOperationException($"{portAName} -> {portBName} failed. Received: {receivedByB}");
        }

        portB.Write(LoopbackPayload);
        string receivedByA = portA.ReadExact(LoopbackPayload.Length);
        if (!string.Equals(receivedByA, LoopbackPayload, StringComparison.Ordinal)) {
            throw new InvalidOperationException($"{portBName} -> {portAName} failed. Received: {receivedByA}");
        }
    }

    private static SerialPort OpenPort(string portName)
    {
        SerialPort port = new(portName, DefaultBaudRate) {
            ReadTimeout = DefaultTimeoutMs,
            WriteTimeout = DefaultTimeoutMs,
        };

        port.Open();
        return port;
    }

    private static string ReadExistingOrByte(this SerialPort port)
    {
        string existing = port.ReadExisting();
        if (existing.Length > 0) {
            return existing;
        }

        return ((char)port.ReadChar()).ToString();
    }

    private static string ReadExact(this SerialPort port, int length)
    {
        char[] buffer = new char[length];
        int offset = 0;

        while (offset < buffer.Length) {
            offset += port.Read(buffer, offset, buffer.Length - offset);
        }

        return new string(buffer);
    }
}
