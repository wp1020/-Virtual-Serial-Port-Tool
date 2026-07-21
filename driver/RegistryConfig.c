#include "RegistryConfig.h"

#include <ntstrsafe.h>

#include "Public.h"

#define VSP_REGISTRY_PATH L"\\Registry\\Machine\\Software\\VirtualSerialPort"
#define VSP_SERIALCOMM_PATH L"\\Registry\\Machine\\Hardware\\DeviceMap\\SerialComm"

static BOOLEAN VspIsDigit(WCHAR Character)
{
    return Character >= L'0' && Character <= L'9';
}

static BOOLEAN VspPortNameIsValid(PCWSTR PortName)
{
    ULONG value = 0;
    size_t index;
    size_t length;

    if (PortName == NULL) {
        return FALSE;
    }

    if (!NT_SUCCESS(RtlStringCchLengthW(PortName, 16, &length))) {
        return FALSE;
    }

    if (length < 4 || length > 6) {
        return FALSE;
    }

    if ((PortName[0] != L'C' && PortName[0] != L'c') ||
        (PortName[1] != L'O' && PortName[1] != L'o') ||
        (PortName[2] != L'M' && PortName[2] != L'm')) {
        return FALSE;
    }

    for (index = 3; index < length; index++) {
        if (!VspIsDigit(PortName[index])) {
            return FALSE;
        }

        value = (value * 10) + (ULONG)(PortName[index] - L'0');
        if (value > 255) {
            return FALSE;
        }
    }

    return value >= 1 && value <= 255;
}

static BOOLEAN VspPortNamesEqual(PCWSTR PortA, PCWSTR PortB)
{
    UNICODE_STRING portAName;
    UNICODE_STRING portBName;

    RtlInitUnicodeString(&portAName, PortA);
    RtlInitUnicodeString(&portBName, PortB);

    return RtlEqualUnicodeString(&portAName, &portBName, TRUE);
}

static NTSTATUS VspCopyDefaultConfiguration(
    PWCHAR PortA,
    size_t PortACharacters,
    PWCHAR PortB,
    size_t PortBCharacters
)
{
    NTSTATUS status;

    status = RtlStringCchCopyW(PortA, PortACharacters, VSP_DEFAULT_PORT_A);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    return RtlStringCchCopyW(PortB, PortBCharacters, VSP_DEFAULT_PORT_B);
}

static NTSTATUS VspReadRegistryString(
    HANDLE KeyHandle,
    PCWSTR ValueNameText,
    PWCHAR Target,
    size_t TargetCharacters
)
{
    NTSTATUS status;
    UNICODE_STRING valueName;
    UCHAR queryBuffer[sizeof(KEY_VALUE_PARTIAL_INFORMATION) + (sizeof(WCHAR) * 32)];
    PKEY_VALUE_PARTIAL_INFORMATION valueInfo;
    ULONG resultLength = 0;
    size_t characterCount;

    if (KeyHandle == NULL || ValueNameText == NULL || Target == NULL || TargetCharacters == 0) {
        return STATUS_INVALID_PARAMETER;
    }

    RtlInitUnicodeString(&valueName, ValueNameText);
    valueInfo = (PKEY_VALUE_PARTIAL_INFORMATION)queryBuffer;

    status = ZwQueryValueKey(
        KeyHandle,
        &valueName,
        KeyValuePartialInformation,
        valueInfo,
        sizeof(queryBuffer),
        &resultLength
    );
    if (!NT_SUCCESS(status)) {
        return status;
    }

    if (valueInfo->Type != REG_SZ || valueInfo->DataLength < sizeof(WCHAR)) {
        return STATUS_OBJECT_TYPE_MISMATCH;
    }

    characterCount = valueInfo->DataLength / sizeof(WCHAR);
    if (characterCount > 0 &&
        ((PWCHAR)valueInfo->Data)[characterCount - 1] == UNICODE_NULL) {
        characterCount--;
    }

    if (characterCount == 0 || characterCount >= TargetCharacters) {
        return STATUS_BUFFER_TOO_SMALL;
    }

    RtlCopyMemory(Target, valueInfo->Data, characterCount * sizeof(WCHAR));
    Target[characterCount] = UNICODE_NULL;

    return STATUS_SUCCESS;
}

