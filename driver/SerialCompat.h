#pragma once

#include <ntddk.h>
#include <ntddser.h>
#include <wdf.h>

#include "Port.h"

BOOLEAN VspSerialHandleIoctl(
    WDFREQUEST Request,
    ULONG IoControlCode,
    VSP_PORT* Port,
    NTSTATUS* Status,
    size_t* Information
);

