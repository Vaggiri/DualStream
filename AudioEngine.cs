using NAudio.CoreAudioApi;
using NAudio.Wave;
using System;
using System.Collections.Generic;
using System.Linq;

namespace DualStream
{
    public class AudioEngine : IDisposable
    {
        private WasapiLoopbackCapture? _capture;
        private WasapiOut? _out1;
        private WasapiOut? _out2;

        private BufferedWaveProvider? _buffer1;
        private BufferedWaveProvider? _buffer2;

        private IWaveProvider? _resampler1;
        private IWaveProvider? _resampler2;

        private DelayWaveProvider? _delay1;
        private DelayWaveProvider? _delay2;

        public bool IsRunning { get; private set; }

        public static List<MMDevice> GetOutputDevices()
        {
            using var enumerator = new MMDeviceEnumerator();
            return enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active).ToList();
        }

        public void Start(MMDevice device1, MMDevice device2, int delayMs1, int delayMs2)
        {
            if (IsRunning) Stop();

            // Setup loopback capture from default output
            _capture = new WasapiLoopbackCapture();
            var captureFormat = _capture.WaveFormat;

            // Setup buffers with 5 seconds duration
            _buffer1 = new BufferedWaveProvider(captureFormat)
            {
                BufferDuration = TimeSpan.FromSeconds(5),
                DiscardOnBufferOverflow = true
            };
            _buffer2 = new BufferedWaveProvider(captureFormat)
            {
                BufferDuration = TimeSpan.FromSeconds(5),
                DiscardOnBufferOverflow = true
            };

            // Setup delay providers
            _delay1 = new DelayWaveProvider(_buffer1) { DelayMilliseconds = delayMs1 };
            _delay2 = new DelayWaveProvider(_buffer2) { DelayMilliseconds = delayMs2 };

            // Setup resamplers if the target device format doesn't match capture format
            _resampler1 = SetupResamplerIfRequired(_delay1, device1);
            _resampler2 = SetupResamplerIfRequired(_delay2, device2);

            // Initialize WASAPI outputs in shared mode
            _out1 = new WasapiOut(device1, AudioClientShareMode.Shared, true, 50);
            _out2 = new WasapiOut(device2, AudioClientShareMode.Shared, true, 50);

            _out1.Init(_resampler1);
            _out2.Init(_resampler2);

            _capture.DataAvailable += OnDataAvailable;

            _out1.Play();
            _out2.Play();
            _capture.StartRecording();

            IsRunning = true;
        }

        private IWaveProvider SetupResamplerIfRequired(IWaveProvider provider, MMDevice device)
        {
            var deviceFormat = device.AudioClient.MixFormat;
            
            // Check if format matching is required
            if (provider.WaveFormat.SampleRate != deviceFormat.SampleRate || 
                provider.WaveFormat.Channels != deviceFormat.Channels ||
                provider.WaveFormat.BitsPerSample != deviceFormat.BitsPerSample)
            {
                // Create MediaFoundationResampler to convert to the output device's preferred format
                return new MediaFoundationResampler(provider, deviceFormat)
                {
                    ResamplerQuality = 60 // Highest quality
                };
            }
            return provider;
        }

        private void OnDataAvailable(object? sender, WaveInEventArgs e)
        {
            if (_buffer1 != null && _buffer2 != null)
            {
                // Clock Drift / Buffer Overflow Fail-safe:
                // If a BufferedWaveProvider gets more than 90% full, clear it to prevent crash.
                CheckAndClearBuffer(_buffer1);
                CheckAndClearBuffer(_buffer2);

                _buffer1.AddSamples(e.Buffer, 0, e.BytesRecorded);
                _buffer2.AddSamples(e.Buffer, 0, e.BytesRecorded);
            }
        }

        private void CheckAndClearBuffer(BufferedWaveProvider buffer)
        {
            // 90% of buffer duration
            double maxAllowedMilliseconds = buffer.BufferDuration.TotalMilliseconds * 0.9;
            if (buffer.BufferedDuration.TotalMilliseconds > maxAllowedMilliseconds)
            {
                buffer.ClearBuffer();
            }
        }

        public void UpdateDelay1(int delayMs)
        {
            if (_delay1 != null) _delay1.DelayMilliseconds = delayMs;
        }

        public void UpdateDelay2(int delayMs)
        {
            if (_delay2 != null) _delay2.DelayMilliseconds = delayMs;
        }

        public void Stop()
        {
            if (!IsRunning) return;

            _capture?.StopRecording();
            _capture?.Dispose();
            _capture = null;

            _out1?.Stop();
            _out1?.Dispose();
            _out1 = null;

            _out2?.Stop();
            _out2?.Dispose();
            _out2 = null;

            if (_resampler1 is IDisposable d1) d1.Dispose();
            if (_resampler2 is IDisposable d2) d2.Dispose();
            _resampler1 = null;
            _resampler2 = null;

            _buffer1 = null;
            _buffer2 = null;
            _delay1 = null;
            _delay2 = null;

            IsRunning = false;
        }

        public void Dispose()
        {
            Stop();
        }
    }

    public class DelayWaveProvider : IWaveProvider
    {
        private readonly BufferedWaveProvider _source;
        public int DelayMilliseconds { get; set; }
        private bool _isBuffering = true;

        public DelayWaveProvider(BufferedWaveProvider source)
        {
            _source = source;
        }

        public WaveFormat WaveFormat => _source.WaveFormat;

        public int Read(byte[] buffer, int offset, int count)
        {
            int baseJitterMs = 100;
            int targetBufferMs = DelayMilliseconds + baseJitterMs;

            if (_isBuffering)
            {
                if (_source.BufferedDuration.TotalMilliseconds < targetBufferMs)
                {
                    Array.Clear(buffer, offset, count);
                    return count;
                }
                else
                {
                    _isBuffering = false;
                }
            }

            if (_source.BufferedDuration.TotalMilliseconds > targetBufferMs + 100)
            {
                int bytesToDrop = (int)((_source.BufferedDuration.TotalMilliseconds - targetBufferMs) / 1000.0 * WaveFormat.AverageBytesPerSecond);
                bytesToDrop -= bytesToDrop % WaveFormat.BlockAlign;

                if (bytesToDrop > 0 && bytesToDrop <= _source.BufferedBytes)
                {
                    byte[] dropBuffer = new byte[bytesToDrop];
                    _source.Read(dropBuffer, 0, bytesToDrop);
                }
            }

            int read = _source.Read(buffer, offset, count);
            
            if (read < count)
            {
                // We underran, meaning the buffer emptied. Trigger re-buffering to restore sync.
                _isBuffering = true;
                Array.Clear(buffer, offset + read, count - read);
                read = count;
            }

            return read;
        }
    }
}
