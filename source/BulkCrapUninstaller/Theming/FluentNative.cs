/*
    Copyright (c) 2026 Bulk Crap Uninstaller contributors
    Apache License Version 2.0
*/

using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BulkCrapUninstaller.Theming
{
    internal static class FluentNative
    {
        // DWMWA_USE_IMMERSIVE_DARK_MODE is 20 from Windows 10 20H1 on, and was 19 on 1809 to 1909
        private const int DwmwaUseImmersiveDarkMode = 20;
        private const int DwmwaUseImmersiveDarkModeOld = 19;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string subAppName, string subIdList);

        public static void SetDarkTitleBar(Form form, bool dark)
        {
            if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763) || !form.IsHandleCreated) return;

            var value = dark ? 1 : 0;
            try
            {
                if (DwmSetWindowAttribute(form.Handle, DwmwaUseImmersiveDarkMode, ref value, sizeof(int)) != 0)
                    DwmSetWindowAttribute(form.Handle, DwmwaUseImmersiveDarkModeOld, ref value, sizeof(int));
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
                Console.WriteLine(ex);
            }
        }

        /// <summary>
        ///     Dark scroll bars and headers for native lists and scrolling panels.
        /// </summary>
        public static void SetDarkScrollbars(Control control, bool dark)
        {
            if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763) || !control.IsHandleCreated) return;

            try
            {
                SetWindowTheme(control.Handle, dark ? "DarkMode_Explorer" : "Explorer", null);
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
                Console.WriteLine(ex);
            }
        }

        /// <summary>
        ///     Dark column headers for a native list header control.
        /// </summary>
        public static void SetDarkHeader(IntPtr headerHandle, bool dark)
        {
            if (headerHandle == IntPtr.Zero || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763)) return;

            try
            {
                SetWindowTheme(headerHandle, dark ? "DarkMode_ItemsView" : "ItemsView", null);
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
                Console.WriteLine(ex);
            }
        }

        /// <summary>Give a window the theme it had before; null means Windows' default.</summary>
        public static void ResetTheme(IntPtr handle, string theme)
        {
            if (handle == IntPtr.Zero) return;
            try
            {
                SetWindowTheme(handle, theme, null);
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
                Console.WriteLine(ex);
            }
        }

        // DWMWA_WINDOW_CORNER_PREFERENCE and DWMWA_BORDER_COLOR came with Windows 11
        private const int DwmwaCornerPreference = 33;
        private const int DwmwaBorderColor = 34;
        private const int DwmCornerDefault = 0;
        private const int DwmCornerRound = 2;
        private const int DwmColorDefault = -1;

        public static bool HasRoundedWindows { get; } = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000);

        /// <summary>Rounded corners and a hairline border for a menu, drawn by Windows 11 itself.</summary>
        public static void SetFlyoutFrame(IntPtr handle, System.Drawing.Color? border)
        {
            if (!HasRoundedWindows || handle == IntPtr.Zero) return;
            var corner = border.HasValue ? DwmCornerRound : DwmCornerDefault;
            var color = border.HasValue ? System.Drawing.ColorTranslator.ToWin32(border.Value) : DwmColorDefault;
            DwmSetWindowAttribute(handle, DwmwaCornerPreference, ref corner, sizeof(int));
            DwmSetWindowAttribute(handle, DwmwaBorderColor, ref color, sizeof(int));
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(System.Drawing.Point point);

        [DllImport("user32.dll")]
        private static extern bool RedrawWindow(IntPtr hwnd, IntPtr area, IntPtr region, int flags);

        private const int WmSetRedraw = 0x000B;
        private const int WmQueryUiState = 0x0129;
        private const int UisfHideFocus = 1;
        // RDW_INVALIDATE | RDW_ERASE | RDW_ALLCHILDREN | RDW_FRAME
        private const int RedrawEverything = 0x0001 | 0x0004 | 0x0080 | 0x0400;

        /// <summary>Windows hides focus marks until the keyboard is used.</summary>
        public static bool ShowsFocusCues(Control control) =>
            ((long)SendMessage(control.Handle, WmQueryUiState, IntPtr.Zero, IntPtr.Zero) & UisfHideFocus) == 0;

        public static bool IsUnderCursor(Control control) => WindowFromPoint(Cursor.Position) == control.Handle;

        /// <summary>Paint a window again after BeginControlUpdate, with its frame and everything in it.</summary>
        public static void ResumePainting(Control control)
        {
            if (!control.IsHandleCreated) return;
            SendMessage(control.Handle, WmSetRedraw, (IntPtr)1, IntPtr.Zero);
            RedrawWindow(control.Handle, IntPtr.Zero, IntPtr.Zero, RedrawEverything);
        }

        #region Form watcher

        private delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

        private const int WhCbt = 5;
        private const int HcbtActivate = 5;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll")]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        private static HookProc _hookProc;
        private static IntPtr _hook;
        private static Action<Form> _onFormActivating;

        /// <summary>
        ///     Call back for every WinForms window of the UI thread just before it is activated, so a window
        ///     gets its theme before its first paint. WinForms has no global "form created" event.
        /// </summary>
        public static void StartFormWatcher(Action<Form> onFormActivating)
        {
            if (_hook != IntPtr.Zero) return;

            _onFormActivating = onFormActivating;
            // Keep the delegate in a field so the GC never collects it while Windows still calls it
            _hookProc = FormWatcherProc;
            _hook = SetWindowsHookEx(WhCbt, _hookProc, IntPtr.Zero, GetCurrentThreadId());
        }

        public static void StopFormWatcher()
        {
            if (_hook == IntPtr.Zero) return;
            UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }

        private static IntPtr FormWatcherProc(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code == HcbtActivate)
            {
                try
                {
                    if (Control.FromHandle(wParam) is Form form)
                        _onFormActivating?.Invoke(form);
                }
                catch (Exception ex)
                {
                    // Never let a theming problem break window activation
                    Console.WriteLine(ex);
                }
            }

            return CallNextHookEx(_hook, code, wParam, lParam);
        }

        #endregion
    }
}
