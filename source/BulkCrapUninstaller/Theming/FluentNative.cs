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
