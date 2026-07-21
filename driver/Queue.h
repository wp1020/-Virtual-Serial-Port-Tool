#pragma once

#include <ntddk.h>
#include <wdf.h>

NTSTATUS VspCreateDefaultQueue(WDFDEVICE Device);

EVT_WDF_IO_QUEUE_IO_READ VspEvtIoRead;
EVT_WDF_IO_QUEUE_IO_WRITE VspEvtIoWrite;
EVT_WDF_IO_QUEUE_IO_DEVICE_CONTROL VspEvtIoDeviceControl;
