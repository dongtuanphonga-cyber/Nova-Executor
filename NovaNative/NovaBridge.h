#pragma once

#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <cstdint>

#ifdef NOVABRIDGE_EXPORTS
#define NOVA_API __declspec(dllexport)
#else
#define NOVA_API __declspec(dllimport)
#endif

extern "C" {

// Kiểm tra tiến trình đích theo PID và thực hiện tầng attach/bridge tương thích
NOVA_API bool __cdecl Nova_AttachProcess(uint32_t processId);

// Gửi mã nguồn / payload script UTF-8 qua Named Pipe tới engine
NOVA_API bool __cdecl Nova_SendScript(const wchar_t* pipeName, const char* utf8Script);

// Giải phóng trạng thái / tài nguyên phiên hiện tại trên RAM
NOVA_API void __cdecl Nova_Detach(void);

}
