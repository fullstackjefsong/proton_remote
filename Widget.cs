using System;
using System.ComponentModel;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

namespace ProtonWidget
{
    internal sealed class Widget : Window
    {
        private readonly TextBlock status;
        private readonly TextBlock detail;
        private readonly Button toggle;
        private readonly Button open;
        private readonly Border dot;
        private readonly BackgroundWorker worker = new BackgroundWorker();
        private readonly DispatcherTimer timer = new DispatcherTimer();
        private Snapshot snapshot = new Snapshot(VpnState.Unavailable, "Waiting for Proton VPN.");
        private DateTime workStarted;
        private DateTime lastRead;
        private DateTime actionDeadline;
        private VpnState actionTarget;
        private string notice;
        private string queued;
        private bool acting;
        private bool closing;

        [STAThread]
        private static int Main()
        {
            bool created;
            using (Mutex mutex = new Mutex(true, @"Local\ProtonVpnDesktopWidget", out created))
            {
                if (!created)
                {
                    MessageBox.Show("The Proton VPN widget is already running.", "Proton VPN widget");
                    return 0;
                }
                try
                {
                    return new Application().Run(new Widget());
                }
                catch (Exception)
                {
                    // Deliberately omit exception details, which may contain local paths.
                    MessageBox.Show("The widget could not start. Rebuild it or check Windows desktop support.",
                        "Proton VPN widget", MessageBoxButton.OK, MessageBoxImage.Error);
                    return 1;
                }
            }
        }

