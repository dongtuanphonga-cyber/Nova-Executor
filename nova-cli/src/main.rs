use std::env;
use std::io::{self, Write};
use std::mem;
use std::path::PathBuf;

#[cfg(windows)]
use windows_sys::Win32::Foundation::{CloseHandle, INVALID_HANDLE_VALUE};
#[cfg(windows)]
use windows_sys::Win32::System::Diagnostics::ToolHelp::{
    CreateToolhelp32Snapshot, Process32FirstW, Process32NextW, PROCESSENTRY32W,
    TH32CS_SNAPPROCESS,
};
#[cfg(windows)]
use windows_sys::Win32::System::Threading::{OpenProcess, PROCESS_QUERY_LIMITED_INFORMATION};

struct SavedScript {
    id: u32,
    name: &'static str,
    source: &'static str,
}

const SAVED_SCRIPTS: &[SavedScript] = &[
    SavedScript {
        id: 1,
        name: "fps_booster",
        source: "-- [1] fps_booster\nprint(\"fps_booster loaded\")",
    },
    SavedScript {
        id: 2,
        name: "esp_overlay",
        source: "-- [2] esp_overlay\nprint(\"esp_overlay loaded\")",
    },
    SavedScript {
        id: 3,
        name: "auto_farm_template",
        source: "-- [3] auto_farm_template\nprint(\"auto_farm_template loaded\")",
    },
];

fn main() {
    let args: Vec<String> = env::args().skip(1).collect();
    if args.is_empty() {
        print_help();
        return;
    }

    match args[0].as_str() {
        "inject" => cmd_inject(),
        "load" => {
            if args.len() >= 3 && args[1] == "script" {
                let selector = args[2..].join(" ");
                cmd_load_script(&selector);
            } else {
                eprintln!("Cú pháp đúng: nova load script <1,2,3 | tên_script | all>");
            }
        }
        "path-cmd" => print_add_to_path_commands(),
        _ => print_help(),
    }
}

fn cmd_inject() {
    let targets = ["RobloxPlayerBeta.exe", "RobloxPlayer.exe"];
    match find_process_pid(&targets) {
        Some((exe_name, pid)) => {
            let mut echo_enabled = true;
            emit_echo(
                echo_enabled,
                &format!("[ECHO ON] Đang inject vào {exe_name} (PID: {pid})..."),
            );

            let ok = attach_bridge_stub(pid);
            if ok {
                emit_echo(
                    echo_enabled,
                    &format!("[ECHO] Đã kết nối bridge tới PID {pid}."),
                );
            } else {
                emit_echo(
                    echo_enabled,
                    &format!(
                        "[ECHO] Tìm thấy PID {pid}, nhưng chưa gắn native injector engine tương thích."
                    ),
                );
            }

            echo_enabled = false;
            let _ = echo_enabled;
        }
        None => {
            println!("[ECHO] Không tìm thấy tiến trình Roblox (RobloxPlayerBeta.exe).");
        }
    }
}

fn cmd_load_script(selector: &str) {
    let cleaned = selector.trim_matches(|c| c == '[' || c == ']' || c == ' ');
    if cleaned.is_empty() {
        eprintln!("Vui lòng chỉ định script cần tải, ví dụ: nova load script 1,2,3");
        return;
    }

    let tokens: Vec<String> = cleaned
        .split(',')
        .map(|s| s.trim().to_lowercase())
        .filter(|s| !s.is_empty())
        .collect();

    let mut matched: Vec<&SavedScript> = Vec::new();
    for tok in &tokens {
        if tok == "all" {
            matched = SAVED_SCRIPTS.iter().collect();
            break;
        }
        if let Ok(num) = tok.parse::<u32>() {
            if let Some(s) = SAVED_SCRIPTS.iter().find(|item| item.id == num) {
                if !matched.iter().any(|m| m.id == s.id) {
                    matched.push(s);
                }
            }
        } else if let Some(s) = SAVED_SCRIPTS
            .iter()
            .find(|item| item.name.to_lowercase() == *tok)
        {
            if !matched.iter().any(|m| m.id == s.id) {
                matched.push(s);
            }
        }
    }

    if matched.is_empty() {
        println!("Không tìm thấy script khớp với '{selector}'.");
        return;
    }

    let summary: Vec<String> = matched
        .iter()
        .map(|s| format!("{}:{}", s.id, s.name))
        .collect();
    println!("nova load script [{}]", summary.join(", "));

    for s in matched {
        println!("--- Loaded [{}] {} ---\n{}", s.id, s.name, s.source);
    }
}

fn emit_echo(enabled: bool, msg: &str) {
    if !enabled {
        return;
    }
    println!("{msg}");
    let _ = io::stdout().flush();
}

#[cfg(windows)]
fn find_process_pid(names: &[&str]) -> Option<(String, u32)> {
    unsafe {
        let snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
        if snap == INVALID_HANDLE_VALUE {
            return None;
        }

        let mut entry: PROCESSENTRY32W = mem::zeroed();
        entry.dwSize = mem::size_of::<PROCESSENTRY32W>() as u32;

        let mut result = None;
        if Process32FirstW(snap, &mut entry) != 0 {
            loop {
                let end = entry
                    .szExeFile
                    .iter()
                    .position(|&c| c == 0)
                    .unwrap_or(entry.szExeFile.len());
                let exe_name = String::from_utf16_lossy(&entry.szExeFile[..end]);

                for &target in names {
                    if exe_name.eq_ignore_ascii_case(target) {
                        result = Some((exe_name, entry.th32ProcessID));
                        break;
                    }
                }
                if result.is_some() {
                    break;
                }

                if Process32NextW(snap, &mut entry) == 0 {
                    break;
                }
            }
        }

        CloseHandle(snap);
        result
    }
}

#[cfg(windows)]
fn attach_bridge_stub(pid: u32) -> bool {
    unsafe {
        let handle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, 0, pid);
        if handle.is_null() {
            return false;
        }
        CloseHandle(handle);
        false
    }
}

#[cfg(not(windows))]
fn find_process_pid(_names: &[&str]) -> Option<(String, u32)> {
    None
}

#[cfg(not(windows))]
fn attach_bridge_stub(_pid: u32) -> bool {
    false
}

fn print_add_to_path_commands() {
    let exe_dir: PathBuf = env::current_exe()
        .ok()
        .and_then(|p| p.parent().map(|d| d.to_path_buf()))
        .unwrap_or_else(|| PathBuf::from(r"C:\NovaCLI\target\release"));

    println!("--- PowerShell (User PATH vĩnh viễn) ---");
    println!(
        "[Environment]::SetEnvironmentVariable(\"Path\", $env:Path + \";{}\", \"User\")",
        exe_dir.display()
    );
    println!("--- CMD (User PATH vĩnh viễn) ---");
    println!("setx PATH \"%PATH%;{}\"", exe_dir.display());
}

fn print_help() {
    println!("Nova CLI");
    println!("  nova inject                   Tìm PID Roblox và bật echo khi inject");
    println!("  nova load script <1,2,3>      Tải các script đã lưu theo số hoặc tên");
    println!("  nova path-cmd                 In lệnh thêm thư mục nova.exe vào PATH");
}
