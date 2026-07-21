#include "Queue.h"

#include "Device.h"
#include "File.h"
#include "Ioctl.h"
#include "SerialCompat.h"

NTSTATUS VspCreateDefaultQueue(WDFDEVICE Device)
{
    WDF_IO_QUEUE_CONFIG queueConfig;
    WDF_OBJECT_ATTRIBUTES queueAttributes;

    WDF_IO_QUEUE_CONFIG_INIT_DEFAULT_QUEUE(&queueConfig, WdfIoQueueDispatchSequential);
    queueConfig.EvtIoRead = VspEvtIoRead;
    queueConfig.EvtIoWrite = VspEvtIoWrite;
    queueConfig.EvtIoDeviceControl = VspEvtIoDeviceControl;

    WDF_OBJECT_ATTRIBUTES_INIT(&queueAttributes);

    return WdfIoQueueCreate(Device, &queueConfig, &queueAttributes, WDF_NO_HANDLE);
}

VOID VspEvtIoRead(WDFQUEUE Queue, WDFREQUEST Request, size_t Length)
{
    NTSTATUS status;
    PVOID outputBuffer;
    size_t outputBufferLength;
    ULONG requestedLength;
    ULONG bytesRead;
    WDFDEVICE device;
    VSP_DEVICE_CONTEXT* deviceContext;
    WDFFILEOBJECT fileObject;
    VSP_FILE_CONTEXT* fileContext;

    device = WdfIoQueueGetDevice(Queue);
    deviceContext = VspGetDeviceContext(device);
    if (deviceContext->SharedState == NULL) {
        WdfRequestCompleteWithInformation(Request, STATUS_INVALID_DEVICE_REQUEST, 0);
        return;
    }

    fileObject = WdfRequestGetFileObject(Request);
    if (fileObject == NULL) {
        WdfRequestCompleteWithInformation(Request, STATUS_INVALID_DEVICE_REQUEST, 0);
        return;
    }

    fileContext = VspGetFileContext(fileObject);
    if (fileContext->Port == NULL) {
        WdfRequestCompleteWithInformation(Request, STATUS_INVALID_DEVICE_REQUEST, 0);
        return;
    }

    if (!VspPortPairIsEnabled(&deviceContext->SharedState->PortPair)) {
        WdfRequestCompleteWithInformation(Request, STATUS_DEVICE_NOT_READY, 0);
        return;
    }

    if (Length == 0) {
        WdfRequestCompleteWithInformation(Request, STATUS_SUCCESS, 0);
        return;
    }

    if (Length > MAXULONG) {
        WdfRequestCompleteWithInformation(Request, STATUS_INVALID_BUFFER_SIZE, 0);
        return;
    }

    status = WdfRequestRetrieveOutputBuffer(Request, Length, &outputBuffer, &outputBufferLength);
    if (!NT_SUCCESS(status)) {
        WdfRequestCompleteWithInformation(Request, status, 0);
        return;
    }

    if (outputBufferLength > MAXULONG) {
        WdfRequestCompleteWithInformation(Request, STATUS_INVALID_BUFFER_SIZE, 0);
        return;
    }

    requestedLength = (ULONG)Length;
    if (outputBufferLength < Length) {
        requestedLength = (ULONG)outputBufferLength;
    }

    bytesRead = VspPortRead(fileContext->Port, (UCHAR*)outputBuffer, requestedLength);
    if (bytesRead == 0) {
        WdfRequestCompleteWithInformation(Request, STATUS_SUCCESS, 0);
        return;
    }

    WdfRequestCompleteWithInformation(Request, STATUS_SUCCESS, bytesRead);
}