        internal Widget()
        {
            Title = "Proton VPN widget";
            Width = 236;
            Height = 138;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = Math.Max(SystemParameters.WorkArea.Left, SystemParameters.WorkArea.Right - Width - 24);
            Top = SystemParameters.WorkArea.Top + 48;

            Content = XamlReader.Parse(@"
<Border xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
        xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
        Background='#161622' BorderBrush='#39364F' BorderThickness='1' CornerRadius='12' Padding='12,6,12,10'>
 <Border.Resources>
  <Style TargetType='Button'>
   <Setter Property='Foreground' Value='#F5F2FF'/>
   <Setter Property='FontFamily' Value='Segoe UI'/>
   <Setter Property='FontSize' Value='12'/>
   <Setter Property='Cursor' Value='Hand'/>
   <Setter Property='Template'>
    <Setter.Value><ControlTemplate TargetType='Button'>
     <Border x:Name='Surface' Background='{TemplateBinding Background}' CornerRadius='6' Padding='{TemplateBinding Padding}'>
      <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
     </Border>
     <ControlTemplate.Triggers>
      <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Surface' Property='Opacity' Value='0.8'/></Trigger>
      <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Surface' Property='Opacity' Value='0.45'/></Trigger>
      <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Surface' Property='BorderBrush' Value='White'/><Setter TargetName='Surface' Property='BorderThickness' Value='1'/></Trigger>
     </ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value>
   </Setter>
  </Style>
  <Style x:Key='Chrome' TargetType='Button' BasedOn='{StaticResource {x:Type Button}}'>
   <Setter Property='Background' Value='Transparent'/>
   <Setter Property='FontFamily' Value='Segoe MDL2 Assets'/>
   <Setter Property='FontSize' Value='10'/>
   <Setter Property='Foreground' Value='#B5B1C6'/>
   <Setter Property='Width' Value='24'/>
   <Setter Property='Height' Value='22'/>
   <Setter Property='Padding' Value='0'/>
  </Style>
  <Style TargetType='TextBlock'>
   <Setter Property='FontFamily' Value='Segoe UI'/>
   <Setter Property='Foreground' Value='#F5F2FF'/>
  </Style>
 </Border.Resources>
 <Grid>
  <Grid.RowDefinitions>
   <RowDefinition Height='24'/><RowDefinition Height='26'/><RowDefinition Height='30'/><RowDefinition Height='*'/>
  </Grid.RowDefinitions>
  <Grid x:Name='Header' Background='Transparent'>
   <TextBlock Text='PROTON VPN' FontSize='10' FontWeight='SemiBold' Foreground='#B9A6FF' VerticalAlignment='Center'/>
   <StackPanel Orientation='Horizontal' HorizontalAlignment='Right' VerticalAlignment='Center'>
    <Button x:Name='Pin' Style='{StaticResource Chrome}' Content='&#xE718;' ToolTip='Always on top: on' AutomationProperties.Name='Toggle always on top' AutomationProperties.AutomationId='WidgetPin'/>
    <Button x:Name='Minimize' Style='{StaticResource Chrome}' Content='&#xE921;' ToolTip='Minimize to taskbar' AutomationProperties.Name='Minimize' AutomationProperties.AutomationId='WidgetMinimize'/>
    <Button x:Name='Close' Style='{StaticResource Chrome}' Content='&#xE8BB;' ToolTip='Close widget (VPN stays unchanged)' AutomationProperties.Name='Close' AutomationProperties.AutomationId='WidgetClose'/>
   </StackPanel>
  </Grid>
  <StackPanel Grid.Row='1' Orientation='Horizontal' VerticalAlignment='Center'>
   <Border x:Name='Dot' Width='8' Height='8' CornerRadius='4' Background='#A6A1B8' Margin='0,1,8,0'/>
   <TextBlock x:Name='Status' Text='Checking status' FontSize='17' FontWeight='SemiBold' AutomationProperties.AutomationId='WidgetStatus'/>
  </StackPanel>
  <TextBlock x:Name='Detail' Grid.Row='2' FontSize='10.5' Foreground='#B5B1C6' TextWrapping='Wrap' TextTrimming='CharacterEllipsis'
             VerticalAlignment='Top' MaxHeight='30' AutomationProperties.AutomationId='WidgetDetail' AutomationProperties.LiveSetting='Polite'/>
  <Grid Grid.Row='3' VerticalAlignment='Bottom'>
   <Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='8'/><ColumnDefinition Width='*'/></Grid.ColumnDefinitions>
   <Button x:Name='Toggle' Content='Show controls' Background='#6D4AFF' Padding='8,6' AutomationProperties.AutomationId='WidgetToggle'/>
   <Button x:Name='Open' Grid.Column='2' Content='Open Proton' Background='#302C46' Padding='8,6' AutomationProperties.AutomationId='WidgetOpen'/>
  </Grid>
 </Grid>
</Border>");
            FrameworkElement root = (FrameworkElement)Content;
            status = (TextBlock)root.FindName("Status");
            detail = (TextBlock)root.FindName("Detail");
            toggle = (Button)root.FindName("Toggle");
            open = (Button)root.FindName("Open");
            dot = (Border)root.FindName("Dot");
            ((Button)root.FindName("Close")).Click += delegate { Close(); };
            ((Button)root.FindName("Minimize")).Click += delegate { WindowState = WindowState.Minimized; };
            Button pin = (Button)root.FindName("Pin");
            pin.Click += delegate
            {
                Topmost = !Topmost;
                pin.Content = Topmost ? "\uE718" : "\uE77A";
                pin.ToolTip = Topmost ? "Always on top: on" : "Always on top: off";
            };
            ((Grid)root.FindName("Header")).MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                DependencyObject source = e.OriginalSource as DependencyObject;
                while (source != null && !(source is Button))
                    source = VisualTreeHelper.GetParent(source);
                if (source == null && e.LeftButton == MouseButtonState.Pressed)
                    DragMove();
            };
            open.Click += delegate { Request("open"); };
            toggle.Click += delegate { Request(snapshot.State == VpnState.Unavailable ? "open" : "toggle"); };
            worker.DoWork += DoWork;
            worker.RunWorkerCompleted += Completed;
            timer.Interval = TimeSpan.FromSeconds(2);
            timer.Tick += delegate
            {
                if (worker.IsBusy && DateTime.UtcNow - workStarted > TimeSpan.FromSeconds(8))
                {
                    snapshot = new Snapshot(VpnState.Unavailable, "Proton is not responding. Open the app to check.");
                    Render();
                }
                // Skip background polling while minimized; refresh as soon as it is restored.
                if (WindowState != WindowState.Minimized)
                    Begin("read");
            };
            StateChanged += delegate
            {
                if (WindowState != WindowState.Minimized)
                    Begin("read");
            };
            Loaded += delegate { timer.Start(); Begin("read"); };
            Closed += delegate { closing = true; timer.Stop(); };
        }

