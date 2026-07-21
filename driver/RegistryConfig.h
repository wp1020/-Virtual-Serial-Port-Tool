#pragma once

#include <ntddk.h>

NTSTATUS VspReadPortConfiguration(
    _Out_writes_(PortACharacters) PWCHAR PortA,
    _In_ size_t PortACharacters,
    _Out_writes_(PortBCharacters) PWCHAR PortB,
    _In_ size_t PortBCharacters
);

NTSTATUS VspPublishSerialCommMappings(
    _In_ PCWSTR DeviceNameA,
    _In_ PCWSTR PortNameA,
    _In_ PCWSTR DeviceNameB,
    _In_ PCWSTR PortNameB
);

VOID VspRemoveSerialCommMappings(
    _In_ PCWSTR DeviceNameA,
    _In_ PCWSTR DeviceNameB
);
