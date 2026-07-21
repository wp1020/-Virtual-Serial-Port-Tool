#pragma once

#include <ntddk.h>

typedef struct _VSP_RING_BUFFER {
    PUCHAR Data;
    ULONG Capacity;
    ULONG ReadIndex;
    ULONG WriteIndex;
    ULONG Used;
} VSP_RING_BUFFER;

NTSTATUS VspRingBufferInitialize(VSP_RING_BUFFER* Buffer, ULONG Capacity);
VOID VspRingBufferDestroy(VSP_RING_BUFFER* Buffer);
ULONG VspRingBufferWrite(VSP_RING_BUFFER* Buffer, const UCHAR* Source, ULONG Length);
ULONG VspRingBufferRead(VSP_RING_BUFFER* Buffer, UCHAR* Target, ULONG Length);
ULONG VspRingBufferAvailable(const VSP_RING_BUFFER* Buffer);
ULONG VspRingBufferFree(const VSP_RING_BUFFER* Buffer);
VOID VspRingBufferClear(VSP_RING_BUFFER* Buffer);
