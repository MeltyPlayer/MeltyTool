using System.Diagnostics;
using System.Drawing;

using fin.audio;
using fin.math;
using fin.model;
using fin.model.impl;
using fin.ui.rendering.gl.model;


namespace fin.ui.rendering.gl;

public sealed class AotWaveformRenderer : IRenderable {
  private const int MAX_POINT_COUNT = 1000;
  private const float TIME_WINDOW_SECONDS = 0.028f;
  private const float TRIGGER_SEARCH_SECONDS = 0.04f;
  private const float TRIGGER_LOWPASS_HZ = 350f;
  private const float EDGE_TAPER_FRACTION = 0.12f;
  private const float PCM_TO_UNIT = 1f / 32768f;
  private const float MIN_GAIN_PEAK = 0.15f;
  private const float TRACE_SMOOTH_TAU_SECONDS = 0.055f;
  private const float AGC_ATTACK_TAU_SECONDS = 0.08f;
  private const float AGC_DECAY_TAU_SECONDS = 0.8f;

  private IReadOnlyList<IVertex>? vertices_;
  private IDynamicModelRenderer? renderer_;
  private readonly float[] smoothedSamples_ = new float[MAX_POINT_COUNT];
  private readonly Stopwatch frameStopwatch_ = new();
  private float peakEnvelope_ = MIN_GAIN_PEAK;

  public IAotAudioPlayback<short>? ActivePlayback {
    get;
    set {
      if (ReferenceEquals(field, value)) {
        return;
      }

      field = value;
      Array.Clear(this.smoothedSamples_);
      this.peakEnvelope_ = MIN_GAIN_PEAK;
      this.frameStopwatch_.Reset();
    }
  }

  public int Width { get; set; }
  public float MiddleY { get; set; }
  public float Amplitude { get; set; }

  ~AotWaveformRenderer() => this.ReleaseUnmanagedResources_();

  public void Dispose() {
    this.ReleaseUnmanagedResources_();
    GC.SuppressFinalize(this);
  }

  private void ReleaseUnmanagedResources_() => this.renderer_?.Dispose();

  public void Render() {
    if ((this.ActivePlayback?.IsDisposed ?? true) || this.Width <= 0) {
      return;
    }

    var source = this.ActivePlayback.TypedSource;
    if (source.LengthInSamples <= 0 || source.Frequency <= 0) {
      return;
    }

    if (this.vertices_ == null) {
      var model = ModelImpl.CreateForViewer(
          new ModelOptions { VertexCount = MAX_POINT_COUNT });

      var material = model.MaterialManager.AddColorMaterial(Color.Red);
      var skin = model.Skin;

      this.vertices_ = skin.Vertices;
      var lineStrip = skin.AddMesh().AddLineStrip(this.vertices_);
      lineStrip.SetMaterial(material);
      lineStrip.SetLineWidth(1f);

      this.renderer_ = ModelRenderer.CreateDynamic(model);
    }

    var pointCount = Math.Clamp(this.Width, 1, this.vertices_.Count - 1);
    Span<float> waveform = stackalloc float[pointCount + 1];

    ComputeWaveform(source,
                    this.ActivePlayback.SampleOffset,
                    this.ActivePlayback.Looping,
                    this.peakEnvelope_,
                    waveform,
                    out var windowPeak);

    var dt = this.frameStopwatch_.IsRunning
        ? Math.Clamp((float) this.frameStopwatch_.Elapsed.TotalSeconds, 0f, 0.1f)
        : 0.1f;
    this.frameStopwatch_.Restart();

    var targetPeak = MathF.Max(windowPeak, MIN_GAIN_PEAK);
    var tau = targetPeak >= this.peakEnvelope_
        ? AGC_ATTACK_TAU_SECONDS
        : AGC_DECAY_TAU_SECONDS;
    var agcAlpha = 1f - MathF.Exp(-dt / tau);
    this.peakEnvelope_ += (targetPeak - this.peakEnvelope_) * agcAlpha;

    var traceAlpha = 1f - MathF.Exp(-dt / TRACE_SMOOTH_TAU_SECONDS);
    var invGain = 1f / this.peakEnvelope_;
    for (var i = 0; i <= pointCount; ++i) {
      var prev = this.smoothedSamples_[i];
      var smoothed = prev + (waveform[i] - prev) * traceAlpha;
      this.smoothedSamples_[i] = smoothed;

      var taper = GetTukeyTaper_((float) i / pointCount);
      var normalized = Math.Clamp(smoothed * invGain, -1f, 1f);

      var x = (float) i * this.Width / pointCount;
      var y = this.MiddleY - this.Amplitude * taper * normalized;
      this.vertices_[i].SetLocalPosition(x, y, 0);
    }

    if (pointCount + 1 < this.vertices_.Count) {
      var lastY = this.vertices_[pointCount].LocalPosition.Y;

      for (var i = pointCount + 1; i < this.vertices_.Count; ++i) {
        this.vertices_[i].SetLocalPosition(this.Width, lastY, 0);
      }
    }

    this.renderer_!.UpdateBuffer();
    this.renderer_.Render();
  }

