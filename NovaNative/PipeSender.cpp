#include "NovaBridge.h"
#include <cstring>
#include <string>

namespace NovaInternal {

// Gửi frame [uint32_t độ dài byte][payload UTF-8] qua Named Pipe (không ghi file log)
bool SendFramedPayload(const wchar_t* pipeName, const char* utf8Script) {
    if (!pipeName || !utf8Script) {
        return false;
    }

    size_t len = std::strlen(utf8Script);
    if (len == 0 || len > 0x3FFFFFFF) {
        return false;
    }

    std::wstring pipePath = L"\\\\.\\pipe\\";
    pipePath += pipeName;

    HANDLE hPipe = CreateFileW(
        pipePath.c_str(),
        GENERIC_WRITE,
        0,
        nullptr,
        OPEN_EXISTING,
        FILE_ATTRIBUTE_NORMAL,
        nullptr
    );

    if (hPipe == INVALID_HANDLE_VALUE) {
        return false;
    }

    uint32_t byteLen = static_cast<uint32_t>(len);
    DWORD written = 0;

    BOOL okHeader = WriteFile(hPipe, &byteLen, sizeof(byteLen), &written, nullptr);
    BOOL okBody = FALSE;

    if (okHeader && written == sizeof(byteLen)) {
        DWORD totalSent = 0;
        while (totalSent < byteLen) {
            DWORD chunk = 0;
            BOOL w = WriteFile(
                hPipe,
                utf8Script + totalSent,
                byteLen - totalSent,
                &chunk,
                nullptr
            );
            if (!w || chunk == 0) {
                break;
            }
            totalSent += chunk;
        }
        okBody = (totalSent == byteLen);
    }

    FlushFileBuffers(hPipe);
    CloseHandle(hPipe);
    return okBody != FALSE;
}

} // namespace NovaInternal

extern "C" {

NOVA_API bool __cdecl Nova_SendScript(const wchar_t* pipeName, const char* utf8Script) {
    return NovaInternal::SendFramedPayload(pipeName, utf8Script);
}

}