        private void Request(string command)
        {
            notice = null;
            // A user action that arrives during a background read runs as soon as the read finishes.
            if (worker.IsBusy)
                queued = command;
            else
                Begin(command);
            Render();
        }

        private void Begin(string command)
        {
            if (worker.IsBusy)
                return;
            acting = command != "read";
            if (command == "toggle")
            {
                actionTarget = snapshot.State == VpnState.Disconnected || snapshot.State == VpnState.TunnelInactive
                    ? VpnState.Connected : VpnState.Disconnected;
                actionDeadline = DateTime.UtcNow.AddSeconds(60);
            }
            workStarted = DateTime.UtcNow;
            worker.RunWorkerAsync(new object[] { command, snapshot.State });
            if (acting)
                Render();
        }

        private void DoWork(object sender, DoWorkEventArgs e)
        {
            object[] args = (object[])e.Argument;
            string command = (string)args[0];
            if (command == "open")
                ProtonBridge.OpenApp();
            else if (command == "toggle")
                ProtonBridge.Toggle((VpnState)args[1]);
            e.Result = ProtonBridge.Read();
        }

        private void Completed(object sender, RunWorkerCompletedEventArgs e)
        {
            if (closing)
                return;
            acting = false;
            if (e.Error != null)
            {
                snapshot = new Snapshot(VpnState.Unavailable, "Live status is unavailable.");
                notice = ProtonBridge.SafeError(e.Error);
                actionDeadline = DateTime.MinValue;
            }
            else
            {
                snapshot = (Snapshot)e.Result;
                lastRead = DateTime.UtcNow;
                if (actionDeadline != DateTime.MinValue)
                {
                    if (snapshot.State == actionTarget)
                        actionDeadline = DateTime.MinValue;
                    else if (DateTime.UtcNow >= actionDeadline)
                    {
                        actionDeadline = DateTime.MinValue;
                        notice = "Change not confirmed. Open Proton VPN to check.";
                    }
                }
            }
            if (queued != null)
            {
                string command = queued;
                queued = null;
                Begin(command);
            }
            Render();
        }

        private static void Set(TextBlock target, string text)
        {
            if (target.Text != text)
                target.Text = text;
        }

        private void Render()
        {
            Color color = Color.FromRgb(0xA6, 0xA1, 0xB8);
            string label = "Status unavailable";
            string button = "Show controls";
            switch (snapshot.State)
            {
                case VpnState.Connected: label = "Connected"; button = "Disconnect"; color = Color.FromRgb(0x55, 0xDE, 0xB0); break;
                case VpnState.TunnelActive: label = "Tunnel active"; button = "Disconnect"; color = Color.FromRgb(0xDD, 0xC1, 0x7A); break;
                case VpnState.TunnelInactive: label = "Tunnel inactive"; button = "Connect"; color = Color.FromRgb(0xDD, 0xC1, 0x7A); break;
                case VpnState.Disconnected: label = "Disconnected"; button = "Connect"; color = Color.FromRgb(0xED, 0xA6, 0x9C); break;
                case VpnState.Connecting: label = "Connecting"; button = "Please wait"; color = Color.FromRgb(0xDD, 0xC1, 0x7A); break;
            }
            bool pending = actionDeadline != DateTime.MinValue;
            bool busy = acting || queued != null;
            // Only touch properties that actually changed so periodic reads cause no visible redraw.
            Set(status, label);
            Set(detail, notice ?? (pending ? "Waiting for Proton to confirm the change..." : snapshot.Detail));
            SolidColorBrush current = dot.Background as SolidColorBrush;
            if (current == null || current.Color != color)
                dot.Background = new SolidColorBrush(color);
            string toggleText = pending ? "Please wait" : button;
            if (!toggleText.Equals(toggle.Content))
                toggle.Content = toggleText;
            bool toggleEnabled = !busy && !pending && snapshot.State != VpnState.Connecting;
            if (toggle.IsEnabled != toggleEnabled)
                toggle.IsEnabled = toggleEnabled;
            if (open.IsEnabled != !busy)
                open.IsEnabled = !busy;
            string checkedAt = lastRead == default(DateTime) ? "Refreshing every 2 seconds"
                : "Refreshes every 2 seconds. Last checked " + lastRead.ToLocalTime().ToString("HH:mm:ss");
            status.ToolTip = checkedAt;
        }
    }
}
