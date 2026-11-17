using System;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using ProtonWidget;

internal static class IntegrationTests
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length != 0)
            return Fixture(args[0]);
        try
        {
            RoundTrip();
            RefusesUnsafeControls("ambiguous");
            RefusesUnsafeControls("disabled");
            RefusesUnsafeControls("missing");
            Console.WriteLine("PASS: real accessibility connect/disconnect, transition, stale-state guard, ambiguous, disabled and missing controls.");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("FAIL: " + error.Message);
            return 1;
        }
    }

    private static int Fixture(string mode)
    {
        Window window = new Window { Title = "Synthetic VPN test fixture", Width = 300, Height = 160,
            ShowInTaskbar = false, Left = 20, Top = 20 };
        StackPanel panel = new StackPanel();
        Button connect = Button(ProtonBridge.ConnectId);
        Button disconnect = Button(ProtonBridge.DisconnectId);
        Button cancel = Button(ProtonBridge.CancelId);
        disconnect.Visibility = mode == "ambiguous" ? Visibility.Visible : Visibility.Collapsed;
        cancel.Visibility = Visibility.Collapsed;
        connect.IsEnabled = mode != "disabled";
        if (mode == "missing")
            connect.Visibility = Visibility.Collapsed;
        panel.Children.Add(connect);
        panel.Children.Add(disconnect);
        panel.Children.Add(cancel);
        connect.Click += delegate
        {
            connect.Visibility = Visibility.Collapsed;
            cancel.Visibility = Visibility.Visible;
            DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
            timer.Tick += delegate { cancel.Visibility = Visibility.Collapsed; disconnect.Visibility = Visibility.Visible; timer.Stop(); };
            timer.Start();
        };
        disconnect.Click += delegate { disconnect.Visibility = Visibility.Collapsed; connect.Visibility = Visibility.Visible; };
        window.Content = panel;
        return new Application().Run(window);
    }

    private static Button Button(string id)
    {
        Button result = new Button { Content = "Synthetic control" };
        AutomationProperties.SetAutomationId(result, id);
        return result;
    }

    private static Process Start(string mode)
    {
        return Process.Start(new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName, mode)
            { UseShellExecute = false });
    }

    private static AutomationElement Window(Process process)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            process.Refresh();
            if (process.HasExited)
                throw new Exception("Fixture exited before its window was ready.");
            AutomationElement window = AutomationElement.RootElement.FindFirst(TreeScope.Children,
                new PropertyCondition(AutomationElement.ProcessIdProperty, process.Id));
            if (window != null)
                return window;
            Thread.Sleep(100);
        }
        throw new Exception("Fixture window timed out.");
    }

    private static void WaitFor(AutomationElement window, VpnState state)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(8);
        while (DateTime.UtcNow < deadline)
        {
            if (ProtonBridge.ReadWindow(window) == state)
                return;
            Thread.Sleep(50);
        }
        throw new Exception("Expected fixture state: " + state);
    }

    private static void Stop(Process process)
    {
        if (!process.HasExited)
        {
            AutomationElement window = AutomationElement.RootElement.FindFirst(TreeScope.Children,
                new PropertyCondition(AutomationElement.ProcessIdProperty, process.Id));
            if (window != null)
                ((WindowPattern)window.GetCurrentPattern(WindowPattern.Pattern)).Close();
            if (!process.WaitForExit(3000))
            {
                process.Kill();
                process.WaitForExit();
            }
        }
        process.Dispose();
    }

    private static void RoundTrip()
    {
        Process process = Start("normal");
        try
        {
            AutomationElement window = Window(process);
            WaitFor(window, VpnState.Disconnected);
            ProtonBridge.InvokeWindow(window, VpnState.Disconnected);
            WaitFor(window, VpnState.Connecting);
            bool transitionRejected = false;
            try { ProtonBridge.InvokeWindow(window, VpnState.Connecting); }
            catch (InvalidOperationException) { transitionRejected = true; }
            if (!transitionRejected)
                throw new Exception("A transition was incorrectly treated as actionable.");
            WaitFor(window, VpnState.Connected);
            bool rejected = false;
            try { ProtonBridge.InvokeWindow(window, VpnState.Disconnected); }
            catch (InvalidOperationException) { rejected = true; }
            if (!rejected)
                throw new Exception("Stale state was not rejected.");
            WaitFor(window, VpnState.Connected);
            ProtonBridge.InvokeWindow(window, VpnState.Connected);
            WaitFor(window, VpnState.Disconnected);
        }
        finally { Stop(process); }
    }

    private static void RefusesUnsafeControls(string mode)
    {
        Process process = Start(mode);
        try
        {
            AutomationElement window = Window(process);
            WaitFor(window, VpnState.Unavailable);
            bool rejected = false;
            try { ProtonBridge.InvokeWindow(window, VpnState.Disconnected); }
            catch (InvalidOperationException) { rejected = true; }
            if (!rejected)
                throw new Exception("Unsafe controls were not rejected: " + mode);
        }
        finally { Stop(process); }
    }
}
