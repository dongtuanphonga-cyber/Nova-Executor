using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace NovaExecutor;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new NovaMainForm());
    }
}

internal static class NovaNativeBridge
{
    [DllImport("NovaBridge.dll", CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.I1)]
    public static extern bool Nova_AttachProcess(uint processId);

    [DllImport("NovaBridge.dll", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.I1)]
    public static extern bool Nova_SendScript(
        string pipeName,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string utf8Script);

    [DllImport("NovaBridge.dll", CallingConvention = CallingConvention.Cdecl)]
    public static extern void Nova_Detach();
}

public sealed class NovaMainForm : Form
{
    private const string PipeName = "NovaExecutorPipe";
    private bool _isAttached;
    private string? _tempWebViewDir;

    // Top bar & navigation
    private readonly Panel _titleBar = new();
    private readonly Label _titleLabel = new();
    private readonly Button _btnNavHome = new();
    private readonly Button _btnNavEditor = new();
    private readonly Label _statusBadge = new();
    private readonly Button _btnMin = new();
    private readonly Button _btnClose = new();

    // Pages
    private readonly Panel _homePanel = new();
    private readonly Panel _editorContainer = new();
    private readonly WebView2 _editorView = new();

    // Console & actions
    private readonly Panel _consoleContainer = new();
    private readonly RichTextBox _consoleBox = new();
    private readonly Panel _bottomBar = new();
    private readonly Button _btnExecute = new();
    private readonly Button _btnInject = new();
    private readonly Button _btnClearEditor = new();
    private readonly Button _btnClearConsole = new();

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern nint SendMessage(nint hWnd, int msg, int wParam, int lParam);

    private const int WM_NCLBUTTONDOWN = 0xA1;
    private const int HTCAPTION = 0x2;

    public NovaMainForm()
    {
        BuildUi();
        FormClosed += (_, _) =>
        {
            try { NovaNativeBridge.Nova_Detach(); } catch { }
            CleanupTempWebView();
        };
        Load += async (_, _) => await InitializeEditorAsync();
    }

    private void BuildUi()
    {
        ApplyWindowIcon();

        Text = "Nova Executor";
        Size = new Size(1040, 660);
        MinimumSize = new Size(840, 540);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.None;
        BackColor = Color.FromArgb(15, 17, 23);
        DoubleBuffered = true;

        Paint += (_, e) =>
        {
            using var pen = new Pen(Color.FromArgb(42, 48, 66), 1);
            e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        };

        // 1. Title Bar
        _titleBar.Dock = DockStyle.Top;
        _titleBar.Height = 46;
        _titleBar.BackColor = Color.FromArgb(22, 25, 35);
        _titleBar.MouseDown += DragWindow;

        var accentDot = new Panel
        {
            Size = new Size(10, 10),
            Location = new Point(16, 18),
            BackColor = Color.FromArgb(124, 92, 255)
        };
        accentDot.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(Color.FromArgb(124, 92, 255));
            e.Graphics.FillEllipse(brush, 0, 0, 9, 9);
        };

        _titleLabel.Text = "NOVA EXECUTOR   •   Luau Studio   •   Zero-Log";
        _titleLabel.ForeColor = Color.FromArgb(243, 244, 246);
        _titleLabel.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        _titleLabel.AutoSize = true;
        _titleLabel.Location = new Point(34, 14);
        _titleLabel.MouseDown += DragWindow;

        StyleNavButton(_btnNavHome, "Home", Width - 306, active: false);
        _btnNavHome.Click += (_, _) => SwitchPage(showHome: true);

        StyleNavButton(_btnNavEditor, "Editor", Width - 220, active: true);
        _btnNavEditor.Click += (_, _) => SwitchPage(showHome: false);

        _statusBadge.Text = "● Disconnected";
        _statusBadge.ForeColor = Color.FromArgb(248, 113, 113);
        _statusBadge.BackColor = Color.FromArgb(29, 36, 51);
        _statusBadge.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        _statusBadge.TextAlign = ContentAlignment.MiddleCenter;
        _statusBadge.Size = new Size(116, 24);
        _statusBadge.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _statusBadge.Location = new Point(Width - 130, 11);

        StyleWindowButton(_btnMin, "—", Width - 82);
        _btnMin.Click += (_, _) => WindowState = FormWindowState.Minimized;

        StyleWindowButton(_btnClose, "✕", Width - 44);
        _btnClose.Click += (_, _) => Close();
        _btnClose.MouseEnter += (_, _) => _btnClose.BackColor = Color.FromArgb(185, 28, 28);
        _btnClose.MouseLeave += (_, _) => _btnClose.BackColor = Color.Transparent;

