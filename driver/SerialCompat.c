#include "SerialCompat.h"
#include "Public.h"

static NTSTATUS VspSerialGetProperties(WDFREQUEST Request, VSP_PORT* Port, size_t* Information)
{
    NTSTATUS status;
    SERIAL_COMMPROP* properties;

    UNREFERENCED_PARAMETER(Port);

    status = WdfRequestRetrieveOutputBuffer(Request, sizeof(*properties), (PVOID*)&properties, NULL);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    RtlZeroMemory(properties, sizeof(*properties));
    properties->PacketLength = sizeof(*properties);
    properties->PacketVersion = 2;
    properties->ServiceMask = SERIAL_SP_SERIALCOMM;
    properties->MaxTxQueue = 0;
    properties->MaxRxQueue = 0;
    properties->MaxBaud = 115200;
    properties->ProvSubType = SERIAL_SP_RS232;
    properties->ProvCapabilities =
        SERIAL_PCF_DTRDSR |
        SERIAL_PCF_RTSCTS |
        SERIAL_PCF_PARITY_CHECK |
        SERIAL_PCF_XONXOFF |
        SERIAL_PCF_TOTALTIMEOUTS |
        SERIAL_PCF_INTTIMEOUTS |
        SERIAL_PCF_SPECIALCHARS;
    properties->SettableParams =
        SERIAL_SP_PARITY |
        SERIAL_SP_BAUD |
        SERIAL_SP_DATABITS |
        SERIAL_SP_STOPBITS |
        SERIAL_SP_HANDSHAKING |
        SERIAL_SP_PARITY_CHECK;
    properties->SettableBaud =
        SERIAL_BAUD_075 |
        SERIAL_BAUD_110 |
        SERIAL_BAUD_300 |
        SERIAL_BAUD_600 |
        SERIAL_BAUD_1200 |
        SERIAL_BAUD_2400 |
        SERIAL_BAUD_4800 |
        SERIAL_BAUD_9600 |
        SERIAL_BAUD_19200 |
        SERIAL_BAUD_38400 |
        SERIAL_BAUD_57600 |
        SERIAL_BAUD_115200 |
        SERIAL_BAUD_USER;
    properties->SettableData =
        SERIAL_DATABITS_5 |
        SERIAL_DATABITS_6 |
        SERIAL_DATABITS_7 |
        SERIAL_DATABITS_8;
    properties->SettableStopParity =
        SERIAL_STOPBITS_10 |
        SERIAL_STOPBITS_15 |
        SERIAL_STOPBITS_20 |
        SERIAL_PARITY_NONE |
        SERIAL_PARITY_ODD |
        SERIAL_PARITY_EVEN |
        SERIAL_PARITY_MARK |
        SERIAL_PARITY_SPACE;
    properties->CurrentTxQueue = 0;
    properties->CurrentRxQueue = VSP_RING_BUFFER_SIZE;
    properties->ProvSpec1 = 0;
    properties->ProvSpec2 = 0;
    properties->ProvChar[0] = UNICODE_NULL;

    *Information = sizeof(*properties);
    return STATUS_SUCCESS;
}

static NTSTATUS VspSerialSetQueueSize(WDFREQUEST Request, VSP_PORT* Port)
{
    NTSTATUS status;
    SERIAL_QUEUE_SIZE* queueSize;

    UNREFERENCED_PARAMETER(Port);

    status = WdfRequestRetrieveInputBuffer(Request, sizeof(*queueSize), (PVOID*)&queueSize, NULL);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    if (queueSize->InSize == 0 || queueSize->OutSize == 0) {
        return STATUS_INVALID_PARAMETER;
    }

    return STATUS_SUCCESS;
}

static NTSTATUS VspSerialGetBaudRate(WDFREQUEST Request, VSP_PORT* Port, size_t* Information)
{
    NTSTATUS status;
    SERIAL_BAUD_RATE* baudRate;
    KIRQL oldIrql;

    status = WdfRequestRetrieveOutputBuffer(Request, sizeof(*baudRate), (PVOID*)&baudRate, NULL);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    KeAcquireSpinLock(&Port->Lock, &oldIrql);
    *baudRate = Port->BaudRate;
    KeReleaseSpinLock(&Port->Lock, oldIrql);

    *Information = sizeof(*baudRate);
    return STATUS_SUCCESS;
}

