using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using MsBox.Avalonia.Enums;
using SoundFlow.Abstracts.Devices;
using SoundFlow.Backends.MiniAudio;
using SoundFlow.Components;
using SoundFlow.Enums;
using SoundFlow.Providers;
using SoundFlow.Structs;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using MsBox.Avalonia;

namespace PizzaOven.UI
{
    public partial class PLUSSoundWindow : Window
    {
        private string outputMain;
        private string outputLoop;
        private string? soundPath;
        private double[] waveformPeaks = Array.Empty<double>();
        private bool waveformLoaded;

        private double soundLength;

        private bool draggingStart;
        private bool draggingEnd;
        private bool draggingLoop;

        private double dragOffset;

        public List<string> filesToDelete = new List<string>();

        public PLUSSoundWindow()
        {
            InitializeComponent();

            LoopStartHandle.PointerPressed += LoopStartHandle_PointerPressed;
            LoopEndHandle.PointerPressed += LoopEndHandle_PointerPressed;
            LoopArea.PointerPressed += LoopArea_PointerPressed;

            WaveformCanvas.PointerMoved += WaveformCanvas_PointerMoved;
            WaveformCanvas.PointerReleased += WaveformCanvas_PointerReleased;
            WaveformCanvas.PointerCaptureLost += WaveformCanvas_PointerCaptureLost;
            WaveformCanvas.SizeChanged += WaveformCanvas_SizeChanged;

            Closed += PLUSSoundWindow_Closed;
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private async void ConfirmButton_Click(object? sender, RoutedEventArgs e)
        {
            if (!TryParseTime(LoopStartText.Text ?? "", out double loopStart) || !TryParseTime(LoopEndText.Text ?? "", out double loopEnd) || loopStart < 0 || loopEnd <= loopStart || loopEnd > soundLength)
            {
                var invalidRegionBox = MessageBoxManager.GetMessageBoxStandard("Invalid Loop Region", "Choose a loop end time that is after the start and within the audio duration.", ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Warning);
                await invalidRegionBox.ShowWindowDialogAsync(this);
                return;
            }

            ConfirmButton.IsEnabled = false;
            try
            {
                await Task.Run(() => CreateOutputFiles(loopStart, loopEnd));
                Close();
            }
            catch (Exception ex)
            {
                Global.logger.WriteLine($"Couldn't save audio files ({ex.Message})", LoggerType.Error);
                var errorBox = MessageBoxManager.GetMessageBoxStandard( "Couldn't Save Audio", ex.Message, ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error);
                await errorBox.ShowWindowDialogAsync(this);
            }
            finally
            {
                ConfirmButton.IsEnabled = true;
            }
        }

        private void CreateOutputFiles(double loopStart, double loopEnd)
        {
            if (soundPath is null)
            {
                throw new InvalidOperationException("No source audio has been loaded.");
            }

            string mainPath = Path.GetFullPath(outputMain);
            string loopPath = Path.GetFullPath(outputLoop);
            if (string.Equals(mainPath, loopPath, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            {
                throw new InvalidOperationException("The main and loop output paths must be different.");
            }

            string mainDirectory = Path.GetDirectoryName(mainPath) ?? throw new InvalidOperationException("The main output path has no parent directory.");
            string loopDirectory = Path.GetDirectoryName(loopPath) ?? throw new InvalidOperationException("The loop output path has no parent directory.");
            Directory.CreateDirectory(mainDirectory);
            Directory.CreateDirectory(loopDirectory);

            string stagedMain = Path.Combine(mainDirectory, $"{Path.GetFileNameWithoutExtension(mainPath)}.{Guid.NewGuid():N}.tmp.mp3");
            string stagedLoop = Path.Combine(loopDirectory, $"{Path.GetFileNameWithoutExtension(loopPath)}.{Guid.NewGuid():N}.tmp.mp3");
            try
            {
                CreateTrimmedMp3(soundPath, stagedMain, 0, loopEnd);
                CreateTrimmedMp3(soundPath, stagedLoop, loopStart, loopEnd - loopStart);

                File.Move(stagedMain, mainPath, true);
                File.Move(stagedLoop, loopPath, true);
            }
            finally
            {
                DeleteTemporaryOutput(stagedMain);
                DeleteTemporaryOutput(stagedLoop);
            }
        }

        private static void CreateTrimmedMp3(string inputPath, string outputPath, double start, double duration)
        {
            using var process = new Process();
            process.StartInfo = new ProcessStartInfo
            {
                FileName = GetFfmpegPath(),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            process.StartInfo.ArgumentList.Add("-y");
            process.StartInfo.ArgumentList.Add("-v");
            process.StartInfo.ArgumentList.Add("error");
            process.StartInfo.ArgumentList.Add("-i");
            process.StartInfo.ArgumentList.Add(inputPath);
            process.StartInfo.ArgumentList.Add("-map");
            process.StartInfo.ArgumentList.Add("0:a:0");
            process.StartInfo.ArgumentList.Add("-vn");
            process.StartInfo.ArgumentList.Add("-ss");
            process.StartInfo.ArgumentList.Add(start.ToString("0.########", CultureInfo.InvariantCulture));
            process.StartInfo.ArgumentList.Add("-t");
            process.StartInfo.ArgumentList.Add(duration.ToString("0.########", CultureInfo.InvariantCulture));
            process.StartInfo.ArgumentList.Add("-codec:a");
            process.StartInfo.ArgumentList.Add("libmp3lame");
            process.StartInfo.ArgumentList.Add("-b:a");
            process.StartInfo.ArgumentList.Add("192k");
            process.StartInfo.ArgumentList.Add("-f");
            process.StartInfo.ArgumentList.Add("mp3");
            process.StartInfo.ArgumentList.Add(outputPath);

            process.Start();
            string error = process.StandardError.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException($"FFmpeg failed to create {Path.GetFileName(outputPath)} (exit code {process.ExitCode}):\n{error}");
            }

            if (!File.Exists(outputPath) || new FileInfo(outputPath).Length == 0)
            {
                throw new InvalidOperationException($"FFmpeg did not create a valid output file: {outputPath}");
            }
        }

        private static void DeleteTemporaryOutput(string path)
        {
            if (!File.Exists(path))
            {
                return;
            }

            try
            {
                File.Delete(path);
            }
            catch (Exception ex)
            {
                Global.logger.WriteLine($"Couldn't remove temporary audio file '{path}' ({ex.Message})", LoggerType.Warning);
            }
        }

        private void PLUSSoundWindow_Closed(object? sender, EventArgs e)
        {
            foreach (var f in filesToDelete)
            {
                try { if (File.Exists(f)) File.Delete(f); } catch { }
            }
        }

        public static string ConvertToMp3(string inputPath, string outputPath)
        {
            if (Path.GetExtension(inputPath).Equals(".mp3", StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(inputPath, outputPath, true);
                return outputPath;
            }

            using var process = new Process();

            process.StartInfo = new ProcessStartInfo
            {
                FileName = GetFfmpegPath(),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };

            process.StartInfo.ArgumentList.Add("-y");
            process.StartInfo.ArgumentList.Add("-i");
            process.StartInfo.ArgumentList.Add(inputPath);
            process.StartInfo.ArgumentList.Add("-codec:a");
            process.StartInfo.ArgumentList.Add("libmp3lame");
            process.StartInfo.ArgumentList.Add("-b:a");
            process.StartInfo.ArgumentList.Add("192k");
            process.StartInfo.ArgumentList.Add(outputPath);

            process.Start();

            string error = process.StandardError.ReadToEnd();
            process.WaitForExit();

            if (process.ExitCode != 0)
            {
                throw new Exception($"FFmpeg failed with exit code {process.ExitCode}:\n{error}");
            }

            return outputPath;
        }

        private static string GetFfmpegPath()
        {
            string ffmpegFileName = OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg-linux";
            string ffmpegPath = Path.Combine(Global.appLocation, "Dependencies", "AcoustIDFFmpeg", ffmpegFileName);
            if (!File.Exists(ffmpegPath))
            {
                throw new FileNotFoundException($"FFmpeg executable was not found: {ffmpegPath}", ffmpegPath);
            }

            if (OperatingSystem.IsLinux())
            {
                var permissions = File.GetUnixFileMode(ffmpegPath);
                if ((permissions & UnixFileMode.UserExecute) == 0)
                {
                    File.SetUnixFileMode(ffmpegPath, permissions | UnixFileMode.UserExecute);
                }
            }

            return ffmpegPath;
        }

        public void Init(string soundPath, string outputMain, string outputLoop, double width, double height)
        {
            this.soundPath = soundPath;
            this.outputMain = outputMain;
            this.outputLoop = outputLoop;

            Width = width;
            Height = height;

            LoadWaveform();

            LoopStartText.Text = "00.00.00";
            LoopEndText.Text = FormatTime(soundLength);

            Opened += (sender, e) =>
            {
                RenderWaveform();
                UpdateLoopVisuals();
            };
        }

        public void SetLoopRegion(double start, double end)
        {
            start = Math.Clamp(start, 0, soundLength);
            end = Math.Clamp(end, start, soundLength);

            LoopStartText.Text = FormatTime(start);
            LoopEndText.Text = FormatTime(end);

            UpdateLoopVisuals();
        }

        private void LoadWaveform()
        {
            if (waveformLoaded || soundPath is null)
            {
                return;
            }

            string waveformFile = Path.Combine(Path.GetTempPath(), $"PizzaOven-waveform-{Guid.NewGuid():N}.wav");
            try
            {
                using var process = new Process();
                process.StartInfo = new ProcessStartInfo
                {
                    FileName = GetFfmpegPath(),
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardError = true
                };
                process.StartInfo.ArgumentList.Add("-y");
                process.StartInfo.ArgumentList.Add("-v");
                process.StartInfo.ArgumentList.Add("error");
                process.StartInfo.ArgumentList.Add("-i");
                process.StartInfo.ArgumentList.Add(soundPath);
                process.StartInfo.ArgumentList.Add("-map");
                process.StartInfo.ArgumentList.Add("0:a:0");
                process.StartInfo.ArgumentList.Add("-acodec");
                process.StartInfo.ArgumentList.Add("pcm_s16le");
                process.StartInfo.ArgumentList.Add("-ac");
                process.StartInfo.ArgumentList.Add("1");
                process.StartInfo.ArgumentList.Add("-ar");
                process.StartInfo.ArgumentList.Add("8000");
                process.StartInfo.ArgumentList.Add("-f");
                process.StartInfo.ArgumentList.Add("wav");
                process.StartInfo.ArgumentList.Add(waveformFile);

                process.Start();
                string error = process.StandardError.ReadToEnd();
                process.WaitForExit();
                if (process.ExitCode != 0)
                {
                    throw new InvalidOperationException($"FFmpeg failed to decode the waveform (exit code {process.ExitCode}):\n{error}");
                }

                (waveformPeaks, soundLength) = ReadWaveform(waveformFile);
                waveformLoaded = true;
            }
            catch (Exception ex)
            {
                Global.logger.WriteLine($"Couldn't load audio waveform ({ex.Message})", LoggerType.Error);
            }
            finally
            {
                if (File.Exists(waveformFile))
                {
                    try
                    {
                        File.Delete(waveformFile);
                    }
                    catch (Exception ex)
                    {
                        Global.logger.WriteLine($"Couldn't remove temporary waveform file ({ex.Message})", LoggerType.Warning);
                    }
                }
            }
        }

        private static (double[] Peaks, double Duration) ReadWaveform(string waveformFile)
        {
            using var stream = File.OpenRead(waveformFile);
            using var reader = new BinaryReader(stream, Encoding.ASCII);
            if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "RIFF")
            {
                throw new InvalidDataException("FFmpeg produced an invalid WAV file.");
            }

            reader.ReadUInt32();
            if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "WAVE")
            {
                throw new InvalidDataException("FFmpeg produced an invalid WAV file.");
            }

            ushort audioFormat = 0;
            ushort channels = 0;
            ushort bitsPerSample = 0;
            int sampleRate = 0;
            long dataStart = -1;
            uint dataLength = 0;

            while (stream.Position + 8 <= stream.Length)
            {
                string chunkName = Encoding.ASCII.GetString(reader.ReadBytes(4));
                uint chunkLength = reader.ReadUInt32();
                long chunkStart = stream.Position;
                long chunkEnd = chunkStart + chunkLength;
                if (chunkEnd > stream.Length)
                {
                    throw new InvalidDataException("FFmpeg produced a truncated WAV file.");
                }

                if (chunkName == "fmt ")
                {
                    if (chunkLength < 16)
                    {
                        throw new InvalidDataException("FFmpeg produced an invalid WAV format chunk.");
                    }

                    audioFormat = reader.ReadUInt16();
                    channels = reader.ReadUInt16();
                    sampleRate = checked((int)reader.ReadUInt32());
                    reader.ReadUInt32();
                    reader.ReadUInt16();
                    bitsPerSample = reader.ReadUInt16();
                }
                else if (chunkName == "data")
                {
                    dataStart = chunkStart;
                    dataLength = chunkLength;
                    break;
                }

                stream.Position = chunkEnd + (chunkLength & 1);
            }

            if (audioFormat != 1 || channels != 1 || bitsPerSample != 16 || sampleRate <= 0)
            {
                throw new InvalidDataException("FFmpeg produced a WAV file with an unsupported audio format.");
            }

            if (dataStart < 0 || dataLength == 0 || (dataLength & 1) != 0)
            {
                throw new InvalidDataException("FFmpeg produced a WAV file with no complete audio samples.");
            }

            const int peakWindowMilliseconds = 10;
            int samplesPerPeak = Math.Max(1, sampleRate * peakWindowMilliseconds / 1000);
            long totalSamples = dataLength / 2;
            var peaks = new List<double>((int)Math.Min(int.MaxValue, (totalSamples + samplesPerPeak - 1) / samplesPerPeak));
            stream.Position = dataStart;
            long samplesRead = 0;
            int samplesInPeak = 0;
            double peak = 0;
            while (samplesRead < totalSamples)
            {
                peak = Math.Max(peak, Math.Abs(reader.ReadInt16() / 32768.0));
                samplesRead++;
                samplesInPeak++;

                if (samplesInPeak == samplesPerPeak)
                {
                    peaks.Add(peak);
                    peak = 0;
                    samplesInPeak = 0;
                }
            }

            if (samplesInPeak > 0)
            {
                peaks.Add(peak);
            }

            return (peaks.ToArray(), totalSamples / (double)sampleRate);
        }

        private void RenderWaveform()
        {
            double width = WaveformCanvas.Bounds.Width;
            double height = WaveformCanvas.Bounds.Height;
            if (!waveformLoaded || waveformPeaks.Length == 0 || width <= 0 || height <= 0)
            {
                return;
            }

            int sampleCount = Math.Max(1, (int)Math.Ceiling(width));
            var points = new AvaloniaList<Point>();
            var renderPeaks = new double[sampleCount];
            double centre = height / 2;
            double waveformHeight = centre * 0.9;

            for (int x = 0; x < sampleCount; x++)
            {
                int firstPeak = (int)((long)x * waveformPeaks.Length / sampleCount);
                int endPeak = Math.Max(firstPeak + 1, (int)((long)(x + 1) * waveformPeaks.Length / sampleCount));
                double amplitude = 0;
                for (int i = firstPeak; i < Math.Min(endPeak, waveformPeaks.Length); i++)
                {
                    amplitude = Math.Max(amplitude, waveformPeaks[i]);
                }

                renderPeaks[x] = Math.Max(amplitude, 0.015) * waveformHeight;
                points.Add(new Point(x, centre - renderPeaks[x]));
            }

            for (int x = sampleCount - 1; x >= 0; x--)
            {
                points.Add(new Point(x, centre + renderPeaks[x]));
            }

            Waveform.Points = points;
        }

        private void WaveformCanvas_SizeChanged(object? sender, SizeChangedEventArgs e)
        {
            RenderWaveform();
            UpdateLoopVisuals();
        }

        private void UpdateLoopVisuals()
        {
            double width = WaveformCanvas.Bounds.Width;
            double height = WaveformCanvas.Bounds.Height;

            if (width <= 0 || height <= 0 || soundLength <= 0)
            {
                return;
            }

            double start = Math.Clamp(ParseTime(LoopStartText.Text ?? ""), 0, soundLength);
            double end = Math.Clamp(ParseTime(LoopEndText.Text ?? ""), 0, soundLength);

            if (end < start) 
                end = start;

            double startX = (start / soundLength) * width;
            double endX = (end / soundLength) * width;

            LoopArea.Height = height;
            LoopStartHandle.Height = height;
            LoopEndHandle.Height = height;
            Canvas.SetTop(LoopArea, 0);
            Canvas.SetTop(LoopStartHandle, 0);
            Canvas.SetTop(LoopEndHandle, 0);
            Canvas.SetLeft(LoopStartHandle, startX - LoopStartHandle.Width / 2);
            Canvas.SetLeft(LoopEndHandle, endX - LoopEndHandle.Width / 2);

            double areaLeft = Math.Max(0, startX);
            double areaWidth = Math.Max(1, endX - startX);

            Canvas.SetLeft(LoopArea, areaLeft);
            LoopArea.Width = areaWidth;

            LoopStartText.Text = FormatTime(start);
            LoopEndText.Text = FormatTime(end);
        }

        private void LoopStartHandle_PointerPressed(object? sender, PointerPressedEventArgs e)
        {
            e.Pointer.Capture(WaveformCanvas);
            draggingStart = true;
            draggingEnd = false;
            draggingLoop = false;

            var pos = e.GetPosition(WaveformCanvas);
            double width = WaveformCanvas.Bounds.Width;

            double start = ParseTime(LoopStartText.Text ?? "");
            double startX = (start / Math.Max(1, soundLength)) * width;
            dragOffset = pos.X - startX;
        }

        private void LoopEndHandle_PointerPressed(object? sender, PointerPressedEventArgs e)
        {
            e.Pointer.Capture(WaveformCanvas);
            draggingStart = false;
            draggingEnd = true;
            draggingLoop = false;

            var pos = e.GetPosition(WaveformCanvas);
            double width = WaveformCanvas.Bounds.Width;

            double end = ParseTime(LoopEndText.Text ?? "");
            double endX = (end / Math.Max(1, soundLength)) * width;
            dragOffset = pos.X - endX;
        }

        private void LoopArea_PointerPressed(object? sender, PointerPressedEventArgs e)
        {
            e.Pointer.Capture(WaveformCanvas);
            draggingStart = false;
            draggingEnd = false;
            draggingLoop = true;

            var pos = e.GetPosition(WaveformCanvas);
            double width = WaveformCanvas.Bounds.Width;

            double start = ParseTime(LoopStartText.Text ?? "");
            double startX = (start / Math.Max(1, soundLength)) * width;
            dragOffset = pos.X - startX;
        }

        private void WaveformCanvas_PointerMoved(object? sender, PointerEventArgs e)
        {
            if (e.Pointer.Captured != WaveformCanvas || !(draggingStart || draggingEnd || draggingLoop))
                return;

            var pos = e.GetPosition(WaveformCanvas);
            double width = Math.Max(1, WaveformCanvas.Bounds.Width);

            if (draggingStart)
            {
                double newX = pos.X - dragOffset;
                double newNorm = Math.Clamp(newX / width, 0.0, 1.0);
                double newStart = newNorm * soundLength;

                double end = ParseTime(LoopEndText.Text ?? "");
                if (newStart > end) newStart = end;

                LoopStartText.Text = FormatTime(newStart);
                UpdateLoopVisuals();
            }
            else if (draggingEnd)
            {
                double newX = pos.X - dragOffset;
                double newNorm = Math.Clamp(newX / width, 0.0, 1.0);
                double newEnd = newNorm * soundLength;

                double start = ParseTime(LoopStartText.Text ?? "");
                if (newEnd < start) newEnd = start;

                LoopEndText.Text = FormatTime(newEnd);
                UpdateLoopVisuals();
            }
            else if (draggingLoop)
            {
                double start = ParseTime(LoopStartText.Text ?? "");
                double end = ParseTime(LoopEndText.Text ?? "");
                double regionWidth = end - start;
                if (regionWidth <= 0) regionWidth = 0.001;

                double newStartNorm = Math.Clamp((pos.X - dragOffset) / width, 0.0, 1.0);
                double newStart = newStartNorm * soundLength;
                double newEnd = newStart + regionWidth;

                if (newEnd > soundLength)
                {
                    newEnd = soundLength;
                    newStart = newEnd - regionWidth;
                    if (newStart < 0) newStart = 0;
                }

                LoopStartText.Text = FormatTime(newStart);
                LoopEndText.Text = FormatTime(newEnd);
                UpdateLoopVisuals();
            }
        }

        private void WaveformCanvas_PointerReleased(object? sender, PointerReleasedEventArgs e)
        {
            if (e.Pointer.Captured == WaveformCanvas)
            {
                e.Pointer.Capture(null);
            }

            draggingStart = draggingEnd = draggingLoop = false;
        }

        private void WaveformCanvas_PointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
        {
            draggingStart = draggingEnd = draggingLoop = false;
        }

        private double ParseTime(string text)
        {
            return TryParseTime(text, out double seconds)
                ? Math.Clamp(seconds, 0, soundLength)
                : 0;
        }

        private static bool TryParseTime(string text, out double seconds)
        {
            seconds = 0;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            string[] parts = text.Split('.');
            if (parts.Length == 3 &&
                int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int minutes) &&
                int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int wholeSeconds) &&
                int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int hundredths))
            {
                if (wholeSeconds >= 60 || hundredths >= 100)
                {
                    return false;
                }

                seconds = minutes * 60.0 + wholeSeconds + hundredths / 100.0;
                return true;
            }

            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out seconds) &&
                double.IsFinite(seconds);
        }

        private string FormatTime(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0)
                seconds = 0;

            var ts = TimeSpan.FromSeconds(seconds);
            int mm = ts.Minutes + ts.Hours * 60; 
            int ss = ts.Seconds;
            int hundredths = ts.Milliseconds / 10;

            return $"{mm:00}.{ss:00}.{hundredths:00}";
        }
    }
}