        _titleBar.Controls.AddRange(new Control[]
        {
            accentDot, _titleLabel, _btnNavHome, _btnNavEditor, _statusBadge, _btnMin, _btnClose
        });

        // 2. Bottom Bar
        _bottomBar.Dock = DockStyle.Bottom;
        _bottomBar.Height = 56;
        _bottomBar.BackColor = Color.FromArgb(15, 17, 23);
        _bottomBar.Padding = new Padding(14, 10, 14, 10);

        StyleActionButton(_btnExecute, "▶ Execute", Color.FromArgb(124, 92, 255), Color.White, 14, 122);
        _btnExecute.Click += async (_, _) => await ExecuteScriptAsync();

        StyleActionButton(_btnInject, "⚡ Inject", Color.FromArgb(30, 35, 48), Color.FromArgb(243, 244, 246), 144, 110);
        _btnInject.Click += async (_, _) => await InjectProcessAsync();

        StyleActionButton(_btnClearEditor, "🗑 Clear Editor", Color.FromArgb(30, 35, 48), Color.FromArgb(243, 244, 246), 262, 124);
        _btnClearEditor.Click += async (_, _) =>
        {
            if (_editorView.CoreWebView2 != null)
                await _editorView.CoreWebView2.ExecuteScriptAsync("window.setNovaScript && window.setNovaScript('');");
        };

        StyleActionButton(_btnClearConsole, "Clear Console", Color.FromArgb(22, 25, 35), Color.FromArgb(156, 163, 175), 394, 118);
        _btnClearConsole.Click += (_, _) => _consoleBox.Clear();

        var zeroLogNote = new Label
        {
            Text = "RAM-only output • No disk logs",
            ForeColor = Color.FromArgb(156, 163, 175),
            Font = new Font("Segoe UI", 8.5f),
            AutoSize = true,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(Width - 205, 19)
        };

        _bottomBar.Controls.AddRange(new Control[] { _btnExecute, _btnInject, _btnClearEditor, _btnClearConsole, zeroLogNote });

        // 3. Console Panel (RAM only)
        _consoleContainer.Dock = DockStyle.Bottom;
        _consoleContainer.Height = 145;
        _consoleContainer.BackColor = Color.FromArgb(22, 25, 35);
        _consoleContainer.Padding = new Padding(12, 8, 12, 8);

        var consoleHeader = new Label
        {
            Text = "CONSOLE OUTPUT (IN-MEMORY ONLY)",
            Dock = DockStyle.Top,
            Height = 20,
            ForeColor = Color.FromArgb(156, 163, 175),
            Font = new Font("Segoe UI", 8f, FontStyle.Bold)
        };

        _consoleBox.Dock = DockStyle.Fill;
        _consoleBox.BackColor = Color.FromArgb(22, 25, 35);
        _consoleBox.ForeColor = Color.FromArgb(209, 213, 219);
        _consoleBox.BorderStyle = BorderStyle.None;
        _consoleBox.ReadOnly = true;
        _consoleBox.Font = new Font("Consolas", 9.5f);

        _consoleContainer.Controls.Add(_consoleBox);
        _consoleContainer.Controls.Add(consoleHeader);

        // 4. Editor Page
        _editorContainer.Dock = DockStyle.Fill;
        _editorContainer.BackColor = Color.FromArgb(15, 17, 23);
        _editorContainer.Padding = new Padding(12, 12, 12, 8);
        _editorContainer.Visible = true;

        _editorView.Dock = DockStyle.Fill;
        _editorView.DefaultBackgroundColor = Color.FromArgb(22, 25, 35);
        _editorContainer.Controls.Add(_editorView);

        // 5. Home Page
        _homePanel.Dock = DockStyle.Fill;
        _homePanel.BackColor = Color.FromArgb(15, 17, 23);
        _homePanel.Padding = new Padding(18);
        _homePanel.Visible = false;