NTSTATUS VspReadPortConfiguration(
    _Out_writes_(PortACharacters) PWCHAR PortA,
    _In_ size_t PortACharacters,
    _Out_writes_(PortBCharacters) PWCHAR PortB,
    _In_ size_t PortBCharacters
)
{
    NTSTATUS status;
    HANDLE keyHandle = NULL;
    UNICODE_STRING registryPath;
    OBJECT_ATTRIBUTES attributes;
    WCHAR configuredPortA[16];
    WCHAR configuredPortB[16];

    if (PortA == NULL || PortB == NULL || PortACharacters == 0 || PortBCharacters == 0) {
        return STATUS_INVALID_PARAMETER;
    }

    status = VspCopyDefaultConfiguration(PortA, PortACharacters, PortB, PortBCharacters);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    RtlZeroMemory(configuredPortA, sizeof(configuredPortA));
    RtlZeroMemory(configuredPortB, sizeof(configuredPortB));

    RtlInitUnicodeString(&registryPath, VSP_REGISTRY_PATH);
    InitializeObjectAttributes(
        &attributes,
        &registryPath,
        OBJ_CASE_INSENSITIVE | OBJ_KERNEL_HANDLE,
        NULL,
        NULL
    );

    status = ZwOpenKey(&keyHandle, KEY_READ, &attributes);
    if (!NT_SUCCESS(status)) {
        return STATUS_SUCCESS;
    }

    status = VspReadRegistryString(keyHandle, L"PortA", configuredPortA, RTL_NUMBER_OF(configuredPortA));
    if (NT_SUCCESS(status)) {
        status = VspReadRegistryString(keyHandle, L"PortB", configuredPortB, RTL_NUMBER_OF(configuredPortB));
    }

    ZwClose(keyHandle);

    if (!NT_SUCCESS(status)) {
        return STATUS_SUCCESS;
    }

    if (!VspPortNameIsValid(configuredPortA) ||
        !VspPortNameIsValid(configuredPortB) ||
        VspPortNamesEqual(configuredPortA, configuredPortB)) {
        return STATUS_SUCCESS;
    }

    status = RtlStringCchCopyW(PortA, PortACharacters, configuredPortA);
    if (!NT_SUCCESS(status)) {
        return VspCopyDefaultConfiguration(PortA, PortACharacters, PortB, PortBCharacters);
    }

    status = RtlStringCchCopyW(PortB, PortBCharacters, configuredPortB);
    if (!NT_SUCCESS(status)) {
        return VspCopyDefaultConfiguration(PortA, PortACharacters, PortB, PortBCharacters);
    }

    return STATUS_SUCCESS;
}

static NTSTATUS VspOpenOrCreateKey(
    _In_ PCWSTR Path,
    _In_ ACCESS_MASK AccessMask,
    _Out_ HANDLE* KeyHandle
)
{
    UNICODE_STRING registryPath;
    OBJECT_ATTRIBUTES attributes;
    ULONG disposition = 0;

    if (Path == NULL || KeyHandle == NULL) {
        return STATUS_INVALID_PARAMETER;
    }

    RtlInitUnicodeString(&registryPath, Path);
    InitializeObjectAttributes(
        &attributes,
        &registryPath,
        OBJ_CASE_INSENSITIVE | OBJ_KERNEL_HANDLE,
        NULL,
        NULL
    );

    return ZwCreateKey(
        KeyHandle,
        AccessMask,
        &attributes,
        0,
        NULL,
        REG_OPTION_NON_VOLATILE,
        &disposition
    );
}

static NTSTATUS VspWriteRegistryStringValue(
    _In_ HANDLE KeyHandle,
    _In_ PCWSTR ValueNameText,
    _In_ PCWSTR ValueText
)
{
    UNICODE_STRING valueName;
    size_t valueLength = 0;

    if (KeyHandle == NULL || ValueNameText == NULL || ValueText == NULL) {
        return STATUS_INVALID_PARAMETER;
    }

    RtlInitUnicodeString(&valueName, ValueNameText);
    if (!NT_SUCCESS(RtlStringCchLengthW(ValueText, 32, &valueLength))) {
        return STATUS_INVALID_PARAMETER;
    }

    return ZwSetValueKey(
        KeyHandle,
        &valueName,
        0,
        REG_SZ,
        (PVOID)ValueText,
        (ULONG)((valueLength + 1) * sizeof(WCHAR))
    );
}

NTSTATUS VspPublishSerialCommMappings(
    _In_ PCWSTR DeviceNameA,
    _In_ PCWSTR PortNameA,
    _In_ PCWSTR DeviceNameB,
    _In_ PCWSTR PortNameB
)
{
    NTSTATUS status;
    HANDLE keyHandle = NULL;

    status = VspOpenOrCreateKey(VSP_SERIALCOMM_PATH, KEY_SET_VALUE, &keyHandle);
    if (!NT_SUCCESS(status)) {
        return status;
    }

    status = VspWriteRegistryStringValue(keyHandle, DeviceNameA, PortNameA);
    if (NT_SUCCESS(status)) {
        status = VspWriteRegistryStringValue(keyHandle, DeviceNameB, PortNameB);
    }

    ZwClose(keyHandle);
    return status;
}

VOID VspRemoveSerialCommMappings(
    _In_ PCWSTR DeviceNameA,
    _In_ PCWSTR DeviceNameB
)
{
    HANDLE keyHandle = NULL;
    UNICODE_STRING valueName;

    if (!NT_SUCCESS(VspOpenOrCreateKey(VSP_SERIALCOMM_PATH, KEY_SET_VALUE, &keyHandle))) {
        return;
    }

    if (DeviceNameA != NULL) {
        RtlInitUnicodeString(&valueName, DeviceNameA);
        ZwDeleteValueKey(keyHandle, &valueName);
    }

    if (DeviceNameB != NULL) {
        RtlInitUnicodeString(&valueName, DeviceNameB);
        ZwDeleteValueKey(keyHandle, &valueName);
    }

    ZwClose(keyHandle);
}
