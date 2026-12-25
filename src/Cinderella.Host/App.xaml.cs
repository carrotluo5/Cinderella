using System;
using System.Windows;

namespace Cinderella.Host
{
    public partial class App : Application
    {
        protected override void OnExit(ExitEventArgs e)
        {
            base.OnExit(e);
            // Collect unreachable WebView2 wrappers while UI thread still exists (Runtime 158 0xC0000409 guard).
            GC.Collect();
        }
    }
}
