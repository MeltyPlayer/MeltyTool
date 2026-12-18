using System;
using System.Threading;
using System.Threading.Tasks;

using fin.config;
using fin.ui.rendering.gl;
using fin.util.tasks;

using SharpDX.Direct3D;
using SharpDX.Direct3D11;

namespace fin.ui.avalonia.gl;

/// <summary>
///   Creates the D3D11 device on a background thread so Avalonia platform
///   initialization overlaps with driver setup instead of blocking the UI
///   thread after the window opens.
/// </summary>
public sealed class D3d11DevicePrewarmTask
    : BStartupTask<(Device device, string adapterDescription)?> {
  private static readonly FeatureLevel[] FEATURE_LEVELS_ = [
      FeatureLevel.Level_12_1,
      FeatureLevel.Level_12_0,
      FeatureLevel.Level_11_1,
      FeatureLevel.Level_11_0,
      FeatureLevel.Level_10_0,
      FeatureLevel.Level_9_3,
      FeatureLevel.Level_9_2,
      FeatureLevel.Level_9_1,
  ];

  private int consumed_;

  public override string Name => "D3d11DevicePrewarm";

  protected override Task<(Device device, string adapterDescription)?>
      ExecuteAsync() {
    if (!OperatingSystem.IsWindows() || !FinConfig.PreferGlNativeInterop) {
      return Task.FromResult<(Device, string)?>(null);
    }

    return Task.FromResult<(Device, string)?>(CreateDevice());
  }

  public async Task<(Device device, string adapterDescription)>
      TakeOrCreateDeviceAsync() {
    if (Interlocked.Exchange(ref this.consumed_, 1) == 0) {
      var prewarmed = await this.GetResultAsync();
      if (prewarmed != null) {
        return prewarmed.Value;
      }
    }

    return CreateDevice();
  }

  public static (Device device, string adapterDescription) CreateDevice() {
    using var factory = new SharpDX.DXGI.Factory1();
    using var adapter = factory.GetAdapter1(0);
    var device = new Device(
        adapter,
        GlConstants.Debug
            ? DeviceCreationFlags.Debug
            : DeviceCreationFlags.None,
        FEATURE_LEVELS_);
    return (device, adapter.Description1.Description);
  }
}

