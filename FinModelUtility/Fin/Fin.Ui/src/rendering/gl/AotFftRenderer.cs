using System.Diagnostics;
using System.Drawing;

using fin.audio;
using fin.math;
using fin.model;
using fin.model.impl;
using fin.ui.rendering.gl.model;

using MathNet.Numerics.IntegralTransforms;


namespace fin.ui.rendering.gl;

public sealed class AotFftRenderer : IRenderable {
  private const int MAX_POINT_COUNT = 1000;
  private const int WINDOW_SIZE = 4096;
  private const int FFT_SIZE = 16384;
  private const float MIN_FREQUENCY_HZ = 35f;
  private const float MAX_FREQUENCY_HZ = 16_000f;
  private const float MIN_DECIBELS = -65f;
  private const float PCM_TO_UNIT = 1f / 32768f;
  private const float SPECTRUM_SCALE = 4f / WINDOW_SIZE;
  private const float ATTACK_TAU_SECONDS = 0.025f;
  private const float DECAY_TAU_SECONDS = 0.14f;

  private static readonly float[] hannWindow_ = CreateHannWindow_();

  private IReadOnlyList<IVertex>? vertices_;
  private IDynamicModelRenderer? renderer_;

  private readonly float[] samples_ = new float[FFT_SIZE + 2];
  private readonly float[] smoothedLevels_ = new float[MAX_POINT_COUNT];
  private readonly Stopwatch frameStopwatch_ = new();

  public IAotAudioPlayback<short>? ActivePlayback {
    get;
    set {
      if (ReferenceEquals(field, value)) {
        return;
      }

      field = value;
      Array.Clear(this.smoothedLevels_);
      this.frameStopwatch_.Reset();
    }
  }

  public int Width { get; set; }
  public float MiddleY { get; set; }
  public float Amplitude { get; set; }

  ~AotFftRenderer() => this.ReleaseUnmanagedResources_();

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
    Span<float> rawLevels = stackalloc float[pointCount + 1];
    ComputeSpectrum(source,
                    this.ActivePlayback.SampleOffset,
                    this.samples_,
                    rawLevels);

    var dt = this.frameStopwatch_.IsRunning
        ? Math.Clamp((float) this.frameStopwatch_.Elapsed.TotalSeconds, 0f, 0.1f)
        : 0.1f;
    this.frameStopwatch_.Restart();

    var attackAlpha = 1f - MathF.Exp(-dt / ATTACK_TAU_SECONDS);
    var decayAlpha = 1f - MathF.Exp(-dt / DECAY_TAU_SECONDS);