static NTSTATUS VspSerialSetBaudRate(WDFREQUEST Request, VSP_PORT* Port)
{
    NTSTATUS status;
    SERIAL_BAUD_RATE* baudRate;
    KIRQL oldIrql;

    status = WdfRequestRetrieveInputBuffer(Request, sizeof(*baudRate), (PVOID*)&baudRate, NULL);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    if (baudRate->BaudRate == 0) {
        return STATUS_INVALID_PARAMETER;
    }

    KeAcquireSpinLock(&Port->Lock, &oldIrql);
    Port->BaudRate = *baudRate;
    KeReleaseSpinLock(&Port->Lock, oldIrql);

    return STATUS_SUCCESS;
}

static NTSTATUS VspSerialGetLineControl(WDFREQUEST Request, VSP_PORT* Port, size_t* Information)
{
    NTSTATUS status;
    SERIAL_LINE_CONTROL* lineControl;
    KIRQL oldIrql;

    status = WdfRequestRetrieveOutputBuffer(Request, sizeof(*lineControl), (PVOID*)&lineControl, NULL);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    KeAcquireSpinLock(&Port->Lock, &oldIrql);
    *lineControl = Port->LineControl;
    KeReleaseSpinLock(&Port->Lock, oldIrql);

    *Information = sizeof(*lineControl);
    return STATUS_SUCCESS;
}

static NTSTATUS VspSerialSetLineControl(WDFREQUEST Request, VSP_PORT* Port)
{
    NTSTATUS status;
    SERIAL_LINE_CONTROL* lineControl;
    KIRQL oldIrql;

    status = WdfRequestRetrieveInputBuffer(Request, sizeof(*lineControl), (PVOID*)&lineControl, NULL);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    if (lineControl->WordLength < 5 || lineControl->WordLength > 8) {
        return STATUS_INVALID_PARAMETER;
    }

    KeAcquireSpinLock(&Port->Lock, &oldIrql);
    Port->LineControl = *lineControl;
    KeReleaseSpinLock(&Port->Lock, oldIrql);

    return STATUS_SUCCESS;
}

static NTSTATUS VspSerialGetTimeouts(WDFREQUEST Request, VSP_PORT* Port, size_t* Information)
{
    NTSTATUS status;
    SERIAL_TIMEOUTS* timeouts;
    KIRQL oldIrql;

    status = WdfRequestRetrieveOutputBuffer(Request, sizeof(*timeouts), (PVOID*)&timeouts, NULL);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    KeAcquireSpinLock(&Port->Lock, &oldIrql);
    *timeouts = Port->Timeouts;
    KeReleaseSpinLock(&Port->Lock, oldIrql);

    *Information = sizeof(*timeouts);
    return STATUS_SUCCESS;
}

static NTSTATUS VspSerialSetTimeouts(WDFREQUEST Request, VSP_PORT* Port)
{
    NTSTATUS status;
    SERIAL_TIMEOUTS* timeouts;
    KIRQL oldIrql;

    status = WdfRequestRetrieveInputBuffer(Request, sizeof(*timeouts), (PVOID*)&timeouts, NULL);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    KeAcquireSpinLock(&Port->Lock, &oldIrql);
    Port->Timeouts = *timeouts;
    KeReleaseSpinLock(&Port->Lock, oldIrql);

    return STATUS_SUCCESS;
}

static NTSTATUS VspSerialGetChars(WDFREQUEST Request, VSP_PORT* Port, size_t* Information)
{
    NTSTATUS status;
    SERIAL_CHARS* serialChars;
    KIRQL oldIrql;

    status = WdfRequestRetrieveOutputBuffer(Request, sizeof(*serialChars), (PVOID*)&serialChars, NULL);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    KeAcquireSpinLock(&Port->Lock, &oldIrql);
    *serialChars = Port->Chars;
    KeReleaseSpinLock(&Port->Lock, oldIrql);

    *Information = sizeof(*serialChars);
    return STATUS_SUCCESS;
}

