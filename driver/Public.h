#pragma once

#define VSP_DRIVER_VERSION_MAJOR 0x0001
#define VSP_DRIVER_VERSION_MINOR 0x0000

#define VSP_DEFAULT_PORT_A L"COM10"
#define VSP_DEFAULT_PORT_B L"COM11"
#define VSP_RING_BUFFER_SIZE (64 * 1024)

typedef struct _VSP_VERSION_INFO {
    unsigned short Major;
    unsigned short Minor;
} VSP_VERSION_INFO;

typedef struct _VSP_STATUS_INFO {
    unsigned int PortPairCount;
    unsigned int Enabled;
    unsigned int PortAOpen;
    unsigned int PortBOpen;
    WCHAR PortAName[16];
    WCHAR PortBName[16];
    unsigned long long PortATxBytes;
    unsigned long long PortARxBytes;
    unsigned long long PortBTxBytes;
    unsigned long long PortBRxBytes;
    unsigned long long OverflowCount;
} VSP_STATUS_INFO;

typedef struct _VSP_ENABLE_INFO {
    unsigned int Enabled;
} VSP_ENABLE_INFO;