  internal static void ComputeWaveform(
      IAotAudioDataSource<short> source,
      int sampleOffset,
      bool looping,
      float currentGainPeak,
      Span<float> destinationSamples,
      out float windowPeak) {
    var isStereo = source.AudioChannelsType == AudioChannelsType.STEREO;
    var windowSamples = Math.Max(1f, source.Frequency * TIME_WINDOW_SECONDS);
    var idealStart = sampleOffset - (int) (windowSamples * 0.5f);

    var triggerStart = FindRisingZeroCrossing_(
        source,
        idealStart,
        looping,
        isStereo,
        Math.Max(1, (int) (source.Frequency * TRIGGER_SEARCH_SECONDS)),
        0.02f * MathF.Max(currentGainPeak, MIN_GAIN_PEAK));

    windowPeak = 0f;
    var pointCount = Math.Max(1, destinationSamples.Length - 1);
    var sampleStep = windowSamples / pointCount;

    for (var i = 0; i < destinationSamples.Length; ++i) {
      var exactOffset = triggerStart + i * sampleStep;
      var i0 = (int) MathF.Floor(exactOffset);
      var t = exactOffset - i0;

      var s0 = ReadSample_(source, i0, looping, isStereo);
      var s1 = ReadSample_(source, i0 + 1, looping, isStereo);
      var sample = s0 + (s1 - s0) * t;

      destinationSamples[i] = sample;
      var abs = MathF.Abs(sample);
      if (abs > windowPeak) {
        windowPeak = abs;
      }
    }
  }

  private static float FindRisingZeroCrossing_(
      IAotAudioDataSource<short> source,
      int startOffset,
      bool looping,
      bool isStereo,
      int maxSearchSamples,
      float hysteresisThreshold) {
    var lpAlpha = 1f - MathF.Exp(-2f * MathF.PI * TRIGGER_LOWPASS_HZ / source.Frequency);
    var lp = ReadSample_(source, startOffset - 32, looping, isStereo);
    for (var i = -31; i <= 0; ++i) {
      var s = ReadSample_(source, startOffset + i, looping, isStereo);
      lp += (s - lp) * lpAlpha;
    }

    var armed = lp < -hysteresisThreshold;
    var prevLp = lp;

    for (var i = 1; i <= maxSearchSamples; ++i) {
      var offset = startOffset + i;
      var curr = ReadSample_(source, offset, looping, isStereo);
      lp += (curr - lp) * lpAlpha;

      if (lp < -hysteresisThreshold) {
        armed = true;
      } else if (armed && prevLp <= 0f && lp > 0f) {
        var denom = lp - prevLp;
        var frac = denom > 1e-6f ? -prevLp / denom : 0f;
        return offset - 1f + frac;
      }

      prevLp = lp;
    }

    return startOffset;
  }

  private static float ReadSample_(
      IAotAudioDataSource<short> source,
      int offset,
      bool looping,
      bool isStereo) {
    if (offset < 0 || offset >= source.LengthInSamples) {
      if (!looping) {
        return 0f;
      }

      offset = offset.Mod0ToMax(source.LengthInSamples);
    }

    return isStereo
        ? (source.GetPcm(AudioChannelType.STEREO_LEFT, offset) +
           source.GetPcm(AudioChannelType.STEREO_RIGHT, offset)) *
          (0.5f * PCM_TO_UNIT)
        : source.GetPcm(AudioChannelType.MONO, offset) * PCM_TO_UNIT;
  }

  private static float GetTukeyTaper_(float u) {
    if (u < EDGE_TAPER_FRACTION) {
      return 0.5f * (1f - MathF.Cos(MathF.PI * u / EDGE_TAPER_FRACTION));
    }

    if (u > 1f - EDGE_TAPER_FRACTION) {
      return 0.5f * (1f - MathF.Cos(MathF.PI * (1f - u) / EDGE_TAPER_FRACTION));
    }

    return 1f;
  }
}