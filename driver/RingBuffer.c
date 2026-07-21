#include "RingBuffer.h"

#define VSP_POOL_TAG 'BpsV'

NTSTATUS VspRingBufferInitialize(VSP_RING_BUFFER* Buffer, ULONG Capacity)
{
    if (Buffer == NULL || Capacity == 0) {
        return STATUS_INVALID_PARAMETER;
    }

    RtlZeroMemory(Buffer, sizeof(*Buffer));
    Buffer->Data = (PUCHAR)ExAllocatePool2(POOL_FLAG_NON_PAGED, Capacity, VSP_POOL_TAG);
    if (Buffer->Data == NULL) {
        return STATUS_INSUFFICIENT_RESOURCES;
    }

    Buffer->Capacity = Capacity;
    return STATUS_SUCCESS;
}

VOID VspRingBufferDestroy(VSP_RING_BUFFER* Buffer)
{
    if (Buffer == NULL) {
        return;
    }

    if (Buffer->Data != NULL) {
        ExFreePoolWithTag(Buffer->Data, VSP_POOL_TAG);
    }

    RtlZeroMemory(Buffer, sizeof(*Buffer));
}

ULONG VspRingBufferWrite(VSP_RING_BUFFER* Buffer, const UCHAR* Source, ULONG Length)
{
    ULONG written = 0;

    if (Buffer == NULL || Source == NULL || Buffer->Data == NULL) {
        return 0;
    }

    while (written < Length && Buffer->Used < Buffer->Capacity) {
        Buffer->Data[Buffer->WriteIndex] = Source[written];
        Buffer->WriteIndex = (Buffer->WriteIndex + 1) % Buffer->Capacity;
        Buffer->Used++;
        written++;
    }

    return written;
}

ULONG VspRingBufferRead(VSP_RING_BUFFER* Buffer, UCHAR* Target, ULONG Length)
{
    ULONG read = 0;

    if (Buffer == NULL || Target == NULL || Buffer->Data == NULL) {
        return 0;
    }

    while (read < Length && Buffer->Used > 0) {
        Target[read] = Buffer->Data[Buffer->ReadIndex];
        Buffer->ReadIndex = (Buffer->ReadIndex + 1) % Buffer->Capacity;
        Buffer->Used--;
        read++;
    }

    return read;
}

ULONG VspRingBufferAvailable(const VSP_RING_BUFFER* Buffer)
{
    return Buffer == NULL ? 0 : Buffer->Used;
}

ULONG VspRingBufferFree(const VSP_RING_BUFFER* Buffer)
{
    if (Buffer == NULL || Buffer->Capacity < Buffer->Used) {
        return 0;
    }

    return Buffer->Capacity - Buffer->Used;
}

VOID VspRingBufferClear(VSP_RING_BUFFER* Buffer)
{
    if (Buffer == NULL) {
        return;
    }

    Buffer->ReadIndex = 0;
    Buffer->WriteIndex = 0;
    Buffer->Used = 0;
}