    var bottomY = this.MiddleY + this.Amplitude;
    var heightSpan = 2f * this.Amplitude;
    for (var i = 0; i <= pointCount; ++i) {
      var left = rawLevels[Math.Max(0, i - 1)];
      var center = rawLevels[i];
      var right = rawLevels[Math.Min(pointCount, i + 1)];
      var target = 0.25f * left + 0.5f * center + 0.25f * right;

      var prev = this.smoothedLevels_[i];
      var alpha = target >= prev ? attackAlpha : decayAlpha;
      var level = prev + (target - prev) * alpha;
      this.smoothedLevels_[i] = level;

      var x = (float) i * this.Width / pointCount;
      var y = bottomY - level * heightSpan;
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

  internal static void ComputeSpectrum(
      IAotAudioDataSource<short> source,
      int sampleOffset,
      float[] fftBuffer,
      Span<float> destinationLevels) {
    var baseSampleOffset = sampleOffset - WINDOW_SIZE / 2;
    var isStereo = source.AudioChannelsType == AudioChannelsType.STEREO;

    for (var i = 0; i < WINDOW_SIZE; ++i) {
      var offset = (baseSampleOffset + i).Mod0ToMax(source.LengthInSamples);
      var sample = isStereo
          ? (source.GetPcm(AudioChannelType.STEREO_LEFT, offset) +
             source.GetPcm(AudioChannelType.STEREO_RIGHT, offset)) *
            (0.5f * PCM_TO_UNIT)
          : source.GetPcm(AudioChannelType.MONO, offset) * PCM_TO_UNIT;

      fftBuffer[i] = sample * hannWindow_[i];
    }

    Array.Clear(fftBuffer, WINDOW_SIZE, FFT_SIZE + 2 - WINDOW_SIZE);

    Fourier.ForwardReal(fftBuffer, FFT_SIZE, FourierOptions.NoScaling);

    var maxBin = FFT_SIZE / 2;
    var binHz = (float) source.Frequency / FFT_SIZE;
    var maxFrequency = MathF.Min(MAX_FREQUENCY_HZ, source.Frequency * 0.5f);
    var minFrequency = MathF.Min(MIN_FREQUENCY_HZ, maxFrequency * 0.5f);
    var freqRatio = maxFrequency / minFrequency;
    var bandCount = destinationLevels.Length;

    for (var i = 0; i < bandCount; ++i) {
      var f0 = minFrequency * MathF.Pow(freqRatio, (float) i / bandCount);
      var f1 = minFrequency * MathF.Pow(freqRatio, (float) (i + 1) / bandCount);

      if (f1 - f0 <= binHz) {
        var fCenter = MathF.Sqrt(f0 * f1);
        var exactBin = fCenter / binHz;
        var b1 = Math.Clamp((int) MathF.Floor(exactBin), 1, maxBin - 1);
        var t = Math.Clamp(exactBin - b1, 0f, 1f);

        var l0 = SampleBinLevel_(fftBuffer, Math.Max(0, b1 - 1));
        var l1 = SampleBinLevel_(fftBuffer, b1);
        var l2 = SampleBinLevel_(fftBuffer, Math.Min(maxBin, b1 + 1));
        var l3 = SampleBinLevel_(fftBuffer, Math.Min(maxBin, b1 + 2));

        destinationLevels[i] =
            Math.Clamp(CatmullRom_(l0, l1, l2, l3, t), 0f, 1f);
      } else {
        var binStart = Math.Clamp((int) MathF.Floor(f0 / binHz), 1, maxBin);
        var binEnd = Math.Clamp((int) MathF.Ceiling(f1 / binHz), binStart, maxBin);

        var peakMagnitude = 0f;
        for (var bin = binStart; bin <= binEnd; ++bin) {
          var re = fftBuffer[2 * bin];
          var im = fftBuffer[2 * bin + 1];
          var magnitude = MathF.Sqrt(re * re + im * im);
          if (magnitude > peakMagnitude) {
            peakMagnitude = magnitude;
          }
        }

        destinationLevels[i] = MagnitudeToLevel_(peakMagnitude);
      }
    }
  }

  private static float SampleBinLevel_(float[] fftBuffer, int bin) {
    var re = fftBuffer[2 * bin];
    var im = fftBuffer[2 * bin + 1];
    return MagnitudeToLevel_(MathF.Sqrt(re * re + im * im));
  }

  private static float MagnitudeToLevel_(float magnitude) {
    var normalized = magnitude * SPECTRUM_SCALE;
    var db = 20f * MathF.Log10(MathF.Max(normalized, 1e-6f));
    return Math.Clamp((db - MIN_DECIBELS) / -MIN_DECIBELS, 0f, 1f);
  }

  private static float CatmullRom_(
      float p0,
      float p1,
      float p2,
      float p3,
      float t) {
    var t2 = t * t;
    var t3 = t2 * t;
    return 0.5f * (2f * p1 +
                   (-p0 + p2) * t +
                   (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                   (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
  }

  private static float[] CreateHannWindow_() {
    var window = new float[WINDOW_SIZE];
    var denom = WINDOW_SIZE - 1;
    for (var i = 0; i < WINDOW_SIZE; ++i) {
      window[i] = 0.5f * (1f - MathF.Cos(2f * MathF.PI * i / denom));
    }

    return window;
  }
}