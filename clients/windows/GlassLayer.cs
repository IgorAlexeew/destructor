using System.Numerics;
using System.Runtime.InteropServices;
using Windows.System;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;
using WinRT;

namespace Destructor.Windows;

// This visual sits below the WebView child. Only DWM has access to the desktop.
internal sealed class GlassLayer : IAsyncDisposable
{
    private DispatcherQueueController? queue;
    private Compositor? compositor;
    private DesktopWindowTarget? target;
    private CompositionBackdropBrush? brush;
    private SpriteVisual? surface;

    public void Attach(IntPtr window)
    {
        if (DispatcherQueue.GetForCurrentThread() == null)
        {
            // DQTYPE_THREAD_CURRENT, DQTAT_COM_STA. WinForms already pumps messages here.
            Marshal.ThrowExceptionForHR(CreateDispatcherQueueController(new(Marshal.SizeOf<QueueOptions>(), 2, 2), out var controller));
            queue = Wrap<DispatcherQueueController>(controller);
        }
        compositor ??= new Compositor();
        brush = compositor.CreateHostBackdropBrush();
        surface = compositor.CreateSpriteVisual();
        surface.RelativeSizeAdjustment = Vector2.One;
        surface.Brush = brush;

        compositor.As<ICompositorDesktopInterop>().CreateDesktopWindowTarget(window, false, out var raw);
        target = Wrap<DesktopWindowTarget>(raw);
        target.Root = surface;
    }

    // Mix clear glass with the native blurred backdrop. The page sets its own tint independently.
    public void SetBlur(int percentage)
    {
        if (surface == null) return;
        surface.Opacity = percentage / 100f;
        surface.IsVisible = percentage != 0;
    }

    public void Detach()
    {
        // Closing the target also closes its visual tree. Never reuse that tree on re-enable.
        target?.Dispose();
        target = null;
        surface?.Dispose();
        surface = null;
        brush?.Dispose();
        brush = null;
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
