using System.Configuration;
using System.Data;
using System.Windows;
using System;

namespace DualStream;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    public App()
    {
        AppDomain.CurrentDomain.UnhandledException += (s, e) =>
        {
            var ex = (Exception)e.ExceptionObject;
            MessageBox.Show($"Fatal Error: {ex.Message}\n\nStackTrace:\n{ex.StackTrace}", "Fatal Error", MessageBoxButton.OK, MessageBoxImage.Error);
        };
    }

    private void Application_DispatcherUnhandledException(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show($"Application Error: {e.Exception.Message}\n\nStackTrace:\n{e.Exception.StackTrace}", "Application Error", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
