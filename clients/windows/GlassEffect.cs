using System.Runtime.InteropServices;
using Windows.Graphics.Effects;
using Windows.UI.Composition;
using WinRT;

namespace Destructor.Windows;

// Windows requires a public COM interface for this descriptor. Order follows windows.graphics.effects.interop.h.
[ComVisible(true), Guid("2FC57384-A068-44D7-A331-30982FCF7177"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IGraphicsEffectD2D1Interop
{
    void GetEffectId(out Guid id);
    void GetNamedPropertyMapping([MarshalAs(UnmanagedType.LPWStr)] string name, out uint index, out uint mapping);
    void GetPropertyCount(out uint count);
    void GetProperty(uint index, out IntPtr value);
    void GetSource(uint index, out IntPtr source);
    void GetSourceCount(out uint count);
}

// Limit highlights (dark mode) or shadows (light mode) before blurring the backdrop.
// Windows Composition owns the input pixels and executes both effects.
[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
internal sealed class GlassEffect(Guid id, string name, object[] properties, params IGraphicsEffectSource[] inputs)
    : IGraphicsEffect, IGraphicsEffectD2D1Interop, ICustomQueryInterface
{
    internal const string Amount = "Blur.StandardDeviation";
    internal const string Input = "Backdrop";
    internal const string Tone = "Tone";
    private static readonly Guid PropertyValueId = new("4BD682DD-7554-40E9-9A9B-82654EDE7E62");

    internal static GlassEffect Create(bool light)
    {
        // CLSID_D2D1Blend. D2D1_BLEND_MODE_LIGHTEN / DARKEN.
        var contrast = new GlassEffect(new("81C5B77B-13F8-4CDD-AD20-C890547AC65D"), "Contrast", [light ? 3u : 2u],
            new CompositionEffectSourceParameter(Input), new CompositionEffectSourceParameter(Tone));
        // CLSID_D2D1GaussianBlur. Standard deviation, balanced optimization, hard borders.
        return new GlassEffect(new("1FEB6D69-2FE6-4AC9-8C58-1D7F93E7A6A5"), "Blur", [0f, 1u, 1u], contrast);
    }

    public string Name { get; set; } = name;

    public void GetEffectId(out Guid value) => value = id;

    public void GetNamedPropertyMapping(string property, out uint index, out uint mapping)
    {
        if (Name != "Blur" || property != "StandardDeviation") throw new ArgumentException(nameof(property));
        index = 0;
        mapping = 1; // GRAPHICS_EFFECT_PROPERTY_MAPPING_DIRECT
    }

    public void GetPropertyCount(out uint count) => count = (uint)properties.Length;

    public void GetProperty(uint index, out IntPtr value)
    {
        var boxed = MarshalInspectable<object>.FromManaged(properties[index]);
        try { Marshal.ThrowExceptionForHR(Marshal.QueryInterface(boxed, in PropertyValueId, out value)); }
        finally { Marshal.Release(boxed); }
    }

    public void GetSourceCount(out uint count) => count = (uint)inputs.Length;

    public void GetSource(uint index, out IntPtr value) =>
        value = MarshalInterface<IGraphicsEffectSource>.FromManaged(inputs[index]);

    // The projected WinRT effect and its native Direct2D description share one object.
    CustomQueryInterfaceResult ICustomQueryInterface.GetInterface(ref Guid iid, out IntPtr result)
    {
        if (iid != typeof(IGraphicsEffectD2D1Interop).GUID)
        {
            result = IntPtr.Zero;
            return CustomQueryInterfaceResult.NotHandled;
        }
        result = Marshal.GetComInterfaceForObject(this, typeof(IGraphicsEffectD2D1Interop), CustomQueryInterfaceMode.Ignore);
        return CustomQueryInterfaceResult.Handled;
    }
}
