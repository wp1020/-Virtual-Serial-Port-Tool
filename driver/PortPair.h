#pragma once

#include "Port.h"
#include "Public.h"

typedef struct _VSP_PORT_PAIR {
    VSP_PORT PortA;
    VSP_PORT PortB;
    BOOLEAN Enabled;
    KSPIN_LOCK Lock;
} VSP_PORT_PAIR;

NTSTATUS VspPortPairInitialize(VSP_PORT_PAIR* Pair, PCWSTR PortAName, PCWSTR PortBName);
VOID VspPortPairDestroy(VSP_PORT_PAIR* Pair);
VSP_PORT* VspPortPairFind(VSP_PORT_PAIR* Pair, PCWSTR Name);
VSP_PORT* VspPortPairFindUnicode(VSP_PORT_PAIR* Pair, PCUNICODE_STRING Name);
VSP_PORT* VspPortPairPeer(VSP_PORT_PAIR* Pair, VSP_PORT* Port);
NTSTATUS VspPortPairTransfer(
    VSP_PORT_PAIR* Pair,
    VSP_PORT* Source,
    const UCHAR* Data,
    ULONG Length,
    ULONG* Written
);
VOID VspPortPairQueryStatus(VSP_PORT_PAIR* Pair, VSP_STATUS_INFO* Status);
BOOLEAN VspPortPairIsEnabled(VSP_PORT_PAIR* Pair);
VOID VspPortPairSetEnabled(VSP_PORT_PAIR* Pair, BOOLEAN Enabled);
