using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using MmsKlijent.Models;
using MmsKlijent.Services;
using MmsShared;

namespace MmsKlijent
{
    public partial class MainWindow
    {
        private string _currentSessionId = string.Empty;
        private string _loadedFilePath = string.Empty;
        private readonly List<FilterOperation> _batchOperations = new List<FilterOperation>();

        private Point _startPoint;
        private Point _origin;
        private bool _isDragging;

        public MainWindow()
        {
            InitializeComponent();
            UpdateParameterHint();
            ClientLogger.Configure(TxtServerUrl.Text.Trim());
            LogToUi("Application started successfully.");
        }

        private void CmbFilters_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateParameterHint();
        }

        private void UpdateParameterHint()
        {
            if (LblParameter == null || TxtParamHint == null || TxtParameter == null) return;

            string filter = (CmbFilters.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? string.Empty;

            switch (filter)
            {
                case "Contrast":
                    LblParameter.Text = "Jačina kontrasta:";
                    TxtParamHint.Text = "Opseg [-100, 100]. Negativno = manji kontrast.";
                    TxtParameter.IsEnabled = true;
                    TxtParameter.Text = "50";
                    break;
                case "Flip hor/vert":
                    LblParameter.Text = "Smer preokretanja:";
                    TxtParamHint.Text = "0 = Horizontalno, 1 = Vertikalno.";
                    TxtParameter.IsEnabled = true;
                    TxtParameter.Text = "0";
                    break;
                case "Water":
                    LblParameter.Text = "Jačina talasa:";
                    TxtParamHint.Text = "Amplituda talasa (npr. 10). Veće = jači efekat.";
                    TxtParameter.IsEnabled = true;
                    TxtParameter.Text = "10";
                    break;
                case "Kuwahara":
                    LblParameter.Text = "Veličina kernela:";
                    TxtParamHint.Text = "Neparan broj (npr. 5). Veće = jače zaglađivanje.";
                    TxtParameter.IsEnabled = true;
                    TxtParameter.Text = "5";
                    break;
                default:
                    LblParameter.Text = "Parametar:";
                    TxtParamHint.Text = "Ovaj filter ne koristi parametar.";
                    TxtParameter.IsEnabled = false;
                    TxtParameter.Text = "0";
                    break;
            }
        }

        private ServerClient GetApiClient()
        {
            ClientLogger.Configure(TxtServerUrl.Text.Trim());
            return new ServerClient(TxtServerUrl.Text.Trim());
        }

        private void LogToUi(string message)
        {
            string time = DateTime.Now.ToString("HH:mm:ss");
            TxtLogs.AppendText($"[{time}] {message}\n");
            TxtLogs.ScrollToEnd();
            string user = TxtUsername.Text.Trim();
            ClientLogger.LogInfo(user, "UI", message);
        }


        private async void BtnLoadUpload_Click(object sender, RoutedEventArgs e)
        {
            string username = TxtUsername.Text.Trim();
            if (string.IsNullOrEmpty(username))
            {
                MessageBox.Show("Unesite korisničko ime pre upload-a slike!", "Upozorenje", MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            var openFileDialog = new OpenFileDialog
            {
                Filter = "Podržane slike|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.msi"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                _loadedFilePath = openFileDialog.FileName;
                try
                {
                    LogToUi($"Započet upload fajla: {Path.GetFileName(_loadedFilePath)} (User: {username})");
                    var client = GetApiClient();
                    _currentSessionId = await client.UploadImageAsync(_loadedFilePath, username);
                    TxtSession.Text = $"Session ID: {_currentSessionId}";
                    LogToUi($"Upload završen. Session ID: {_currentSessionId}");

                    await RefreshPreviewAsync();

                    if (MainImage.Source != null)
                    {
                        OriginalImage.Source = MainImage.Source;
                    }
                }
                catch (Exception ex)
                {
                    LogToUi($"Upload Error: {ex.Message}");
                    MessageBox.Show("Greška pri učitavanju/uploadu: " + ex.Message, "Greška", MessageBoxButton.OK,
                        MessageBoxImage.Error);
                }
            }
        }

        private void BtnAddFilter_Click(object sender, RoutedEventArgs e)
        {
            var selectedFilter = (CmbFilters.SelectedItem as ComboBoxItem)?.Content.ToString();
            if (string.IsNullOrEmpty(selectedFilter)) return;

            if (!float.TryParse(TxtParameter.Text, out float param)) param = 0;

            var op = new FilterOperation { FilterName = selectedFilter, Parameter = param };
            _batchOperations.Add(op);
            LstOperations.Items.Add($"{selectedFilter} (Param: {param:F0})");
        }

        private void BtnClearBatch_Click(object sender, RoutedEventArgs e)
        {
            _batchOperations.Clear();
            LstOperations.Items.Clear();
        }

        private async void BtnProcess_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_currentSessionId))
            {
                MessageBox.Show("Prvo učitajte sliku!", "Upozorenje", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (string.IsNullOrEmpty(TxtUsername.Text.Trim()))
            {
                MessageBox.Show("Unesite korisničko ime za praćenje sesije!", "Upozorenje", MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            var request = new BatchProcessRequest { Username = TxtUsername.Text.Trim() };


            if (ChkBatchMode.IsChecked == true)
            {
                if (!_batchOperations.Any())
                {
                    MessageBox.Show("Dodajte barem jedan filter u batch listu kada je Batch Mode uključen.",
                        "Upozorenje", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                request.Operations = new List<FilterOperation>(_batchOperations);
            }
            else
            {
                var selectedFilter = (CmbFilters.SelectedItem as ComboBoxItem)?.Content.ToString();
                if (string.IsNullOrEmpty(selectedFilter)) return;

                if (!float.TryParse(TxtParameter.Text, out float param)) param = 0;
                request.Operations.Add(new FilterOperation { FilterName = selectedFilter, Parameter = param });
            }

            if (!request.Operations.Any()) return;

            try
            {
                LogToUi($"Slanje zahteva za obradu ({request.Operations.Count} operacija).");
                var watch = System.Diagnostics.Stopwatch.StartNew();

                var client = GetApiClient();
                await client.ProcessImageAsync(_currentSessionId, request);

                watch.Stop();
                string filterNames = string.Join(", ", request.Operations.Select(o => o.FilterName));
                LogToUi($"Obrada uspešna: {filterNames} za {watch.ElapsedMilliseconds} ms");

                if (ChkBatchMode.IsChecked == true) BtnClearBatch_Click(null, null);
                await RefreshPreviewAsync();
            }
            catch (Exception ex)
            {
                LogToUi($"Process Error: {ex.Message}");
                MessageBox.Show("Greška pri obradi: " + ex.Message, "Greška", MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void ChkBatchMode_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if (PanelBatchControls != null)
            {
                PanelBatchControls.Visibility =
                    ChkBatchMode.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private async void BtnUndo_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_currentSessionId)) return;
            try
            {
                var client = GetApiClient();
                await client.UndoAsync(_currentSessionId, TxtUsername.Text.Trim());
                LogToUi("Undo uspešan.");
                await RefreshPreviewAsync();
            }
            catch (HttpRequestException httpEx) when (httpEx.Message.Contains("400"))
            {
                MessageBox.Show("Nema više stanja za Undo.", "Undo", MessageBoxButton.OK, MessageBoxImage.Information);
                LogToUi("Undo: Nema više stanja.");
            }
            catch (Exception ex)
            {
                LogToUi($"Undo Error: {ex.Message}");
            }
        }

        private async void BtnRedo_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_currentSessionId)) return;
            try
            {
                var client = GetApiClient();
                await client.RedoAsync(_currentSessionId, TxtUsername.Text.Trim());
                LogToUi("Redo uspešan.");
                await RefreshPreviewAsync();
            }
            catch (HttpRequestException httpEx) when (httpEx.Message.Contains("400"))
            {
                MessageBox.Show("Nema više stanja za Redo.", "Redo", MessageBoxButton.OK, MessageBoxImage.Information);
                LogToUi("Redo: Nema više stanja.");
            }
            catch (Exception ex)
            {
                LogToUi($"Redo Error: {ex.Message}");
            }
        }

        private async void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_currentSessionId)) return;

            var saveFileDialog = new SaveFileDialog
            {
                Filter =
                    "MMS Image (*.msi)|*.msi|PNG Image (*.png)|*.png|JPEG Image (*.jpg)|*.jpg|Bitmap Image (*.bmp)|*.bmp|GIF Image (*.gif)|*.gif"
            };
            if (saveFileDialog.ShowDialog() == true)
            {
                try
                {
                    int compression = 0;
                    if (saveFileDialog.FilterIndex == 1)
                    {
                        // 0 = None, 1 = Huffman (2), 2 = MPEG-2 (4)
                        compression = CmbCompression.SelectedIndex switch
                        {
                            1 => 2,
                            2 => 4,
                            _ => 0
                        };
                    }

                    // 0 = Color (3 kanala), 1 = Grayscale (1 kanal)
                    int channels = CmbChannels.SelectedIndex == 1 ? 1 : 3;

                    var client = GetApiClient();
                    await using var stream = await client.DownloadImageAsync(_currentSessionId, compression, channels,
                        TxtUsername.Text.Trim());
                    string ext = Path.GetExtension(saveFileDialog.FileName).ToLower();

                    if (ext == ".msi")
                    {
                        stream.Position = 0;
                        using var ms = new MemoryStream();
                        await stream.CopyToAsync(ms);
                        byte[] finalBytes = ms.ToArray();
                        await File.WriteAllBytesAsync(saveFileDialog.FileName, finalBytes);
                    }
                    else
                    {
                        stream.Position = 0;
                        var msiImage = MsiImage.LoadFromStream(stream);
                        var rawRgb = ImageConverterHelper.GetRgbFromMsi(msiImage);
                        var wpfBitmap = CreateBitmapSourceFromRgb(rawRgb, (int)msiImage.Header.Width,
                            (int)msiImage.Header.Height);

                        BitmapEncoder encoder = ext switch
                        {
                            ".png" => new PngBitmapEncoder(),
                            ".jpg" => new JpegBitmapEncoder(),
                            ".bmp" => new BmpBitmapEncoder(),
                            ".gif" => new GifBitmapEncoder(),
                            _ => new PngBitmapEncoder()
                        };
                        encoder.Frames.Add(BitmapFrame.Create(wpfBitmap));
                        await using var fs = File.Create(saveFileDialog.FileName);
                        encoder.Save(fs);
                    }

                    LogToUi($"Uspešno preuzeto: {Path.GetFileName(saveFileDialog.FileName)}");
                }
                catch (Exception ex)
                {
                    LogToUi($"Export Error: {ex.Message}");
                }
            }
        }


        private async Task RefreshPreviewAsync()
        {
            if (string.IsNullOrEmpty(_currentSessionId)) return;
            try
            {
                var client = GetApiClient();
                await using var stream =
                    await client.DownloadImageAsync(_currentSessionId, 0, 3, TxtUsername.Text.Trim());
                var msiImage = MsiImage.LoadFromStream(stream);
                var rawRgb = ImageConverterHelper.GetRgbFromMsi(msiImage);
                MainImage.Source =
                    CreateBitmapSourceFromRgb(rawRgb, (int)msiImage.Header.Width, (int)msiImage.Header.Height);
            }
            catch (Exception ex)
            {
                LogToUi($"Preview Error: {ex.Message}");
            }
        }

        private BitmapSource CreateBitmapSourceFromRgb(byte[] rgbPixels, int width, int height)
        {
            int stride = width * 3;
            return BitmapSource.Create(width, height, 96, 96, System.Windows.Media.PixelFormats.Rgb24, null, rgbPixels,
                stride);
        }

        private void ChkCompare_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if (RowOriginal == null || RowProcessed == null || BorderOriginal == null) return;

            if (ChkCompare.IsChecked == true)
            {
                RowOriginal.Height = new GridLength(1, GridUnitType.Star);
                RowProcessed.Height = new GridLength(1, GridUnitType.Star);
                BorderOriginal.Visibility = Visibility.Visible;
            }
            else
            {
                RowOriginal.Height = new GridLength(0);
                RowProcessed.Height = new GridLength(1, GridUnitType.Star);
                BorderOriginal.Visibility = Visibility.Collapsed;
            }
        }

