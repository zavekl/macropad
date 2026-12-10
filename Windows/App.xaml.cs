using System;
using System.Linq;
using System.Threading;
using System.Windows;
namespace MPAD;
public partial class App : Application {
 Mutex? mutex;
 protected override void OnStartup(StartupEventArgs e){base.OnStartup(e);mutex=new Mutex(true,"MPAD.SingleInstance",out bool first);if(!first){Shutdown();return;}var w=new Dashboard();MainWindow=w;if(!e.Args.Contains("--tray"))w.Show();}
 protected override void OnExit(ExitEventArgs e){mutex?.Dispose();base.OnExit(e);}
}