VOID VspEvtIoWrite(WDFQUEUE Queue, WDFREQUEST Request, size_t Length)
{
    NTSTATUS status;
    PVOID inputBuffer;
    size_t inputBufferLength;
    ULONG requestedLength;
    ULONG bytesWritten;
    WDFDEVICE device;
    VSP_DEVICE_CONTEXT* deviceContext;
    WDFFILEOBJECT fileObject;
    VSP_FILE_CONTEXT* fileContext;

    device = WdfIoQueueGetDevice(Queue);
    deviceContext = VspGetDeviceContext(device);
    if (deviceContext->SharedState == NULL) {
        WdfRequestCompleteWithInformation(Request, STATUS_INVALID_DEVICE_REQUEST, 0);
        return;
    }

    fileObject = WdfRequestGetFileObject(Request);
    if (fileObject == NULL) {
        WdfRequestCompleteWithInformation(Request, STATUS_INVALID_DEVICE_REQUEST, 0);
        return;
    }

    fileContext = VspGetFileContext(fileObject);
    if (fileContext->Port == NULL) {
        WdfRequestCompleteWithInformation(Request, STATUS_INVALID_DEVICE_REQUEST, 0);
        return;
    }

    if (Length == 0) {
        WdfRequestCompleteWithInformation(Request, STATUS_SUCCESS, 0);
        return;
    }

    if (Length > MAXULONG) {
        WdfRequestCompleteWithInformation(Request, STATUS_INVALID_BUFFER_SIZE, 0);
        return;
    }

    status = WdfRequestRetrieveInputBuffer(Request, Length, &inputBuffer, &inputBufferLength);
    if (!NT_SUCCESS(status)) {
        WdfRequestCompleteWithInformation(Request, status, 0);
        return;
    }

    if (inputBufferLength > MAXULONG) {
        WdfRequestCompleteWithInformation(Request, STATUS_INVALID_BUFFER_SIZE, 0);
        return;
    }

    requestedLength = (ULONG)Length;
    if (inputBufferLength < Length) {
        requestedLength = (ULONG)inputBufferLength;
    }

    status = VspPortPairTransfer(
        &deviceContext->SharedState->PortPair,
        fileContext->Port,
        (const UCHAR*)inputBuffer,
        requestedLength,
        &bytesWritten
    );

    WdfRequestCompleteWithInformation(Request, status, bytesWritten);
}

VOID VspEvtIoDeviceControl(
    WDFQUEUE Queue,
    WDFREQUEST Request,
    size_t OutputBufferLength,
    size_t InputBufferLength,
    ULONG IoControlCode
)
{
    NTSTATUS status;
    size_t information = 0;
    WDFDEVICE device;
    WDFFILEOBJECT fileObject;
    VSP_DEVICE_CONTEXT* context;
    VSP_FILE_CONTEXT* fileContext = NULL;

    UNREFERENCED_PARAMETER(InputBufferLength);
    UNREFERENCED_PARAMETER(OutputBufferLength);

    device = WdfIoQueueGetDevice(Queue);
    context = VspGetDeviceContext(device);
    if (context->SharedState == NULL) {
        WdfRequestCompleteWithInformation(Request, STATUS_INVALID_DEVICE_REQUEST, 0);
        return;
    }

    fileObject = WdfRequestGetFileObject(Request);
    if (fileObject != NULL) {
        fileContext = VspGetFileContext(fileObject);
    }

    switch (IoControlCode) {
    case IOCTL_VSP_QUERY_VERSION:
    {
        VSP_VERSION_INFO* version;

        status = WdfRequestRetrieveOutputBuffer(
            Request,
            sizeof(*version),
            (PVOID*)&version,
            NULL
        );
        if (NT_SUCCESS(status)) {
            version->Major = VSP_DRIVER_VERSION_MAJOR;
            version->Minor = VSP_DRIVER_VERSION_MINOR;
            information = sizeof(*version);
        }
        break;
    }

    case IOCTL_VSP_QUERY_STATUS:
    {
        VSP_STATUS_INFO* statusInfo;

        status = WdfRequestRetrieveOutputBuffer(
            Request,
            sizeof(*statusInfo),
            (PVOID*)&statusInfo,
            NULL
        );
        if (NT_SUCCESS(status)) {
            VspPortPairQueryStatus(&context->SharedState->PortPair, statusInfo);
            information = sizeof(*statusInfo);
        }
        break;
    }

    case IOCTL_VSP_SET_ENABLED:
    {
        VSP_ENABLE_INFO* enableInfo;

        status = WdfRequestRetrieveInputBuffer(
            Request,
            sizeof(*enableInfo),
            (PVOID*)&enableInfo,
            NULL
        );
        if (NT_SUCCESS(status)) {
            VspPortPairSetEnabled(
                &context->SharedState->PortPair,
                enableInfo->Enabled != 0
            );
            information = 0;
        }
        break;
    }

    default:
        if (!VspSerialHandleIoctl(
            Request,
            IoControlCode,
            fileContext == NULL ? NULL : fileContext->Port,
            &status,
            &information
        )) {
            status = STATUS_INVALID_DEVICE_REQUEST;
        }
        break;
    }

    WdfRequestCompleteWithInformation(Request, status, information);
}
