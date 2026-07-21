#pragma once

#include <ntddk.h>
#include <ntddser.h>

#include "RingBuffer.h"

typedef struct _VSP_PORT {
    WCHAR Name[16];
    BOOLEAN IsOpen;
    SERIAL_BAUD_RATE BaudRate;
    SERIAL_LINE_CONTROL LineControl;
    SERIAL_TIMEOUTS Timeouts;
    SERIAL_HANDFLOW HandFlow;
    SERIAL_CHARS Chars;
    ULONG WaitMask;
    BOOLEAN DtrEnabled;
    BOOLEAN RtsEnabled;
    VSP_RING_BUFFER RxBuffer;
    KSPIN_LOCK Lock;
    ULONGLONG TxBytes;
    ULONGLONG RxBytes;
    ULONGLONG OverflowCount;
} VSP_PORT;

NTSTATUS VspPortInitialize(VSP_PORT* Port, PCWSTR Name, ULONG BufferSize);
VOID VspPortDestroy(VSP_PORT* Port);
BOOLEAN VspPortTryOpen(VSP_PORT* Port);
VOID VspPortClose(VSP_PORT* Port);
VOID VspPortClear(VSP_PORT* Port);
ULONG VspPortRead(VSP_PORT* Port, UCHAR* Target, ULONG Length);
ULONG VspPortAvailableData(VSP_PORT* Port);
