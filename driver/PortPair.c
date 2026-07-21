#include "PortPair.h"

#include <ntstrsafe.h>

static BOOLEAN VspPortNameEquals(PCWSTR Left, PCWSTR Right)
{
    UNICODE_STRING leftName;
    UNICODE_STRING rightName;

    if (Left == NULL || Right == NULL) {
        return FALSE;
    }

    RtlInitUnicodeString(&leftName, Left);
    RtlInitUnicodeString(&rightName, Right);
    return RtlEqualUnicodeString(&leftName, &rightName, TRUE);
}

NTSTATUS VspPortPairInitialize(VSP_PORT_PAIR* Pair, PCWSTR PortAName, PCWSTR PortBName)
{
    NTSTATUS status;

    if (Pair == NULL || PortAName == NULL || PortBName == NULL) {
        return STATUS_INVALID_PARAMETER;
    }

    RtlZeroMemory(Pair, sizeof(*Pair));
    KeInitializeSpinLock(&Pair->Lock);
    Pair->Enabled = FALSE;

    status = VspPortInitialize(&Pair->PortA, PortAName, VSP_RING_BUFFER_SIZE);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    status = VspPortInitialize(&Pair->PortB, PortBName, VSP_RING_BUFFER_SIZE);
    if (!NT_SUCCESS(status)) {
        VspPortDestroy(&Pair->PortA);
        RtlZeroMemory(Pair, sizeof(*Pair));
        return status;
    }

    return STATUS_SUCCESS;
}

VOID VspPortPairDestroy(VSP_PORT_PAIR* Pair)
{
    if (Pair == NULL) {
        return;
    }

    VspPortDestroy(&Pair->PortA);
    VspPortDestroy(&Pair->PortB);
    RtlZeroMemory(Pair, sizeof(*Pair));
}

VSP_PORT* VspPortPairFind(VSP_PORT_PAIR* Pair, PCWSTR Name)
{
    if (Pair == NULL || Name == NULL) {
        return NULL;
    }

    if (VspPortNameEquals(Pair->PortA.Name, Name)) {
        return &Pair->PortA;
    }

    if (VspPortNameEquals(Pair->PortB.Name, Name)) {
        return &Pair->PortB;
    }

    return NULL;
}

VSP_PORT* VspPortPairFindUnicode(VSP_PORT_PAIR* Pair, PCUNICODE_STRING Name)
{
    UNICODE_STRING portAName;
    UNICODE_STRING portBName;

    if (Pair == NULL || Name == NULL || Name->Length == 0) {
        return NULL;
    }

    RtlInitUnicodeString(&portAName, Pair->PortA.Name);
    if (RtlEqualUnicodeString(&portAName, Name, TRUE)) {
        return &Pair->PortA;
    }

    RtlInitUnicodeString(&portBName, Pair->PortB.Name);
    if (RtlEqualUnicodeString(&portBName, Name, TRUE)) {
        return &Pair->PortB;
    }

    return NULL;
}

VSP_PORT* VspPortPairPeer(VSP_PORT_PAIR* Pair, VSP_PORT* Port)
{
    if (Pair == NULL || Port == NULL) {
        return NULL;
    }

    if (Port == &Pair->PortA) {
        return &Pair->PortB;
    }

    if (Port == &Pair->PortB) {
        return &Pair->PortA;
    }

    return NULL;
}

