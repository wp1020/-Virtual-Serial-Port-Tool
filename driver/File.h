#pragma once

#include <ntddk.h>
#include <wdf.h>

#include "Port.h"

typedef struct _VSP_FILE_CONTEXT {
    VSP_PORT* Port;
} VSP_FILE_CONTEXT;

WDF_DECLARE_CONTEXT_TYPE_WITH_NAME(VSP_FILE_CONTEXT, VspGetFileContext)

EVT_WDF_DEVICE_FILE_CREATE VspEvtDeviceFileCreate;
EVT_WDF_FILE_CLEANUP VspEvtFileCleanup;

