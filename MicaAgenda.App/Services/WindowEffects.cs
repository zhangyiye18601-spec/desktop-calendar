using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using DesktopCalendar.App.Models;

namespace DesktopCalendar.App.Services;

public static class WindowEffects
{
    public static void Apply(Window window, CalendarBackgroundMode mode)
    {
        if (!UsesAcrylic(mode))
        {
            Disable(window);
            return;
        }

        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        var accent = new AccentPolicy
        {
            AccentState = AccentState.EnableAcrylicBlurBehind,
            GradientColor = GetGradientColor(mode)
        };

        var accentSize = Marshal.SizeOf(accent);
        var accentPtr = Marshal.AllocHGlobal(accentSize);

        try
        {
            Marshal.StructureToPtr(accent, accentPtr, false);
            var data = new WindowCompositionAttributeData
            {
                Attribute = WindowCompositionAttribute.AccentPolicy,
                SizeOfData = accentSize,
                Data = accentPtr
            };

            SetWindowCompositionAttribute(handle, ref data);
        }
        finally
        {
            Marshal.FreeHGlobal(accentPtr);
        }
    }

    private static void Disable(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        var accent = new AccentPolicy { AccentState = AccentState.Disabled };
        var accentSize = Marshal.SizeOf(accent);
        var accentPtr = Marshal.AllocHGlobal(accentSize);

        try
        {
            Marshal.StructureToPtr(accent, accentPtr, false);
            var data = new WindowCompositionAttributeData
            {
                Attribute = WindowCompositionAttribute.AccentPolicy,
                SizeOfData = accentSize,
                Data = accentPtr
            };
            SetWindowCompositionAttribute(handle, ref data);
        }
        finally
        {
            Marshal.FreeHGlobal(accentPtr);
        }
    }

    [DllImport("user32.dll")]
    private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

    private static bool UsesAcrylic(CalendarBackgroundMode mode)
    {
        return mode is CalendarBackgroundMode.Glass
            or CalendarBackgroundMode.FrostedWhite
            or CalendarBackgroundMode.FrostedGray
            or CalendarBackgroundMode.FrostedDark
            or CalendarBackgroundMode.AcrylicBlue
            or CalendarBackgroundMode.AcrylicMint;
    }

    private static int GetGradientColor(CalendarBackgroundMode mode)
    {
        return mode switch
        {
            CalendarBackgroundMode.FrostedGray => unchecked((int)0xA0E5E7EB),
            CalendarBackgroundMode.FrostedDark => unchecked((int)0xB01F2937),
            CalendarBackgroundMode.AcrylicBlue => unchecked((int)0xA0DBEAFE),
            CalendarBackgroundMode.AcrylicMint => unchecked((int)0xA0D1FAE5),
            _ => unchecked((int)0xAAFFFFFF)
        };
    }

    private enum WindowCompositionAttribute
    {
        AccentPolicy = 19
    }

    private enum AccentState
    {
        Disabled = 0,
        EnableAcrylicBlurBehind = 4
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AccentPolicy
    {
        public AccentState AccentState;
        public int AccentFlags;
        public int GradientColor;
        public int AnimationId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowCompositionAttributeData
    {
        public WindowCompositionAttribute Attribute;
        public IntPtr Data;
        public int SizeOfData;
    }
}
