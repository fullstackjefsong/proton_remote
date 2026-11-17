using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;

namespace ProtonWidget
{
    internal enum VpnState { Unavailable, Disconnected, Connecting, Connected, TunnelActive, TunnelInactive }

    internal sealed class Snapshot
    {
        internal readonly VpnState State;
        internal readonly string Detail;

        internal Snapshot(VpnState state, string detail)
        {
            State = state;
            Detail = detail;
        }
    }

    internal static class ProtonBridge
    {
        internal const string ConnectId = "ConnectionCardConnectButton";
        internal const string DisconnectId = "ConnectionCardDisconnectButton";
        internal const string CancelId = "ConnectionCardCancelButton";

        [DllImport("user32.dll")]
        private static extern bool ShowWindowAsync(IntPtr window, int command);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr window);

        private static AutomationElement FindButton(AutomationElement window, string id)
        {
            return window.FindFirst(TreeScope.Descendants, new AndCondition(
                new PropertyCondition(AutomationElement.AutomationIdProperty, id),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                new PropertyCondition(AutomationElement.IsOffscreenProperty, false)));
        }

        internal static VpnState ReadWindow(AutomationElement window)
        {
            // Collapsed controls can remain in the tree. Never read names or values.
            AutomationElement connect = FindButton(window, ConnectId);
            AutomationElement disconnect = FindButton(window, DisconnectId);
            AutomationElement cancel = FindButton(window, CancelId);
            int count = (connect == null ? 0 : 1) + (disconnect == null ? 0 : 1) + (cancel == null ? 0 : 1);
            if (count != 1)
                return VpnState.Unavailable;
            if (cancel != null)
                return VpnState.Connecting;
            if (connect != null && connect.Current.IsEnabled)
                return VpnState.Disconnected;
            if (disconnect != null && disconnect.Current.IsEnabled)
                return VpnState.Connected;
            return VpnState.Unavailable;
        }

        internal static void InvokeWindow(AutomationElement window, VpnState expected)
        {
            if (expected != VpnState.Connected && expected != VpnState.Disconnected)
                throw new InvalidOperationException("Open Proton VPN to control this connection.");
            if (ReadWindow(window) != expected)
                throw new InvalidOperationException("Connection state changed. Wait for refresh and try again.");

            AutomationElement button = FindButton(window,
                expected == VpnState.Connected ? DisconnectId : ConnectId);
            object pattern;
            if (button == null || !button.Current.IsEnabled ||
                !button.TryGetCurrentPattern(InvokePattern.Pattern, out pattern))
                throw new InvalidOperationException("Proton's connection control is unavailable. Open the app.");
            ((InvokePattern)pattern).Invoke();
        }

        private static AutomationElement FindWindow()
        {
            foreach (Process process in Process.GetProcessesByName("ProtonVPN.Client"))
            {
                using (process)
                {
                    AutomationElementCollection windows = AutomationElement.RootElement.FindAll(
                        TreeScope.Children,
                        new PropertyCondition(AutomationElement.ProcessIdProperty, process.Id));
                    foreach (AutomationElement window in windows)
                    {
                        if (ReadWindow(window) != VpnState.Unavailable)
                            return window;
                    }
                }
            }
            return null;
        }

        internal static Snapshot Read()
        {
            AutomationElement window = FindWindow();
            if (window != null)
            {
                VpnState state = ReadWindow(window);
                if (state != VpnState.Unavailable)
                    return new Snapshot(state, state == VpnState.Connecting
                        ? "Proton is changing the connection."
                        : "Live status from the Proton app.");
            }

            bool foundProtonAdapter = false;
            foreach (NetworkInterface adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                bool proton = adapter.Description.IndexOf("ProtonVPN", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    adapter.Description.IndexOf("Proton VPN", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    adapter.Name.Equals("ProtonVPN", StringComparison.OrdinalIgnoreCase) ||
                    adapter.Name.Equals("ProtonVPN TUN", StringComparison.OrdinalIgnoreCase);
                if (proton && adapter.OperationalStatus == OperationalStatus.Up)
                    return new Snapshot(VpnState.TunnelActive, "Tunnel adapter is up; internet access not verified.");
                foundProtonAdapter |= proton;
            }
            if (foundProtonAdapter)
                return new Snapshot(VpnState.TunnelInactive, "No Proton-labelled adapter is up. App status unavailable.");
            return new Snapshot(VpnState.Unavailable, "Open Proton VPN on its Home screen to read status.");
        }

        internal static void Toggle(VpnState expected)
        {
            AutomationElement window = FindWindow();
            if (window == null)
            {
                OpenApp();
                DateTime deadline = DateTime.UtcNow.AddSeconds(6);
                while (window == null && DateTime.UtcNow < deadline)
                {
                    Thread.Sleep(200);
                    window = FindWindow();
                }
            }
            if (window == null)
                throw new InvalidOperationException("Open Proton VPN on its Home screen, then try again.");
            if (expected == VpnState.TunnelActive)
                expected = VpnState.Connected;
            else if (expected == VpnState.TunnelInactive)
                expected = VpnState.Disconnected;
            InvokeWindow(window, expected);
        }

        internal static void OpenApp()
        {
            foreach (Process process in Process.GetProcessesByName("ProtonVPN.Client"))
            {
                using (process)
                {
                    IntPtr handle = process.MainWindowHandle;
                    if (handle != IntPtr.Zero)
                    {
                        ShowWindowAsync(handle, 9);
                        if (SetForegroundWindow(handle))
                            return;
                    }
                }
            }

            string[] roots = {
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
            };
            foreach (string root in roots)
            {
                if (String.IsNullOrEmpty(root))
                    continue;
                string launcher = Path.Combine(root, "Proton", "VPN", "ProtonVPN.Launcher.exe");
                if (File.Exists(launcher))
                {
                    Process.Start(new ProcessStartInfo(launcher, "-OpenOnDesktop") { UseShellExecute = true });
                    return;
                }
            }
            throw new FileNotFoundException("Proton VPN was not found. Install the official Windows app first.");
        }

        internal static string SafeError(Exception error)
        {
            if (error is InvalidOperationException && error.Message.StartsWith("Connection state changed."))
                return "Connection state changed. Wait for refresh and try again.";
            if (error is FileNotFoundException)
                return "Proton VPN was not found. Install the official Windows app.";
            if (error is Win32Exception || error is UnauthorizedAccessException)
                return "Windows blocked access. Run both apps as the same standard user.";
            return "Cannot reach Proton's controls. Open its Home screen and try again.";
        }
    }
}
