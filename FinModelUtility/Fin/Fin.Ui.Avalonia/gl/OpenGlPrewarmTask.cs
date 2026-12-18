using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

using fin.config;
using fin.ui.rendering.gl;
using fin.util.tasks;

using OpenTK.Graphics.OpenGL4;
using OpenTK.Graphics.Wgl;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace fin.ui.avalonia.gl;

public sealed class PrewarmedGlWindow : IDisposable {
  private readonly uint creatorThreadId_;
  private readonly Thread ownerThread_;
  private readonly IReadOnlyList<GlShaderProgram> pinnedShaders_;
  private int releasedGl_;
  private int disposed_;

  internal PrewarmedGlWindow(
      NativeWindow window,
      uint creatorThreadId,
      Thread ownerThread,
      IReadOnlyList<GlShaderProgram> pinnedShaders) {
    this.Window = window;
    this.creatorThreadId_ = creatorThreadId;
    this.ownerThread_ = ownerThread;
    this.pinnedShaders_ = pinnedShaders;
  }

  public NativeWindow Window { get; }

  public void ReleasePinnedGlResources() {
    if (Interlocked.Exchange(ref this.releasedGl_, 1) != 0) {
      return;
    }

    foreach (var shader in this.pinnedShaders_) {
      shader.Dispose();
    }
  }

  public void Dispose() {
    if (Interlocked.Exchange(ref this.disposed_, 1) != 0) {
      return;
    }

    // Signal the creator thread to destroy the HWND on the same Win32 thread
    // that called CreateWindowEx (DestroyWindow fails cross-thread).
    PostThreadMessageW(this.creatorThreadId_, WM_QUIT_, 0, 0);
    if (Thread.CurrentThread != this.ownerThread_) {
      this.ownerThread_.Join(TimeSpan.FromSeconds(2));
    }
  }

  private const uint WM_QUIT_ = 0x0012;

  [DllImport("user32.dll")]
  private static extern bool PostThreadMessageW(
      uint idThread,
      uint msg,
      nuint wParam,
      nint lParam);
}

/// <summary>
///   Creates and initializes the offscreen OpenGL <see cref="NativeWindow"/>,
///   WGL/GL bindings, and <see cref="GlUtil.InitGl"/> on a dedicated background
///   thread during <see cref="StartupPhase.BACKGROUND_PRE_UI"/> so the UI
///   thread never freezes on OpenGL driver setup after the window opens.
/// </summary>
public sealed class OpenGlPrewarmTask : BStartupTask<PrewarmedGlWindow?> {
  private int consumed_;

  public override string Name => "OpenGlPrewarm";

  protected override Task<PrewarmedGlWindow?> ExecuteAsync() {
    if (!OperatingSystem.IsWindows() || !FinConfig.PreferGlNativeInterop) {
      return Task.FromResult<PrewarmedGlWindow?>(null);
    }

    var tcs = new TaskCompletionSource<PrewarmedGlWindow?>(
        TaskCreationOptions.RunContinuationsAsynchronously);

    var thread = new Thread(() => {
      NativeWindow? window = null;
      PrewarmedGlWindow? owner = null;
      try {
        // Ensure a Win32 message queue exists on this thread before GLFW
        // creates the HWND and before PostThreadMessageW(WM_QUIT) can target it.
        PeekMessageW(out _, 0, 0, 0, 0);
        var threadId = GetCurrentThreadId();

        OpenGlVersionService.Init(false);
        GLFWProvider.CheckForMainThread = false;

        var nativeWindowSettings = GlfwConstants.CreateNewNativeWindowSettings();
        nativeWindowSettings.ClientSize = new(100, 100);
        window = new NativeWindow(nativeWindowSettings);

        var bindingsContext = new GLFWBindingsContext();
        Wgl.LoadBindings(bindingsContext);
        GL.LoadBindings(bindingsContext);

        GlUtil.SwitchContext(window.Context);
        GlUtil.InitGl();

        var pinnedShaders = GlStartupPrewarmer.PrewarmStartupShaders();
        GlShaderBinaryCache.ScheduleBackgroundPrune();

        window.Context.MakeNoneCurrent();
        GlUtil.ClearCurrentThreadContext();

        owner = new PrewarmedGlWindow(
            window,
            threadId,
            Thread.CurrentThread,
            pinnedShaders);
        tcs.TrySetResult(owner);

        // Pump messages on the HWND creator thread until Dispose posts WM_QUIT.
        while (GetMessageW(out var msg, 0, 0, 0) > 0) {
          TranslateMessage(ref msg);
          DispatchMessageW(ref msg);
        }
      } catch (Exception e) {
        tcs.TrySetException(e);
      } finally {
        if (window != null) {
          if (owner != null) {
            GlUtil.SwitchContext(window.Context);
            owner.ReleasePinnedGlResources();
            GlUtil.DrainPendingDeletions();
          }
          if (window.Context.IsCurrent) {
            window.Context.MakeNoneCurrent();
          }
          GlUtil.ClearCurrentThreadContext();
          window.Dispose();
        }
      }
    }) {
        IsBackground = true,
        Name = "FinOpenGlWindowHost",
    };

    thread.Start();
    return tcs.Task;
  }

  public async Task<PrewarmedGlWindow?> TryTakePrewarmedWindowAsync() {
    if (Interlocked.Exchange(ref this.consumed_, 1) == 0) {
      return await this.GetResultAsync();
    }

    return null;
  }

  [StructLayout(LayoutKind.Sequential)]
  private struct Msg_ {
    public nint hwnd;
    public uint message;
    public nuint wParam;
    public nint lParam;
    public uint time;
    public int ptX;
    public int ptY;
  }

  [DllImport("kernel32.dll")]
  private static extern uint GetCurrentThreadId();

  [DllImport("user32.dll")]
  private static extern bool PeekMessageW(
      out Msg_ lpMsg,
      nint hWnd,
      uint wMsgFilterMin,
      uint wMsgFilterMax,
      uint wRemoveMsg);

  [DllImport("user32.dll")]
  private static extern int GetMessageW(
      out Msg_ lpMsg,
      nint hWnd,
      uint wMsgFilterMin,
      uint wMsgFilterMax);

  [DllImport("user32.dll")]
  private static extern bool TranslateMessage(ref Msg_ lpMsg);

  [DllImport("user32.dll")]
  private static extern nint DispatchMessageW(ref Msg_ lpMsg);
}
