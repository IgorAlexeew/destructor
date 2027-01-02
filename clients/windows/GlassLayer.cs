using System.Numerics;
using System.Runtime.InteropServices;
using Windows.System;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;
using WinRT;
using CompositionColor = Windows.UI.Color;

namespace Destructor.Windows;

// This visual sits below the WebView child. Only DWM has access to the desktop.
internal sealed class GlassLayer : IAsyncDisposable
{
    private DispatcherQueueController? queue;
    private Compositor? compositor;
    private DesktopWindowTarget? target;
    private CompositionBackdropBrush? backdrop;
    private CompositionEffectBrush? effect;
    private CompositionColorBrush? tone;
    private SpriteVisual? surface;
    private bool light;

    public void Attach(IntPtr window)
    {
        if (DispatcherQueue.GetForCurrentThread() == null)
        {
            // DQTYPE_THREAD_CURRENT, DQTAT_COM_STA. WinForms already pumps messages here.
            Marshal.ThrowExceptionForHR(CreateDispatcherQueueController(new(Marshal.SizeOf<QueueOptions>(), 2, 2), out var controller));
            queue = Wrap<DispatcherQueueController>(controller);
        }
        compositor ??= new Compositor();
        // The host backdrop already has a fixed blur. Sample the raw backdrop and blur it once.
        backdrop = compositor.CreateBackdropBrush();
        surface = compositor.CreateSpriteVisual();
        surface.RelativeSizeAdjustment = Vector2.One;

        compositor.As<ICompositorDesktopInterop>().CreateDesktopWindowTarget(window, false, out var raw);
        target = Wrap<DesktopWindowTarget>(raw);
        target.Root = surface;
    }

    // This composition target is sized in physical pixels. Preserve small steps for fine text,
    // with more range at the top for large shapes (20 logical pixels at full strength).
    internal static float Deviation(int percentage, uint dpi)
    {
        var t = percentage / 100f;
        return (4f + 16f * t) * t * dpi / 96f;
    }

    public void Update(PanelAppearance appearance, uint dpi)
    {
        if (surface == null || compositor == null || backdrop == null) return;
        var isLight = appearance.Mode == "light";
        if (effect == null || light != isLight)
        {
            using var factory = compositor.CreateEffectFactory(GlassEffect.Create(isLight), [GlassEffect.Amount]);
            tone ??= compositor.CreateColorBrush();
            // At 80% transparency keep text readable over white and black windows.
            // The blend leaves dark pixels alone in dark mode and bright pixels alone in light mode.
            tone.Color = isLight ? CompositionColor.FromArgb(227, 202, 202, 202)
                                 : CompositionColor.FromArgb(201, 72, 72, 72);
            var next = factory.CreateBrush();
            using var previous = effect;
            effect = next;
            effect.SetSourceParameter(GlassEffect.Input, backdrop);
            effect.SetSourceParameter(GlassEffect.Tone, tone);
            surface.Brush = effect;
            light = isLight;
        }
        effect.Properties.InsertScalar(GlassEffect.Amount, Deviation(appearance.Blur, dpi));
    }

    public void Detach()
    {
        // Closing the target also closes its visual tree. Never reuse that tree on re-enable.
        target?.Dispose();
        target = null;
        surface?.Dispose();
        surface = null;
        effect?.Dispose();
        effect = null;
        tone?.Dispose();
        tone = null;
        backdrop?.Dispose();
        backdrop = null;
    }

    public async ValueTask DisposeAsync()
    {
        Detach();
        compositor?.Dispose();
        if (queue != null) await queue.ShutdownQueueAsync();
    }

    private static T Wrap<T>(IntPtr pointer)
    {
        try { return MarshalInterface<T>.FromAbi(pointer); }
        finally { Marshal.Release(pointer); }
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct QueueOptions(int Size, int ThreadType, int Apartment);

    [DllImport("CoreMessaging.dll")]
    private static extern int CreateDispatcherQueueController(QueueOptions options, out IntPtr queue);

    [ComImport, Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ICompositorDesktopInterop
    {
        void CreateDesktopWindowTarget(IntPtr window, [MarshalAs(UnmanagedType.Bool)] bool onTop, out IntPtr target);
    }
}
