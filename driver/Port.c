#include "Port.h"

#include <ntstrsafe.h>

NTSTATUS VspPortInitialize(VSP_PORT* Port, PCWSTR Name, ULONG BufferSize)
{
    NTSTATUS status;

    if (Port == NULL || Name == NULL) {
        return STATUS_INVALID_PARAMETER;
    }

    RtlZeroMemory(Port, sizeof(*Port));
    status = RtlStringCchCopyW(Port->Name, RTL_NUMBER_OF(Port->Name), Name);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    KeInitializeSpinLock(&Port->Lock);

    Port->BaudRate.BaudRate = 115200;
    Port->LineControl.StopBits = STOP_BIT_1;
    Port->LineControl.Parity = NO_PARITY;
    Port->LineControl.WordLength = 8;
    Port->Timeouts.ReadIntervalTimeout = MAXULONG;
    Port->Timeouts.ReadTotalTimeoutMultiplier = 0;
    Port->Timeouts.ReadTotalTimeoutConstant = 0;
    Port->Timeouts.WriteTotalTimeoutMultiplier = 0;
    Port->Timeouts.WriteTotalTimeoutConstant = 0;
    Port->HandFlow.ControlHandShake = SERIAL_DTR_CONTROL;
    Port->HandFlow.FlowReplace = SERIAL_RTS_CONTROL;
    Port->HandFlow.XonLimit = 512;
    Port->HandFlow.XoffLimit = 2048;
    Port->Chars.EofChar = 0;
    Port->Chars.ErrorChar = 0;
    Port->Chars.BreakChar = 0;
    Port->Chars.EventChar = 0;
    Port->Chars.XonChar = 0x11;
    Port->Chars.XoffChar = 0x13;
    Port->WaitMask = 0;

    status = VspRingBufferInitialize(&Port->RxBuffer, BufferSize);
    if (!NT_SUCCESS(status)) {
        RtlZeroMemory(Port, sizeof(*Port));
    }

    return status;
}

VOID VspPortDestroy(VSP_PORT* Port)
{
    if (Port == NULL) {
        return;
    }

    VspRingBufferDestroy(&Port->RxBuffer);
    RtlZeroMemory(Port, sizeof(*Port));
}

BOOLEAN VspPortTryOpen(VSP_PORT* Port)
{
    KIRQL oldIrql;
    BOOLEAN opened = FALSE;

    if (Port == NULL) {
        return FALSE;
    }

    KeAcquireSpinLock(&Port->Lock, &oldIrql);
    if (!Port->IsOpen) {
        Port->IsOpen = TRUE;
        opened = TRUE;
    }
    KeReleaseSpinLock(&Port->Lock, oldIrql);

    return opened;
}

VOID VspPortClose(VSP_PORT* Port)
{
    KIRQL oldIrql;

    if (Port == NULL) {
        return;
    }

    KeAcquireSpinLock(&Port->Lock, &oldIrql);
    Port->IsOpen = FALSE;
    KeReleaseSpinLock(&Port->Lock, oldIrql);
}

VOID VspPortClear(VSP_PORT* Port)
{
    KIRQL oldIrql;

    if (Port == NULL) {
        return;
    }

    KeAcquireSpinLock(&Port->Lock, &oldIrql);
    VspRingBufferClear(&Port->RxBuffer);
    KeReleaseSpinLock(&Port->Lock, oldIrql);
}

ULONG VspPortRead(VSP_PORT* Port, UCHAR* Target, ULONG Length)
{
    KIRQL oldIrql;
    ULONG bytesRead;

    if (Port == NULL || Target == NULL || Length == 0) {
        return 0;
    }

    KeAcquireSpinLock(&Port->Lock, &oldIrql);
    bytesRead = VspRingBufferRead(&Port->RxBuffer, Target, Length);
    KeReleaseSpinLock(&Port->Lock, oldIrql);

    return bytesRead;
}

ULONG VspPortAvailableData(VSP_PORT* Port)
{
    KIRQL oldIrql;
    ULONG available;

    if (Port == NULL) {
        return 0;
    }

    KeAcquireSpinLock(&Port->Lock, &oldIrql);
    available = VspRingBufferAvailable(&Port->RxBuffer);
    KeReleaseSpinLock(&Port->Lock, oldIrql);

    return available;
}
