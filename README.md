<div align="center">

# ⚡ NOVA EXECUTOR
**Modern Dark-Mode Luau Studio • Zero-Log Architecture • Integrated Rust CLI**

![Platform](https://img.shields.io/badge/Platform-Windows%20x64-7C5CFF?style=for-the-badge&logo=windows)
![.NET](https://img.shields.io/badge/.NET-8.0%20WinForms-512BD4?style=for-the-badge&logo=dotnet)
![C++](https://img.shields.io/badge/Bridge-C%2B%2B17%20Native-00599C?style=for-the-badge&logo=cplusplus)
![Rust](https://img.shields.io/badge/CLI-Rust%202021-DEA584?style=for-the-badge&logo=rust)
![Zero-Log](https://img.shields.io/badge/Privacy-Zero--Log%20RAM%20Only-10B981?style=for-the-badge)

*Giao diện tối giản, hiệu năng cao viết thuần bằng C# (Code-only, không XAML), kết hợp cầu nối Native C++ và công cụ dòng lệnh Rust CLI (`nova`).*

</div>

---

## ✨ Giới thiệu tổng quan

**Nova Executor** được thiết kế theo kiến trúc tách lớp rõ ràng giữa **Giao diện người dùng (UI)**, **Tầng giao tiếp Native (IPC/Bridge)** và **Công cụ dòng lệnh (CLI)**:

- 🎨 **Giao diện Dark Mode hiện đại:** Tông màu tối `#0F1117` kết hợp điểm nhấn tím `#7C5CFF`, chuyển đổi mượt mà giữa **Home Dashboard** và **Luau Studio**.
- 🧠 **Luau Editor tích hợp (Monaco + WebView2):** Hỗ trợ tô màu cú pháp Luau (`game:GetService`, `task.wait`, `Vector3`, `CFrame`,...) và chỉnh sửa mượt mà.
- 🔒 **Cơ chế Zero-Log (Không ghi log):** Toàn bộ trạng thái console và phiên làm việc chỉ lưu tạm trên **RAM**, tuyệt đối không tạo file `.log` hay lưu dấu vết lịch sử ra ổ đĩa.
- ⚙️ **Tách biệt C++ Native Bridge:** Giao tiếp qua Named Pipe (`NovaExecutorPipe`) và C-ABI P/Invoke giúp dễ bảo trì và mở rộng.
- 💻 **Tích hợp Rust CLI (`nova`):** Hỗ trợ thêm vào `PATH` để thao tác nhanh từ CMD hoặc PowerShell (`nova inject`, `nova load script`).

---

## 🖼️ Xem trước giao diện (UI Preview)

| Trang chủ (Home Dashboard) | Trình soạn thảo (Luau Studio) |
| :---: | :---: |
| ![Nova Home](assets/home-preview.png) | ![Nova Editor](assets/editor-preview.png) |
| *Theo dõi trạng thái hệ thống, truy cập nhanh & hướng dẫn CLI* | *Monaco Luau Editor, console RAM-only & điều khiển nhanh* |

---

## 🏗️ Kiến trúc & Cấu trúc thư mục

```text
NovaExecutor/
├── .github/
│   └── workflows/
│       └── build-nova.yml          # GitHub Actions tự động build .exe và .dll (x64)
├── NovaUI/                         # Giao diện C# WinForms (.NET 8, code-only, zero-log)
│   ├── NovaExecutor.csproj
│   └── Program.cs
├── NovaNative/                     # Thư viện cầu nối C++17 (x64 DLL)
│   ├── NovaBridge.h
│   ├── NovaBridge.cpp
│   └── PipeSender.cpp
├── nova_cli/                       # Công cụ dòng lệnh viết bằng Rust
│   ├── Cargo.toml
│   └── src/
│       └── main.rs
├── .gitignore
└── README.md