static NTSTATUS VspSerialSetChars(WDFREQUEST Request, VSP_PORT* Port)
{
    NTSTATUS status;
    SERIAL_CHARS* serialChars;
    KIRQL oldIrql;

    status = WdfRequestRetrieveInputBuffer(Request, sizeof(*serialChars), (PVOID*)&serialChars, NULL);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    if (serialChars->XonChar == serialChars->XoffChar) {
        return STATUS_INVALID_PARAMETER;
    }

    KeAcquireSpinLock(&Port->Lock, &oldIrql);
    Port->Chars = *serialChars;
    KeReleaseSpinLock(&Port->Lock, oldIrql);

    return STATUS_SUCCESS;
}

static NTSTATUS VspSerialGetHandflow(WDFREQUEST Request, VSP_PORT* Port, size_t* Information)
{
    NTSTATUS status;
    SERIAL_HANDFLOW* handFlow;
    KIRQL oldIrql;

    status = WdfRequestRetrieveOutputBuffer(Request, sizeof(*handFlow), (PVOID*)&handFlow, NULL);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    KeAcquireSpinLock(&Port->Lock, &oldIrql);
    *handFlow = Port->HandFlow;
    KeReleaseSpinLock(&Port->Lock, oldIrql);

    *Information = sizeof(*handFlow);
    return STATUS_SUCCESS;
}

static NTSTATUS VspSerialSetHandflow(WDFREQUEST Request, VSP_PORT* Port)
{
    NTSTATUS status;
    SERIAL_HANDFLOW* handFlow;
    KIRQL oldIrql;

    status = WdfRequestRetrieveInputBuffer(Request, sizeof(*handFlow), (PVOID*)&handFlow, NULL);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    if (((handFlow->ControlHandShake & SERIAL_CONTROL_INVALID) != 0) ||
        ((handFlow->FlowReplace & SERIAL_FLOW_INVALID) != 0) ||
        handFlow->XonLimit < 0 ||
        handFlow->XoffLimit < 0) {
        return STATUS_INVALID_PARAMETER;
    }

    KeAcquireSpinLock(&Port->Lock, &oldIrql);
    Port->HandFlow = *handFlow;
    Port->DtrEnabled =
        (handFlow->ControlHandShake & SERIAL_DTR_MASK) != 0;
    Port->RtsEnabled =
        (handFlow->FlowReplace & SERIAL_RTS_MASK) != 0;
    KeReleaseSpinLock(&Port->Lock, oldIrql);

    return STATUS_SUCCESS;
}

static NTSTATUS VspSerialPurge(WDFREQUEST Request, VSP_PORT* Port)
{
    NTSTATUS status;
    ULONG* purgeMask;

    status = WdfRequestRetrieveInputBuffer(Request, sizeof(*purgeMask), (PVOID*)&purgeMask, NULL);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    if ((*purgeMask & SERIAL_PURGE_RXCLEAR) != 0) {
        VspPortClear(Port);
    }

    return STATUS_SUCCESS;
}

static NTSTATUS VspSerialGetCommStatus(WDFREQUEST Request, VSP_PORT* Port, size_t* Information)
{
    NTSTATUS status;
    SERIAL_STATUS* serialStatus;
    KIRQL oldIrql;

    status = WdfRequestRetrieveOutputBuffer(Request, sizeof(*serialStatus), (PVOID*)&serialStatus, NULL);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    RtlZeroMemory(serialStatus, sizeof(*serialStatus));

    KeAcquireSpinLock(&Port->Lock, &oldIrql);
    serialStatus->AmountInInQueue = VspRingBufferAvailable(&Port->RxBuffer);
    serialStatus->AmountInOutQueue = 0;
    KeReleaseSpinLock(&Port->Lock, oldIrql);

    *Information = sizeof(*serialStatus);
    return STATUS_SUCCESS;
}

static NTSTATUS VspSerialGetModemStatus(WDFREQUEST Request, VSP_PORT* Port, size_t* Information)
{
    NTSTATUS status;
    ULONG* modemStatus;
    KIRQL oldIrql;

    status = WdfRequestRetrieveOutputBuffer(Request, sizeof(*modemStatus), (PVOID*)&modemStatus, NULL);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    *modemStatus = SERIAL_CTS_STATE | SERIAL_DSR_STATE | SERIAL_DCD_STATE;

    KeAcquireSpinLock(&Port->Lock, &oldIrql);
    if (Port->DtrEnabled) {
        *modemStatus |= SERIAL_DTR_STATE;
    }

    if (Port->RtsEnabled) {
        *modemStatus |= SERIAL_RTS_STATE;
    }
    KeReleaseSpinLock(&Port->Lock, oldIrql);

    *Information = sizeof(*modemStatus);
    return STATUS_SUCCESS;
}

