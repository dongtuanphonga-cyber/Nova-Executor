#define NOVABRIDGE_EXPORTS
#include "NovaBridge.h"

namespace {

struct ScopedProcessHandle {
    HANDLE handle = nullptr;

    explicit ScopedProcessHandle(HANDLE h) : handle(h) {}
    ~ScopedProcessHandle() {
        if (handle && handle != INVALID_HANDLE_VALUE) {
            CloseHandle(handle);
        }
    }

    ScopedProcessHandle(const ScopedProcessHandle&) = delete;
    ScopedProcessHandle& operator=(const ScopedProcessHandle&) = delete;
};

uint32_t g_AttachedPid = 0;
bool g_IsAttached = false;

bool AttachInternal(uint32_t pid) {
    ScopedProcessHandle proc(OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, pid));
    if (!proc.handle || proc.handle == INVALID_HANDLE_VALUE) {
        return false;
    }

    // Đặt logic attach/injection phù hợp với phiên bản và kiến trúc mục tiêu tại đây
    // Trả về false khi chưa gắn engine tương thích để tránh báo nhầm trạng thái
    return false;
}

} // namespace

extern "C" {

NOVA_API bool __cdecl Nova_AttachProcess(uint32_t processId) {
    if (processId == 0) {
        g_AttachedPid = 0;
        g_IsAttached = false;
        return false;
    }

    bool ok = AttachInternal(processId);
    g_AttachedPid = ok ? processId : 0;
    g_IsAttached = ok;
    return ok;
}

NOVA_API void __cdecl Nova_Detach(void) {
    g_AttachedPid = 0;
    g_IsAttached = false;
}

}
