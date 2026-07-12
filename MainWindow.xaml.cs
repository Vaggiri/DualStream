using NAudio.CoreAudioApi;
using System.Windows;

namespace DualStream
{
    public partial class MainWindow : Window
    {
        private readonly AudioEngine _engine;

        public MainWindow()
        {
            InitializeComponent();
            _engine = new AudioEngine();
            this.Loaded += MainWindow_Loaded;
            this.Closed += MainWindow_Closed;
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            LoadDevices();
        }

        private void LoadDevices()
        {
            var devices = AudioEngine.GetOutputDevices();
            Device1ComboBox.ItemsSource = devices;
            Device2ComboBox.ItemsSource = devices;

            if (devices.Count > 0) Device1ComboBox.SelectedIndex = 0;
            if (devices.Count > 1) Device2ComboBox.SelectedIndex = 1;
        }

        private void StartButton_Click(object sender, RoutedEventArgs e)
        {
            if (Device1ComboBox.SelectedItem is MMDevice dev1 &&
                Device2ComboBox.SelectedItem is MMDevice dev2)
            {
                try
                {
                    _engine.Start(dev1, dev2, (int)Delay1Slider.Value, (int)Delay2Slider.Value);
                    StartButton.IsEnabled = false;
                    StopButton.IsEnabled = true;
                    Device1ComboBox.IsEnabled = false;
                    Device2ComboBox.IsEnabled = false;
                }
                catch (System.Exception ex)
                {
                    MessageBox.Show($"Failed to start routing: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    StopButton_Click(sender, e);
                }
            }
        }

        private void StopButton_Click(object sender, RoutedEventArgs e)
        {
            _engine.Stop();
            StartButton.IsEnabled = true;
            StopButton.IsEnabled = false;
            Device1ComboBox.IsEnabled = true;
            Device2ComboBox.IsEnabled = true;
        }

        private void Delay1Slider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (Delay1Text != null)
                Delay1Text.Text = e.NewValue.ToString("0");
            
            _engine?.UpdateDelay1((int)e.NewValue);
        }

        private void Delay2Slider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (Delay2Text != null)
                Delay2Text.Text = e.NewValue.ToString("0");

            _engine?.UpdateDelay2((int)e.NewValue);
        }

        private void MainWindow_Closed(object? sender, System.EventArgs e)
        {
            _engine.Dispose();
        }
    }
}