        var homeHeading = new Label
        {
            Text = "NOVA EXECUTOR — HOME",
            ForeColor = Color.FromArgb(243, 244, 246),
            Font = new Font("Segoe UI", 14f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(20, 18)
        };

        var homeCard = new Label
        {
            Text =
                "• Zero-Log Runtime: Chỉ xuất log trên RAM, không ghi file log ra đĩa.\n" +
                "• C++ Bridge (NovaBridge.dll): Kết nối P/Invoke và truyền payload qua Named Pipe.\n" +
                "• Rust CLI (nova.exe): Hỗ trợ 'nova inject' và 'nova load script <1,2,3>' trên CMD/PowerShell.",
            ForeColor = Color.FromArgb(156, 163, 175),
            Font = new Font("Segoe UI", 10f),
            BackColor = Color.FromArgb(22, 25, 35),
            Padding = new Padding(16),
            Size = new Size(760, 105),
            Location = new Point(20, 58)
        };

        var openEditorBtn = new Button();
        StyleActionButton(openEditorBtn, "Mở Luau Editor →", Color.FromArgb(124, 92, 255), Color.White, 20, 165);
        openEditorBtn.Location = new Point(20, 180);
        openEditorBtn.Click += (_, _) => SwitchPage(showHome: false);

        _homePanel.Controls.AddRange(new Control[] { homeHeading, homeCard, openEditorBtn });

        Controls.Add(_homePanel);
        Controls.Add(_editorContainer);
        Controls.Add(_consoleContainer);
        Controls.Add(_bottomBar);
        Controls.Add(_titleBar);
    }

    private void ApplyWindowIcon()
    {
        try
        {
            var icoPath = Path.Combine(AppContext.BaseDirectory, "nova.ico");
            if (File.Exists(icoPath))
            {
                Icon = new Icon(icoPath);
                return;
            }

            var exeIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            if (exeIcon != null)
                Icon = exeIcon;
        }
        catch { }
    }

    private void SwitchPage(bool showHome)
    {
        _homePanel.Visible = showHome;
        _editorContainer.Visible = !showHome;

        _btnNavHome.BackColor = showHome ? Color.FromArgb(124, 92, 255) : Color.FromArgb(30, 35, 48);
        _btnNavEditor.BackColor = !showHome ? Color.FromArgb(124, 92, 255) : Color.FromArgb(30, 35, 48);
    }

    private static void StyleNavButton(Button btn, string text, int x, bool active)
    {
        btn.Text = text;
        btn.Size = new Size(76, 26);
        btn.Location = new Point(x, 10);
        btn.FlatStyle = FlatStyle.Flat;
        btn.FlatAppearance.BorderSize = 0;
        btn.BackColor = active ? Color.FromArgb(124, 92, 255) : Color.FromArgb(30, 35, 48);
        btn.ForeColor = Color.FromArgb(243, 244, 246);
        btn.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        btn.Cursor = Cursors.Hand;
        btn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
    }

    private static void StyleWindowButton(Button btn, string text, int x)
    {
        btn.Text = text;
        btn.Size = new Size(34, 30);
        btn.Location = new Point(x, 8);
        btn.FlatStyle = FlatStyle.Flat;
        btn.FlatAppearance.BorderSize = 0;
        btn.ForeColor = Color.FromArgb(156, 163, 175);
        btn.BackColor = Color.Transparent;
        btn.Cursor = Cursors.Hand;
        btn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
    }

    private static void StyleActionButton(Button btn, string text, Color bg, Color fg, int x, int width)
    {
        btn.Text = text;
        btn.Size = new Size(width, 34);
        btn.Location = new Point(x, 11);
        btn.FlatStyle = FlatStyle.Flat;
        btn.FlatAppearance.BorderColor = Color.FromArgb(42, 48, 66);
        btn.FlatAppearance.BorderSize = bg == Color.FromArgb(124, 92, 255) ? 0 : 1;
        btn.BackColor = bg;
        btn.ForeColor = fg;
        btn.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        btn.Cursor = Cursors.Hand;
    }

    private void DragWindow(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        ReleaseCapture();
        SendMessage(Handle, WM_NCLBUTTONDOWN, HTCAPTION, 0);
    }

    private async Task InitializeEditorAsync()
    {
        _tempWebViewDir = Path.Combine(Path.GetTempPath(), "NovaExec_WV2_" + Environment.ProcessId);
        var env = await CoreWebView2Environment.CreateAsync(userDataFolder: _tempWebViewDir);
        await _editorView.EnsureCoreWebView2Async(env);

        _editorView.CoreWebView2.Settings.AreDevToolsEnabled = false;
        _editorView.CoreWebView2.Settings.IsStatusBarEnabled = false;
        _editorView.NavigateToString(GetMonacoLuauHtml());

        LogMemory("Nova Executor initialized (Code-only UI, Zero disk log).");
    }

    private async Task ExecuteScriptAsync()
    {
        if (_editorView.CoreWebView2 == null) return;

        var raw = await _editorView.CoreWebView2.ExecuteScriptAsync("window.getNovaScript ? window.getNovaScript() : ''");
        var script = JsonSerializer.Deserialize<string>(raw) ?? string.Empty;

        if (string.IsNullOrWhiteSpace(script))
        {
            LogMemory("[Warn] Script editor is empty.");
            return;
        }

        if (!_isAttached)
        {
            LogMemory("[Warn] Not injected yet. Click 'Inject' first.");
            return;
        }

        bool sent = await Task.Run(() =>
        {
            try { return NovaNativeBridge.Nova_SendScript(PipeName, script); }
            catch { return false; }
        });

        LogMemory(sent ? "[Exec] Script dispatched to bridge." : "[Error] Failed to dispatch script via bridge.");
    }

