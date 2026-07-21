#pragma once

#include <ntddk.h>
#include <wdf.h>

#include "PortPair.h"

typedef struct _VSP_SHARED_STATE {
    VSP_PORT_PAIR PortPair;
    WDFDEVICE PortADevice;
    WDFDEVICE PortBDevice;
} VSP_SHARED_STATE;

typedef struct _VSP_DEVICE_CONTEXT {
    VSP_SHARED_STATE* SharedState;
    VSP_PORT* DefaultPort;
    BOOLEAN OwnsSharedState;
} VSP_DEVICE_CONTEXT;

WDF_DECLARE_CONTEXT_TYPE_WITH_NAME(VSP_DEVICE_CONTEXT, VspGetDeviceContext)

EVT_WDF_OBJECT_CONTEXT_CLEANUP VspEvtDeviceContextCleanup;

NTSTATUS VspCreateDevice(WDFDRIVER Driver);
NTSTATUS VspCreatePortDevice(
    WDFDRIVER Driver,
    VSP_SHARED_STATE* SharedState,
    VSP_PORT* DefaultPort,
    PCWSTR DeviceName,
    PCWSTR SymbolicLinkName
);
