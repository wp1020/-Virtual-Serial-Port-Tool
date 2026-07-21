#include "Device.h"

#include "File.h"
#include "Queue.h"
#include "RegistryConfig.h"
#include <wdmsec.h>
#include <ntstrsafe.h>

#define VSP_PORT_A_DEVICE_NAME L"\\Device\\VspComA"
#define VSP_PORT_B_DEVICE_NAME L"\\Device\\VspComB"

static NTSTATUS VspBuildDosDeviceName(
    _Out_writes_(DestinationCharacters) PWCHAR Destination,
    _In_ size_t DestinationCharacters,
    _In_ PCWSTR PortName
)
{
    NTSTATUS status;

    status = RtlStringCchCopyW(Destination, DestinationCharacters, L"\\DosDevices\\Global\\");
    if (!NT_SUCCESS(status)) {
        return status;
    }

    return RtlStringCchCatW(Destination, DestinationCharacters, PortName);
}

NTSTATUS VspCreateDevice(WDFDRIVER Driver)
{
    NTSTATUS status;
    PWDFDEVICE_INIT deviceInit;
    WDF_OBJECT_ATTRIBUTES attributes;
    WDF_FILEOBJECT_CONFIG fileObjectConfig;
    WDF_OBJECT_ATTRIBUTES fileObjectAttributes;
    WDFDEVICE device;
    VSP_DEVICE_CONTEXT* context;
    VSP_SHARED_STATE* sharedState;
    WCHAR portAName[16];
    WCHAR portBName[16];
    WCHAR portASymbolicLinkName[48];
    WCHAR portBSymbolicLinkName[48];
    DECLARE_CONST_UNICODE_STRING(deviceName, L"\\Device\\VspControl");
    DECLARE_CONST_UNICODE_STRING(symbolicLinkName, L"\\DosDevices\\VspControl");

    if (Driver == NULL) {
        return STATUS_INVALID_PARAMETER;
    }

    deviceInit = WdfControlDeviceInitAllocate(Driver, &SDDL_DEVOBJ_SYS_ALL_ADM_RWX_WORLD_RW_RES_R);
    if (deviceInit == NULL) {
        return STATUS_INSUFFICIENT_RESOURCES;
    }

    status = WdfDeviceInitAssignName(deviceInit, &deviceName);
    if (!NT_SUCCESS(status)) {
        WdfDeviceInitFree(deviceInit);
        return status;
    }

    WdfDeviceInitSetDeviceType(deviceInit, FILE_DEVICE_SERIAL_PORT);
    WDF_FILEOBJECT_CONFIG_INIT(
        &fileObjectConfig,
        VspEvtDeviceFileCreate,
        WDF_NO_EVENT_CALLBACK,
        VspEvtFileCleanup
    );
    WDF_OBJECT_ATTRIBUTES_INIT_CONTEXT_TYPE(&fileObjectAttributes, VSP_FILE_CONTEXT);
    WdfDeviceInitSetFileObjectConfig(deviceInit, &fileObjectConfig, &fileObjectAttributes);

    WDF_OBJECT_ATTRIBUTES_INIT_CONTEXT_TYPE(&attributes, VSP_DEVICE_CONTEXT);
    attributes.EvtCleanupCallback = VspEvtDeviceContextCleanup;

    status = WdfDeviceCreate(&deviceInit, &attributes, &device);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    context = VspGetDeviceContext(device);
    sharedState = (VSP_SHARED_STATE*)ExAllocatePool2(
        POOL_FLAG_NON_PAGED,
        sizeof(*sharedState),
        'SpsV'
    );
    if (sharedState == NULL) {
        return STATUS_INSUFFICIENT_RESOURCES;
    }

    RtlZeroMemory(sharedState, sizeof(*sharedState));
    status = VspReadPortConfiguration(
        portAName,
        RTL_NUMBER_OF(portAName),
        portBName,
        RTL_NUMBER_OF(portBName)
    );
    if (!NT_SUCCESS(status)) {
        ExFreePoolWithTag(sharedState, 'SpsV');
        return status;
    }

    status = VspPortPairInitialize(&sharedState->PortPair, portAName, portBName);
    if (!NT_SUCCESS(status)) {
        ExFreePoolWithTag(sharedState, 'SpsV');
        return status;
    }

    context->SharedState = sharedState;
    context->DefaultPort = NULL;
    context->OwnsSharedState = TRUE;

    status = WdfDeviceCreateSymbolicLink(device, &symbolicLinkName);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    status = VspCreateDefaultQueue(device);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    status = VspBuildDosDeviceName(
        portASymbolicLinkName,
        RTL_NUMBER_OF(portASymbolicLinkName),
        sharedState->PortPair.PortA.Name
    );
    if (!NT_SUCCESS(status)) {
        return status;
    }

    status = VspBuildDosDeviceName(
        portBSymbolicLinkName,
        RTL_NUMBER_OF(portBSymbolicLinkName),
        sharedState->PortPair.PortB.Name
    );
    if (!NT_SUCCESS(status)) {
        return status;
    }

    status = VspCreatePortDevice(
        Driver,
        sharedState,
        &sharedState->PortPair.PortA,
        VSP_PORT_A_DEVICE_NAME,
        portASymbolicLinkName
    );
    if (!NT_SUCCESS(status)) {
        return status;
    }

    status = VspCreatePortDevice(
        Driver,
        sharedState,
        &sharedState->PortPair.PortB,
        VSP_PORT_B_DEVICE_NAME,
        portBSymbolicLinkName
    );
    if (!NT_SUCCESS(status)) {
        return status;
    }

    status = VspPublishSerialCommMappings(
        VSP_PORT_A_DEVICE_NAME,
        sharedState->PortPair.PortA.Name,
        VSP_PORT_B_DEVICE_NAME,
        sharedState->PortPair.PortB.Name
    );
    if (!NT_SUCCESS(status)) {
        return status;
    }

    WdfControlFinishInitializing(device);
    return STATUS_SUCCESS;
}