        private void ScrollOriginal_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            ZoomScrollViewer(OriginalScale, e);
        }

        private void ScrollProcessed_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            ZoomScrollViewer(ProcessedScale, e);
        }

        private void ZoomScrollViewer(System.Windows.Media.ScaleTransform scaleTransform, MouseWheelEventArgs e)
        {
            e.Handled = true;
            double zoom = e.Delta > 0 ? 0.1 : -0.1;
            if (!(e.Delta > 0) && (scaleTransform.ScaleX < 0.2 || scaleTransform.ScaleY < 0.2)) return;

            scaleTransform.ScaleX += zoom;
            scaleTransform.ScaleY += zoom;
        }

        private void ScrollOriginal_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            StartPan(ScrollOriginal, e);
        }

        private void ScrollProcessed_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            StartPan(ScrollProcessed, e);
        }

        private void StartPan(ScrollViewer scrollViewer, MouseButtonEventArgs e)
        {
            _startPoint = e.GetPosition(scrollViewer);
            _origin = new Point(scrollViewer.HorizontalOffset, scrollViewer.VerticalOffset);
            scrollViewer.CaptureMouse();
            _isDragging = true;
        }

        private void ScrollOriginal_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (_isDragging) PanScrollViewer(ScrollOriginal, e);
        }

        private void ScrollProcessed_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (_isDragging) PanScrollViewer(ScrollProcessed, e);
        }

        private void PanScrollViewer(ScrollViewer scrollViewer, MouseEventArgs e)
        {
            Point currentPoint = e.GetPosition(scrollViewer);
            Vector v = _startPoint - currentPoint;
            scrollViewer.ScrollToHorizontalOffset(_origin.X + v.X);
            scrollViewer.ScrollToVerticalOffset(_origin.Y + v.Y);
        }

        private void ScrollOriginal_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            ScrollOriginal.ReleaseMouseCapture();
            _isDragging = false;
        }

        private void ScrollProcessed_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            ScrollProcessed.ReleaseMouseCapture();
            _isDragging = false;
        }
    }

    public static class ImageConverterHelper
    {
        public static byte[] GetRgbFromMsi(MsiImage msiImage)
        {
            int width = (int)msiImage.Header.Width;
            int height = (int)msiImage.Header.Height;
            int totalPixels = width * height * 3;
            byte[] rgbPixels = new byte[totalPixels];

            if (msiImage.Header.Channels == 1)
            {
                int grayLen = width * height;
                byte[] gray = msiImage.Header.Compression == MsiCompression.Huffman
                    ? HuffmanCompression.Decompress(msiImage.PixelData, msiImage.MetaData, grayLen)
                    : msiImage.PixelData;

                for (int p = 0; p < gray.Length; p++)
                {
                    int i = p * 3;
                    rgbPixels[i] = rgbPixels[i + 1] = rgbPixels[i + 2] = gray[p];
                }

                return rgbPixels;
            }

            byte[] decompressedHsv = msiImage.Header.Compression switch
            {
                MsiCompression.Huffman => HuffmanCompression.Decompress(msiImage.PixelData, msiImage.MetaData,
                    totalPixels),
                MsiCompression.DownsamplingMpeg2 => Mpeg2DownsamplingCompression.Decompress(msiImage.PixelData, width,
                    height),
                _ => msiImage.PixelData
            };

            for (int i = 0; i < decompressedHsv.Length; i += 3)
            {
                ColorSpaceHelper.HsvToRgb(decompressedHsv[i], decompressedHsv[i + 1], decompressedHsv[i + 2],
                    out rgbPixels[i], out rgbPixels[i + 1], out rgbPixels[i + 2]);
            }

            return rgbPixels;
        }
    }
}