static NTSTATUS VspSerialGetDtrRts(WDFREQUEST Request, VSP_PORT* Port, size_t* Information)
{
    NTSTATUS status;
    ULONG* control;
    KIRQL oldIrql;

    status = WdfRequestRetrieveOutputBuffer(Request, sizeof(*control), (PVOID*)&control, NULL);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    *control = 0;

    KeAcquireSpinLock(&Port->Lock, &oldIrql);
    if (Port->DtrEnabled) {
        *control |= SERIAL_DTR_CONTROL;
    }

    if (Port->RtsEnabled) {
        *control |= SERIAL_RTS_CONTROL;
    }
    KeReleaseSpinLock(&Port->Lock, oldIrql);

    *Information = sizeof(*control);
    return STATUS_SUCCESS;
}

static NTSTATUS VspSerialGetWaitMask(WDFREQUEST Request, VSP_PORT* Port, size_t* Information)
{
    NTSTATUS status;
    ULONG* waitMask;
    KIRQL oldIrql;

    status = WdfRequestRetrieveOutputBuffer(Request, sizeof(*waitMask), (PVOID*)&waitMask, NULL);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    KeAcquireSpinLock(&Port->Lock, &oldIrql);
    *waitMask = Port->WaitMask;
    KeReleaseSpinLock(&Port->Lock, oldIrql);

    *Information = sizeof(*waitMask);
    return STATUS_SUCCESS;
}

static NTSTATUS VspSerialSetWaitMask(WDFREQUEST Request, VSP_PORT* Port)
{
    NTSTATUS status;
    ULONG* waitMask;
    KIRQL oldIrql;

    status = WdfRequestRetrieveInputBuffer(Request, sizeof(*waitMask), (PVOID*)&waitMask, NULL);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    KeAcquireSpinLock(&Port->Lock, &oldIrql);
    Port->WaitMask = *waitMask;
    KeReleaseSpinLock(&Port->Lock, oldIrql);

    return STATUS_SUCCESS;
}

static NTSTATUS VspSerialWaitOnMask(WDFREQUEST Request, VSP_PORT* Port, size_t* Information)
{
    NTSTATUS status;
    ULONG* triggeredMask;
    KIRQL oldIrql;
    ULONG waitMask;
    ULONG availableBytes;

    status = WdfRequestRetrieveOutputBuffer(Request, sizeof(*triggeredMask), (PVOID*)&triggeredMask, NULL);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    KeAcquireSpinLock(&Port->Lock, &oldIrql);
    waitMask = Port->WaitMask;
    KeReleaseSpinLock(&Port->Lock, oldIrql);

    availableBytes = VspPortAvailableData(Port);

    *triggeredMask = 0;
    if ((waitMask & SERIAL_EV_RXCHAR) != 0 && availableBytes > 0) {
        *triggeredMask |= SERIAL_EV_RXCHAR;
    }

    *Information = sizeof(*triggeredMask);
    return STATUS_SUCCESS;
}

static NTSTATUS VspSerialSetDtrRts(VSP_PORT* Port, ULONG IoControlCode)
{
    KIRQL oldIrql;

    KeAcquireSpinLock(&Port->Lock, &oldIrql);
    switch (IoControlCode) {
    case IOCTL_SERIAL_SET_DTR:
        Port->DtrEnabled = TRUE;
        Port->HandFlow.ControlHandShake =
            (Port->HandFlow.ControlHandShake & ~SERIAL_DTR_MASK) | SERIAL_DTR_CONTROL;
        break;
    case IOCTL_SERIAL_CLR_DTR:
        Port->DtrEnabled = FALSE;
        Port->HandFlow.ControlHandShake =
            (Port->HandFlow.ControlHandShake & ~SERIAL_DTR_MASK);
        break;
    case IOCTL_SERIAL_SET_RTS:
        Port->RtsEnabled = TRUE;
        Port->HandFlow.FlowReplace =
            (Port->HandFlow.FlowReplace & ~SERIAL_RTS_MASK) | SERIAL_RTS_CONTROL;
        break;
    case IOCTL_SERIAL_CLR_RTS:
        Port->RtsEnabled = FALSE;
        Port->HandFlow.FlowReplace =
            (Port->HandFlow.FlowReplace & ~SERIAL_RTS_MASK);
        break;
    default:
        KeReleaseSpinLock(&Port->Lock, oldIrql);
        return STATUS_INVALID_DEVICE_REQUEST;
    }
    KeReleaseSpinLock(&Port->Lock, oldIrql);

    return STATUS_SUCCESS;
}