VOID VspEvtDeviceContextCleanup(WDFOBJECT DeviceObject)
{
    VSP_DEVICE_CONTEXT* context;

    context = VspGetDeviceContext((WDFDEVICE)DeviceObject);
    if (context->OwnsSharedState && context->SharedState != NULL) {
        VspRemoveSerialCommMappings(VSP_PORT_A_DEVICE_NAME, VSP_PORT_B_DEVICE_NAME);

        if (context->SharedState->PortADevice != NULL) {
            WdfObjectDelete(context->SharedState->PortADevice);
            context->SharedState->PortADevice = NULL;
        }

        if (context->SharedState->PortBDevice != NULL) {
            WdfObjectDelete(context->SharedState->PortBDevice);
            context->SharedState->PortBDevice = NULL;
        }

        VspPortPairDestroy(&context->SharedState->PortPair);
        ExFreePoolWithTag(context->SharedState, 'SpsV');
        context->SharedState = NULL;
    }
}

NTSTATUS VspCreatePortDevice(
    WDFDRIVER Driver,
    VSP_SHARED_STATE* SharedState,
    VSP_PORT* DefaultPort,
    PCWSTR DeviceName,
    PCWSTR SymbolicLinkName
)
{
    NTSTATUS status;
    PWDFDEVICE_INIT deviceInit;
    WDF_FILEOBJECT_CONFIG fileObjectConfig;
    WDF_OBJECT_ATTRIBUTES fileObjectAttributes;
    WDF_OBJECT_ATTRIBUTES attributes;
    WDFDEVICE device;
    VSP_DEVICE_CONTEXT* context;
    UNICODE_STRING deviceName;
    UNICODE_STRING symbolicLinkName;

    if (Driver == NULL || SharedState == NULL || DefaultPort == NULL ||
        DeviceName == NULL || SymbolicLinkName == NULL) {
        return STATUS_INVALID_PARAMETER;
    }

    deviceInit = WdfControlDeviceInitAllocate(Driver, &SDDL_DEVOBJ_SYS_ALL_ADM_RWX_WORLD_RW_RES_R);
    if (deviceInit == NULL) {
        return STATUS_INSUFFICIENT_RESOURCES;
    }

    RtlInitUnicodeString(&deviceName, DeviceName);
    status = WdfDeviceInitAssignName(deviceInit, &deviceName);
    if (!NT_SUCCESS(status)) {
        WdfDeviceInitFree(deviceInit);
        return status;
    }

    WdfDeviceInitSetDeviceType(deviceInit, FILE_DEVICE_SERIAL_PORT);
    WDF_FILEOBJECT_CONFIG_INIT(
        &fileObjectConfig,
        VspEvtDeviceFileCreate,
        WDF_NO_EVENT_CALLBACK,
        VspEvtFileCleanup
    );
    WDF_OBJECT_ATTRIBUTES_INIT_CONTEXT_TYPE(&fileObjectAttributes, VSP_FILE_CONTEXT);
    WdfDeviceInitSetFileObjectConfig(deviceInit, &fileObjectConfig, &fileObjectAttributes);

    WDF_OBJECT_ATTRIBUTES_INIT_CONTEXT_TYPE(&attributes, VSP_DEVICE_CONTEXT);
    status = WdfDeviceCreate(&deviceInit, &attributes, &device);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    context = VspGetDeviceContext(device);
    context->SharedState = SharedState;
    context->DefaultPort = DefaultPort;
    context->OwnsSharedState = FALSE;

    if (DefaultPort == &SharedState->PortPair.PortA) {
        SharedState->PortADevice = device;
    } else if (DefaultPort == &SharedState->PortPair.PortB) {
        SharedState->PortBDevice = device;
    }

    RtlInitUnicodeString(&symbolicLinkName, SymbolicLinkName);
    status = WdfDeviceCreateSymbolicLink(device, &symbolicLinkName);
    if (!NT_SUCCESS(status)) {
        WdfObjectDelete(device);
        return status;
    }

    status = VspCreateDefaultQueue(device);
    if (!NT_SUCCESS(status)) {
        WdfObjectDelete(device);
        return status;
    }

    WdfControlFinishInitializing(device);
    return STATUS_SUCCESS;
}
