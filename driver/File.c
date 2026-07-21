#include "File.h"

#include "Device.h"

static VSP_PORT* VspFindPortForFileName(VSP_DEVICE_CONTEXT* DeviceContext, PUNICODE_STRING FileName)
{
    UNICODE_STRING candidateName;
    USHORT offset;

    if (DeviceContext == NULL || DeviceContext->SharedState == NULL ||
        FileName == NULL || FileName->Buffer == NULL || FileName->Length == 0) {
        return NULL;
    }

    for (offset = 0; offset < FileName->Length; offset += sizeof(WCHAR)) {
        WCHAR current;

        current = FileName->Buffer[offset / sizeof(WCHAR)];
        if (current == L'\\' || current == L'/') {
            candidateName.Buffer = &FileName->Buffer[(offset / sizeof(WCHAR)) + 1];
            candidateName.Length = (USHORT)(FileName->Length - offset - sizeof(WCHAR));
            candidateName.MaximumLength = candidateName.Length;

            if (candidateName.Length > 0) {
                VSP_PORT* port;

                port = VspPortPairFindUnicode(&DeviceContext->SharedState->PortPair, &candidateName);
                if (port != NULL) {
                    return port;
                }
            }
        }
    }

    return VspPortPairFindUnicode(&DeviceContext->SharedState->PortPair, FileName);
}

VOID VspEvtDeviceFileCreate(WDFDEVICE Device, WDFREQUEST Request, WDFFILEOBJECT FileObject)
{
    NTSTATUS status = STATUS_SUCCESS;
    VSP_DEVICE_CONTEXT* deviceContext;
    VSP_FILE_CONTEXT* fileContext;
    PUNICODE_STRING fileName;
    VSP_PORT* port;

    deviceContext = VspGetDeviceContext(Device);
    fileContext = VspGetFileContext(FileObject);
    fileContext->Port = NULL;

    port = deviceContext->DefaultPort;
    if (port == NULL) {
        fileName = WdfFileObjectGetFileName(FileObject);
        port = VspFindPortForFileName(deviceContext, fileName);
    }

    if (port != NULL) {
        if (!VspPortPairIsEnabled(&deviceContext->SharedState->PortPair)) {
            status = STATUS_DEVICE_NOT_READY;
        } else if (VspPortTryOpen(port)) {
            fileContext->Port = port;
        } else {
            status = STATUS_DEVICE_BUSY;
        }
    }

    WdfRequestComplete(Request, status);
}

VOID VspEvtFileCleanup(WDFFILEOBJECT FileObject)
{
    VSP_FILE_CONTEXT* fileContext;

    fileContext = VspGetFileContext(FileObject);
    if (fileContext->Port != NULL) {
        VspPortClose(fileContext->Port);
        fileContext->Port = NULL;
    }
}