BOOLEAN VspSerialHandleIoctl(
    WDFREQUEST Request,
    ULONG IoControlCode,
    VSP_PORT* Port,
    NTSTATUS* Status,
    size_t* Information
)
{
    if (Status == NULL || Information == NULL) {
        return FALSE;
    }

    *Information = 0;

    if (Port == NULL) {
        *Status = STATUS_INVALID_DEVICE_REQUEST;
        return TRUE;
    }

    switch (IoControlCode) {
    case IOCTL_SERIAL_GET_PROPERTIES:
        *Status = VspSerialGetProperties(Request, Port, Information);
        return TRUE;
    case IOCTL_SERIAL_SET_QUEUE_SIZE:
        *Status = VspSerialSetQueueSize(Request, Port);
        return TRUE;
    case IOCTL_SERIAL_GET_BAUD_RATE:
        *Status = VspSerialGetBaudRate(Request, Port, Information);
        return TRUE;
    case IOCTL_SERIAL_SET_BAUD_RATE:
        *Status = VspSerialSetBaudRate(Request, Port);
        return TRUE;
    case IOCTL_SERIAL_GET_LINE_CONTROL:
        *Status = VspSerialGetLineControl(Request, Port, Information);
        return TRUE;
    case IOCTL_SERIAL_SET_LINE_CONTROL:
        *Status = VspSerialSetLineControl(Request, Port);
        return TRUE;
    case IOCTL_SERIAL_GET_TIMEOUTS:
        *Status = VspSerialGetTimeouts(Request, Port, Information);
        return TRUE;
    case IOCTL_SERIAL_SET_TIMEOUTS:
        *Status = VspSerialSetTimeouts(Request, Port);
        return TRUE;
    case IOCTL_SERIAL_GET_CHARS:
        *Status = VspSerialGetChars(Request, Port, Information);
        return TRUE;
    case IOCTL_SERIAL_SET_CHARS:
        *Status = VspSerialSetChars(Request, Port);
        return TRUE;
    case IOCTL_SERIAL_GET_HANDFLOW:
        *Status = VspSerialGetHandflow(Request, Port, Information);
        return TRUE;
    case IOCTL_SERIAL_SET_HANDFLOW:
        *Status = VspSerialSetHandflow(Request, Port);
        return TRUE;
    case IOCTL_SERIAL_PURGE:
        *Status = VspSerialPurge(Request, Port);
        return TRUE;
    case IOCTL_SERIAL_GET_COMMSTATUS:
        *Status = VspSerialGetCommStatus(Request, Port, Information);
        return TRUE;
    case IOCTL_SERIAL_GET_MODEMSTATUS:
        *Status = VspSerialGetModemStatus(Request, Port, Information);
        return TRUE;
    case IOCTL_SERIAL_GET_DTRRTS:
        *Status = VspSerialGetDtrRts(Request, Port, Information);
        return TRUE;
    case IOCTL_SERIAL_GET_WAIT_MASK:
        *Status = VspSerialGetWaitMask(Request, Port, Information);
        return TRUE;
    case IOCTL_SERIAL_SET_WAIT_MASK:
        *Status = VspSerialSetWaitMask(Request, Port);
        return TRUE;
    case IOCTL_SERIAL_WAIT_ON_MASK:
        *Status = VspSerialWaitOnMask(Request, Port, Information);
        return TRUE;
    case IOCTL_SERIAL_SET_DTR:
    case IOCTL_SERIAL_CLR_DTR:
    case IOCTL_SERIAL_SET_RTS:
    case IOCTL_SERIAL_CLR_RTS:
        *Status = VspSerialSetDtrRts(Port, IoControlCode);
        return TRUE;
    default:
        return FALSE;
    }
}