    private async Task InjectProcessAsync()
    {
        var procs = Process.GetProcessesByName("RobloxPlayerBeta");
        if (procs.Length == 0)
        {
            _isAttached = false;
            UpdateStatus(false);
            LogMemory("[Inject] RobloxPlayerBeta.exe not found.");
            return;
        }

        uint pid = (uint)procs[0].Id;
        bool ok = await Task.Run(() =>
        {
            try { return NovaNativeBridge.Nova_AttachProcess(pid); }
            catch { return false; }
        });

        _isAttached = ok;
        UpdateStatus(ok);
        LogMemory(ok ? $"[Inject] Attached to PID {pid}." : $"[Inject] Bridge returned false for PID {pid}.");
    }

    private void UpdateStatus(bool attached)
    {
        _statusBadge.Text = attached ? "● Injected" : "● Disconnected";
        _statusBadge.ForeColor = attached
            ? Color.FromArgb(52, 211, 153)
            : Color.FromArgb(248, 113, 113);
    }

    private void LogMemory(string message)
    {
        _consoleBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
        _consoleBox.ScrollToCaret();
    }

    private void CleanupTempWebView()
    {
        try
        {
            if (!string.IsNullOrEmpty(_tempWebViewDir) && Directory.Exists(_tempWebViewDir))
                Directory.Delete(_tempWebViewDir, true);
        }
        catch { }
    }

    private static string GetMonacoLuauHtml() => """
<!DOCTYPE html>
<html>
<head>
<meta charset="utf-8"/>
<style>
  html, body, #editor { margin:0; padding:0; width:100%; height:100%; background:#161923; overflow:hidden; }
</style>
</head>
<body>
<div id="editor"></div>
<script src="https://cdnjs.cloudflare.com/ajax/libs/monaco-editor/0.45.0/min/vs/loader.min.js"></script>
<script>
  require.config({ paths: { vs: 'https://cdnjs.cloudflare.com/ajax/libs/monaco-editor/0.45.0/min/vs' } });
  require(['vs/editor/editor.main'], function () {
    monaco.languages.register({ id: 'luau' });
    monaco.languages.setMonarchTokensProvider('luau', {
      keywords: ['and','break','do','else','elseif','end','false','for','function','if','in','local','nil','not','or','repeat','return','then','true','until','while','continue','export','type'],
      builtins: ['game','workspace','script','task','Instance','Vector3','CFrame','Color3','UDim2','Enum','print','warn','error','typeof','pcall','xpcall'],
      tokenizer: {
        root: [
          [/--\[\[[\s\S]*?\]\]/, 'comment'],
          [/--.*$/, 'comment'],
          [/"([^"\\]|\\.)*"/, 'string'],
          [/'([^'\\]|\\.)*'/, 'string'],
          [/\b\d+(\.\d+)?\b/, 'number'],
          [/[a-zA-Z_]\w*/, {
            cases: { '@keywords': 'keyword', '@builtins': 'type.identifier', '@default': 'identifier' }
          }]
        ]
      }
    });

    monaco.editor.defineTheme('nova-dark', {
      base: 'vs-dark',
      inherit: true,
      rules: [
        { token: 'comment', foreground: '6B7280', fontStyle: 'italic' },
        { token: 'keyword', foreground: 'A78BFA', fontStyle: 'bold' },
        { token: 'type.identifier', foreground: '38BDF8' },
        { token: 'string', foreground: '34D399' },
        { token: 'number', foreground: 'FBBF24' }
      ],
      colors: {
        'editor.background': '#161923',
        'editor.lineHighlightBackground': '#1E2330',
        'editorCursor.foreground': '#7C5CFF'
      }
    });

    const ed = monaco.editor.create(document.getElementById('editor'), {
      value: '-- Nova Executor Luau Editor\nprint("Hello Nova!")\n',
      language: 'luau',
      theme: 'nova-dark',
      fontSize: 14,
      fontFamily: 'Consolas, monospace',
      minimap: { enabled: false },
      automaticLayout: true
    });

    window.getNovaScript = () => ed.getValue();
    window.setNovaScript = (v) => ed.setValue(v || '');
  });
</script>
</body>
</html>
""";
}