NTSTATUS VspPortPairTransfer(
    VSP_PORT_PAIR* Pair,
    VSP_PORT* Source,
    const UCHAR* Data,
    ULONG Length,
    ULONG* Written
)
{
    KIRQL oldIrql;
    ULONG bytesWritten;
    VSP_PORT* peer;

    if (Written != NULL) {
        *Written = 0;
    }

    if (Pair == NULL || Source == NULL || Data == NULL) {
        return STATUS_INVALID_PARAMETER;
    }

    if (Length == 0) {
        return STATUS_SUCCESS;
    }

    if (!VspPortPairIsEnabled(Pair)) {
        return STATUS_DEVICE_NOT_READY;
    }

    peer = VspPortPairPeer(Pair, Source);
    if (peer == NULL) {
        return STATUS_INVALID_PARAMETER;
    }

    KeAcquireSpinLock(&peer->Lock, &oldIrql);
    bytesWritten = VspRingBufferWrite(&peer->RxBuffer, Data, Length);
    peer->RxBytes += bytesWritten;
    if (bytesWritten < Length) {
        peer->OverflowCount++;
    }
    KeReleaseSpinLock(&peer->Lock, oldIrql);

    KeAcquireSpinLock(&Source->Lock, &oldIrql);
    Source->TxBytes += bytesWritten;
    KeReleaseSpinLock(&Source->Lock, oldIrql);

    if (Written != NULL) {
        *Written = bytesWritten;
    }

    return bytesWritten == Length ? STATUS_SUCCESS : STATUS_BUFFER_OVERFLOW;
}

VOID VspPortPairQueryStatus(VSP_PORT_PAIR* Pair, VSP_STATUS_INFO* Status)
{
    KIRQL oldIrql;
    BOOLEAN portAOpen;
    BOOLEAN portBOpen;
    ULONGLONG portATxBytes;
    ULONGLONG portARxBytes;
    ULONGLONG portBTxBytes;
    ULONGLONG portBRxBytes;
    ULONGLONG overflowCount;
    BOOLEAN enabled;

    if (Pair == NULL || Status == NULL) {
        return;
    }

    enabled = VspPortPairIsEnabled(Pair);

    KeAcquireSpinLock(&Pair->PortA.Lock, &oldIrql);
    portAOpen = Pair->PortA.IsOpen;
    portATxBytes = Pair->PortA.TxBytes;
    portARxBytes = Pair->PortA.RxBytes;
    overflowCount = Pair->PortA.OverflowCount;
    KeReleaseSpinLock(&Pair->PortA.Lock, oldIrql);

    KeAcquireSpinLock(&Pair->PortB.Lock, &oldIrql);
    portBOpen = Pair->PortB.IsOpen;
    portBTxBytes = Pair->PortB.TxBytes;
    portBRxBytes = Pair->PortB.RxBytes;
    overflowCount += Pair->PortB.OverflowCount;
    KeReleaseSpinLock(&Pair->PortB.Lock, oldIrql);

    RtlZeroMemory(Status, sizeof(*Status));
    Status->PortPairCount = 1;
    Status->Enabled = enabled ? 1U : 0U;
    Status->PortAOpen = portAOpen ? 1U : 0U;
    Status->PortBOpen = portBOpen ? 1U : 0U;
    RtlStringCchCopyW(Status->PortAName, RTL_NUMBER_OF(Status->PortAName), Pair->PortA.Name);
    RtlStringCchCopyW(Status->PortBName, RTL_NUMBER_OF(Status->PortBName), Pair->PortB.Name);
    Status->PortATxBytes = portATxBytes;
    Status->PortARxBytes = portARxBytes;
    Status->PortBTxBytes = portBTxBytes;
    Status->PortBRxBytes = portBRxBytes;
    Status->OverflowCount = overflowCount;
}

BOOLEAN VspPortPairIsEnabled(VSP_PORT_PAIR* Pair)
{
    KIRQL oldIrql;
    BOOLEAN enabled;

    if (Pair == NULL) {
        return FALSE;
    }

    KeAcquireSpinLock(&Pair->Lock, &oldIrql);
    enabled = Pair->Enabled;
    KeReleaseSpinLock(&Pair->Lock, oldIrql);

    return enabled;
}

VOID VspPortPairSetEnabled(VSP_PORT_PAIR* Pair, BOOLEAN Enabled)
{
    KIRQL oldIrql;

    if (Pair == NULL) {
        return;
    }

    KeAcquireSpinLock(&Pair->Lock, &oldIrql);
    Pair->Enabled = Enabled;
    KeReleaseSpinLock(&Pair->Lock, oldIrql);
}
