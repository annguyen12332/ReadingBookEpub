using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Navigation;
using System.Reflection;
using Microsoft.Win32;
using EpubCore;
using System.Text.RegularExpressions;
using System.Runtime.Serialization.Json;
using System.ComponentModel;
using readingBook.Properties;

namespace readingBook
{
    public partial class MainWindow : Window
    {
        private EpubBook currentBook;
        private List<ChapterItem> availableChapters;
        private int currentChapterIndex = 0;
        private List<Bookmark> bookmarks = new List<Bookmark>();
        private bool isDarkMode = false;
        private string currentBookPath;
        private bool isLoadingBookmark = false; // Flag to prevent recursive bookmark loading

        public MainWindow()
        {
            InitializeComponent();
            InitializeWebBrowser();
            LoadBookmarks();
            LoadReadingProgress();
        }

        private void InitializeWebBrowser()
        {
            try
            {
                var webBrowserType = webBrowser.GetType();
                var field = webBrowserType.GetField("_axIWebBrowser2", BindingFlags.Instance | BindingFlags.NonPublic);
                if (field != null)
                {
                    var axWebBrowser = field.GetValue(webBrowser);
                    if (axWebBrowser != null)
                    {
                        axWebBrowser.GetType().InvokeMember("Silent", BindingFlags.SetProperty, null, axWebBrowser, new object[] { true });
                    }
                }
            }
            catch (Exception)
            {
                // Ignore if cannot set silent property
            }

            webBrowser.NavigateToString(GetWelcomeContent());
        }

        private string GetWelcomeContent()
        {
            var css = GetThemeCss();
            return $@"
                <html>
                    <head>{css}</head>
                    <body>
                        <h2>Wellcome to EPUB Reader</h2>
                        <p>Click 'Open File EPUB' to start.</p>
                    </body>
                </html>";
        }

        private async void BtnOpenFile_Click(object sender, RoutedEventArgs e)
        {
            var openFileDialog = new OpenFileDialog
            {
                Title = "Chọn file EPUB",
                Filter = "EPUB files (*.epub)|*.epub|All files (*.*)|*.*",
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
            };

            if (openFileDialog.ShowDialog() == true)
            {
                currentBookPath = openFileDialog.FileName;
                await LoadEpubFile(openFileDialog.FileName);
            }
        }

        private async Task LoadEpubFile(string filePath)
        {
            try
            {
                lblStatus.Text = "Đang tải sách...";
                btnOpenFile.IsEnabled = false;

                currentBook = await Task.Run(() =>
                {
                    try
                    {
                        return EpubReader.Read(filePath);
                    }
                    catch (Exception ex)
                    {
                        Dispatcher.Invoke(() =>
                            MessageBox.Show(
                                $"Không thể tải toàn bộ file EPUB: {ex.Message}. Sẽ thử tải các chapter bằng cách giải nén thủ công.",
                                "Cảnh báo",
                                MessageBoxButton.OK,
                                MessageBoxImage.Information
                            )
                        );
                        return null;
                    }
                });

                if (currentBook != null)
                {
                    availableChapters = ExtractChaptersSafely(currentBook);
                }
                else
                {
                    availableChapters = await ExtractChaptersManually(filePath);
                }

                if (availableChapters.Count == 0)
                {
                    MessageBox.Show("Không tìm thấy chapter nào trong sách!", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
                    lblStatus.Text = "Không có chapter để hiển thị";
                    return;
                }

                UpdateBookInfo();
                PopulateChapterList();
                PopulateBookmarkList();

                currentChapterIndex = 0;
                await LoadChapter(0);

                EnableNavigationButtons();

                lblStatus.Text = $"Đã tải sách thành công - {availableChapters.Count} chapters";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi tải sách: {ex.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
                lblStatus.Text = "Lỗi tải sách";
            }
            finally
            {
                btnOpenFile.IsEnabled = true;
            }
        }

        private List<ChapterItem> ExtractChaptersSafely(EpubBook book)
        {
            var validChapters = new List<ChapterItem>();

            try
            {
                if (book == null) return validChapters;

                int index = 1;
                foreach (var file in book.Resources.Html)
                {
                    try
                    {
                        string content = Encoding.UTF8.GetString(file.Content);
                        if (!string.IsNullOrWhiteSpace(content))
                        {
                            validChapters.Add(new ChapterItem
                            {
                                Title = GetChapterTitle(file, index),
                                Index = index - 1,
                                Content = content
                            });
                            index++;
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Skipping corrupted chapter '{file.FileName}': {ex.Message}");
                        continue;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi phân tích cấu trúc sách: {ex.Message}", "Cảnh báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            }

            return validChapters;
        }

        private async Task<List<ChapterItem>> ExtractChaptersManually(string filePath)
        {
            var validChapters = new List<ChapterItem>();

            try
            {
                string tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
                Directory.CreateDirectory(tempDir);

                await Task.Run(() => ZipFile.ExtractToDirectory(filePath, tempDir, true));

                var htmlFiles = Directory.GetFiles(tempDir, "*.html", SearchOption.AllDirectories)
                    .Concat(Directory.GetFiles(tempDir, "*.xhtml", SearchOption.AllDirectories))
                    .ToList();

                int index = 1;
                foreach (var htmlFile in htmlFiles)
                {
                    try
                    {
                        string content = await File.ReadAllTextAsync(htmlFile, Encoding.UTF8);
                        if (!string.IsNullOrWhiteSpace(content))
                        {
                            validChapters.Add(new ChapterItem
                            {
                                Title = Path.GetFileNameWithoutExtension(htmlFile).Replace("_", " ").Replace("-", " "),
                                Index = index - 1,
                                Content = content
                            });
                            index++;
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Skipping corrupted file '{htmlFile}': {ex.Message}");
                        continue;
                    }
                }

                Directory.Delete(tempDir, true);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi giải nén file EPUB: {ex.Message}", "Cảnh báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            }

            return validChapters;
        }

        private void UpdateBookInfo()
        {
            try
            {
                string title = currentBook?.Title ?? "Không có tiêu đề";
                string author = currentBook?.Authors?.FirstOrDefault() ?? "Không rõ tác giả";

                lbl_architectsBookInfo.Text = $"{title} - {author}";
                this.Title = $"EPUB Reader - {title}";
            }
            catch (Exception ex)
            {
                lbl_architectsBookInfo.Text = "Thông tin sách không có sẵn";
                Console.WriteLine($"Error updating book info: {ex.Message}");
            }
        }

        private void PopulateChapterList()
        {
            try
            {
                lstChapters.Items.Clear();

                foreach (var chapter in availableChapters)
                {
                    lstChapters.Items.Add(chapter);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi tải danh sách chapters: {ex.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void PopulateBookmarkList()
        {
            try
            {
                // Detach event handler to prevent recursive calls
                lstBookmarks.SelectionChanged -= LstBookmarks_SelectionChanged;

                lstBookmarks.Items.Clear();
                var bookBookmarks = bookmarks
                    .Where(b => b.BookPath == currentBookPath)
                    .OrderByDescending(b => b.Timestamp)
                    .ToList();
                if (bookBookmarks.Count == 0)
                {
                    lstBookmarks.Items.Add(new { Note = "Không có bookmark", Timestamp = DateTime.MinValue });
                }
                else
                {
                    foreach (var bookmark in bookBookmarks)
                    {
                        lstBookmarks.Items.Add(bookmark);
                    }
                    // Highlight the bookmark for the current chapter, if any
                    var currentBookmark = bookBookmarks.FirstOrDefault(b => b.ChapterIndex == currentChapterIndex);
                    if (currentBookmark != null && !isLoadingBookmark)
                    {
                        lstBookmarks.SelectedItem = currentBookmark;
                        lstBookmarks.ScrollIntoView(currentBookmark);
                    }
                }
                btnDeleteBookmark.IsEnabled = lstBookmarks.SelectedItem is Bookmark; // Enable/disable delete button
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi tải danh sách bookmark: {ex.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                // Reattach event handler
                lstBookmarks.SelectionChanged += LstBookmarks_SelectionChanged;
            }
        }

        private async Task LoadChapter(int index, double scrollOffset = 0)
        {
            if (index < 0 || index >= availableChapters.Count) return;

            try
            {
                lblStatus.Text = $"Đang tải chapter {index + 1}...";
                Console.WriteLine($"LoadChapter called: index={index}, scrollOffset={scrollOffset}");

                var chapter = availableChapters[index];
                var content = chapter.Content;

                if (string.IsNullOrWhiteSpace(content))
                {
                    content = "<html><body><h2>Chapter trống</h2><p>Chapter này không có nội dung.</p></body></html>";
                }

                var enhancedContent = EnhanceHtmlContent(content);

                webBrowser.NavigateToString(enhancedContent);

                currentChapterIndex = index;
                UpdateChapterInfo();
                UpdateReadingProgress();
                PopulateBookmarkList(); // Refresh bookmarks to highlight the current chapter

                if (lstChapters.SelectedIndex != index)
                {
                    lstChapters.SelectedIndex = index;
                    lstChapters.ScrollIntoView(lstChapters.SelectedItem);
                }

                if (scrollOffset > 0)
                {
                    Dispatcher.InvokeAsync(() => contentScrollViewer.ScrollToVerticalOffset(scrollOffset), System.Windows.Threading.DispatcherPriority.Background);
                }

                lblStatus.Text = $"Đã tải chapter {index + 1}/{availableChapters.Count}";
            }
            catch (Exception ex)
            {
                var errorContent = GetErrorContent(ex.Message);
                webBrowser.NavigateToString(errorContent);
                lblStatus.Text = "Lỗi tải chapter";

                MessageBox.Show($"Lỗi khi tải chapter: {ex.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private string EnhanceHtmlContent(string originalContent)
        {
            try
            {
                originalContent = originalContent.Replace("cover.jpg", "", StringComparison.OrdinalIgnoreCase);
                originalContent = Regex.Replace(originalContent, @"<img[^>]*cover\.jpg[^>]*>", "", RegexOptions.IgnoreCase);

                var fontSize = sliderFontSize.Value;
                var fontFamily = Properties.Settings.Default.FontFamily ?? "Georgia";
                var backgroundColor = isDarkMode ? Properties.Settings.Default.BackgroundColorDark ?? "#1a1a1a" : Properties.Settings.Default.BackgroundColorLight ?? "#fafafa";
                var textColor = isDarkMode ? "#e0e0e0" : "#333";
                var margin = Properties.Settings.Default.MarginSize != 0 ? Properties.Settings.Default.MarginSize : 30;

                var css = $@"
                    <style>
                        body {{ 
                            font-family: {fontFamily}, serif; 
                            line-height: 1.8; 
                            margin: {margin}px; 
                            font-size: {fontSize}px;
                            color: {textColor};
                            background-color: {backgroundColor};
                            max-width: 800px;
                            transition: all 0.3s ease-in-out;
                        }}
                        h1, h2, h3, h4, h5, h6 {{ 
                            color: {(isDarkMode ? "#ffffff" : "#2c3e50")}; 
                            margin-top: 30px; 
                            margin-bottom: 15px;
                        }}
                        p {{ 
                            margin-bottom: 15px; 
                            text-align: justify;
                            text-indent: 2em;
                        }}
                        img {{ 
                            max-width: 100%; 
                            height: auto; 
                            display: block;
                            margin: 20px auto;
                        }}
                        @keyframes slideIn {{
                            from {{ transform: translateX(100%); }}
                            to {{ transform: translateX(0); }}
                        }}
                        body {{
                            animation: slideIn 0.3s ease-in-out;
                        }}
                    </style>";

                if (originalContent.Contains("<head>", StringComparison.OrdinalIgnoreCase))
                {
                    originalContent = originalContent.Replace("<head>", $"<head>{css}", StringComparison.OrdinalIgnoreCase);
                }
                else if (originalContent.Contains("<html>", StringComparison.OrdinalIgnoreCase))
                {
                    originalContent = originalContent.Replace("<html>", $"<html><head>{css}</head>", StringComparison.OrdinalIgnoreCase);
                }
                else
                {
                    originalContent = $"<html><head>{css}</head><body>{originalContent}</body></html>";
                }

                return originalContent;
            }
            catch (Exception)
            {
                return originalContent;
            }
        }

        private string GetThemeCss()
        {
            var backgroundColor = isDarkMode ? Properties.Settings.Default.BackgroundColorDark ?? "#1a1a1a" : Properties.Settings.Default.BackgroundColorLight ?? "#fafafa";
            var textColor = isDarkMode ? "#e0e0e0" : "#333";
            return $@"
                <style>
                    body {{ 
                        font-family: Georgia, serif; 
                        line-height: 1.6; 
                        margin: 20px; 
                        background-color: {backgroundColor};
                        color: {textColor};
                    }}
                    h2 {{ color: {(isDarkMode ? "#ffffff" : "#2c3e50")}; }}
                </style>";
        }

        private string GetErrorContent(string errorMessage)
        {
            var css = GetThemeCss();
            return $@"
                <html>
                    <head>{css}</head>
                    <body>
                        <h2>Lỗi tải chapter</h2>
                        <p>Không thể tải chapter này: {errorMessage}</p>
                        <p>Thử chuyển sang chapter khác.</p>
                    </body>
                </html>";
        }

        private void UpdateChapterInfo()
        {
            try
            {
                var chapter = availableChapters[currentChapterIndex];
                lblCurrentChapter.Text = $"{currentChapterIndex + 1}/{availableChapters.Count}: {chapter.Title}";
            }
            catch (Exception)
            {
                lblCurrentChapter.Text = $"Chapter {currentChapterIndex + 1}";
            }
        }

        private void UpdateReadingProgress()
        {
            if (contentScrollViewer.ExtentHeight > 0)
            {
                double progress = (contentScrollViewer.VerticalOffset / contentScrollViewer.ExtentHeight) * 100;
                lblProgress.Text = $"Đã đọc: {progress:F1}%";
            }
            else
            {
                lblProgress.Text = "Đã đọc: 0%";
            }
            SaveReadingProgress();
        }

        private string GetChapterTitle(EpubTextFile chapter, int chapterNumber)
        {
            try
            {
                var fileName = Path.GetFileNameWithoutExtension(chapter.FileName);

                if (currentBook?.TableOfContents != null)
                {
                    foreach (var navItem in GetAllNavigationItems(currentBook.TableOfContents))
                    {
                        if (navItem.Title == chapter.FileName)
                        {
                            return !string.IsNullOrWhiteSpace(navItem.Title) ? navItem.Title : $"Chapter {chapterNumber}";
                        }
                    }
                }

                return !string.IsNullOrWhiteSpace(fileName) && fileName != "unknown"
                    ? fileName.Replace("_", " ").Replace("-", " ")
                    : $"Chapter {chapterNumber}";
            }
            catch (Exception)
            {
                return $"Chapter {chapterNumber}";
            }
        }

        private IEnumerable<EpubChapter> GetAllNavigationItems(ICollection<EpubChapter> navigationItems)
        {
            foreach (var item in navigationItems)
            {
                yield return item;

                if (item.SubChapters != null)
                {
                    foreach (var nestedItem in GetAllNavigationItems(item.SubChapters))
                    {
                        yield return nestedItem;
                    }
                }
            }
        }

        private void EnableNavigationButtons()
        {
            btnPrevChapter.IsEnabled = currentChapterIndex > 0;
            btnNextChapter.IsEnabled = currentChapterIndex < availableChapters.Count - 1;
        }

        private async void BtnPrevChapter_Click(object sender, RoutedEventArgs e)
        {
            if (currentChapterIndex > 0)
            {
                await LoadChapter(currentChapterIndex - 1);
                EnableNavigationButtons();
            }
        }

        private async void BtnNextChapter_Click(object sender, RoutedEventArgs e)
        {
            if (currentChapterIndex < availableChapters.Count - 1)
            {
                await LoadChapter(currentChapterIndex + 1);
                EnableNavigationButtons();
            }
        }

        private async void LstChapters_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (lstChapters.SelectedItem is ChapterItem selectedChapter)
            {
                if (selectedChapter.Index != currentChapterIndex)
                {
                    await LoadChapter(selectedChapter.Index);
                    EnableNavigationButtons();
                }
            }
        }

        private async void SliderFontSize_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (availableChapters != null && availableChapters.Count > 0)
            {
                Properties.Settings.Default.FontSize = sliderFontSize.Value;
                Properties.Settings.Default.Save();
                await LoadChapter(currentChapterIndex, contentScrollViewer.VerticalOffset);
            }
        }

        private async void BtnIncreaseFontSize_Click(object sender, RoutedEventArgs e)
        {
            if (sliderFontSize.Value < sliderFontSize.Maximum)
            {
                sliderFontSize.Value += 1;
                // SliderFontSize_ValueChanged will handle the rest
            }
        }

        private async void BtnDecreaseFontSize_Click(object sender, RoutedEventArgs e)
        {
            if (sliderFontSize.Value > sliderFontSize.Minimum)
            {
                sliderFontSize.Value -= 1;
                // SliderFontSize_ValueChanged will handle the rest
            }
        }

        private void WebBrowser_Navigating(object sender, NavigatingCancelEventArgs e)
        {
            if (e.Uri != null && (e.Uri.Scheme == "http" || e.Uri.Scheme == "https"))
            {
                e.Cancel = true;
            }
        }

        private void BtnToggleTheme_Click(object sender, RoutedEventArgs e)
        {
            isDarkMode = !isDarkMode;
            Properties.Settings.Default.IsDarkMode = isDarkMode;
            Properties.Settings.Default.Save();
            if (availableChapters != null && availableChapters.Count > 0)
            {
                LoadChapter(currentChapterIndex, contentScrollViewer.VerticalOffset);
            }
            else
            {
                webBrowser.NavigateToString(GetWelcomeContent());
            }
        }

        private void BtnToggleFullScreen_Click(object sender, RoutedEventArgs e)
        {
            if (WindowState == WindowState.Maximized && WindowStyle == WindowStyle.None)
            {
                ExitFullScreen();
            }
            else
            {
                EnterFullScreen();
            }
        }

        private void EnterFullScreen()
        {
            WindowState = WindowState.Maximized;
            WindowStyle = WindowStyle.None;
            stackPanelToolbar.Visibility = Visibility.Collapsed;
            stackPanelFullScreenToolbar.Visibility = Visibility.Collapsed; // Initially hidden
            groupBoxToc.Visibility = Visibility.Collapsed;
            groupBoxBookmarks.Visibility = Visibility.Collapsed;
        }

        private void ExitFullScreen()
        {
            WindowState = WindowState.Normal;
            WindowStyle = WindowStyle.SingleBorderWindow;
            stackPanelToolbar.Visibility = Visibility.Visible;
            stackPanelFullScreenToolbar.Visibility = Visibility.Collapsed;
            groupBoxToc.Visibility = Visibility.Visible;
            groupBoxBookmarks.Visibility = Visibility.Visible;
        }

        private void Window_MouseMove(object sender, MouseEventArgs e)
        {
            if (WindowState == WindowState.Maximized && WindowStyle == WindowStyle.None)
            {
                var point = e.GetPosition(this);
                if (point.Y < 50) // Show toolbar if mouse is near the top
                {
                    stackPanelFullScreenToolbar.Visibility = Visibility.Visible;
                }
                else
                {
                    stackPanelFullScreenToolbar.Visibility = Visibility.Collapsed;
                }
            }
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.F11)
            {
                BtnToggleFullScreen_Click(sender, e);
            }
        }

        private void BtnExitFullScreen_Click(object sender, RoutedEventArgs e)
        {
            ExitFullScreen();
        }

        private void BtnCloseApp_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void BtnSettings_Click(object sender, RoutedEventArgs e)
        {
            var settingsWindow = new SettingsWindow
            {
                Owner = this,
                FontFamily = Properties.Settings.Default.FontFamily ?? "Georgia",
                BackgroundColorLight = Properties.Settings.Default.BackgroundColorLight ?? "#fafafa",
                BackgroundColorDark = Properties.Settings.Default.BackgroundColorDark ?? "#1a1a1a",
                MarginSize = Properties.Settings.Default.MarginSize != 0 ? Properties.Settings.Default.MarginSize : 30
            };
            if (settingsWindow.ShowDialog() == true)
            {
                Properties.Settings.Default.FontFamily = settingsWindow.FontFamily;
                Properties.Settings.Default.BackgroundColorLight = settingsWindow.BackgroundColorLight;
                Properties.Settings.Default.BackgroundColorDark = settingsWindow.BackgroundColorDark;
                Properties.Settings.Default.MarginSize = settingsWindow.MarginSize;
                Properties.Settings.Default.Save();
                if (availableChapters != null && availableChapters.Count > 0)
                {
                    LoadChapter(currentChapterIndex, contentScrollViewer.VerticalOffset);
                }
            }
        }

        private void ContentScrollViewer_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            UpdateReadingProgress();
        }

        private void BtnAddBookmark_Click(object sender, RoutedEventArgs e)
        {
            if (availableChapters == null || availableChapters.Count == 0) return;

            // Check for existing bookmark
            var newBookmark = new Bookmark
            {
                Id = Guid.NewGuid().ToString(),
                BookPath = currentBookPath,
                ChapterIndex = currentChapterIndex,
                ScrollOffset = contentScrollViewer.VerticalOffset,
                Note = $"Bookmark tại chapter {currentChapterIndex + 1}: {availableChapters[currentChapterIndex].Title}",
                Timestamp = DateTime.Now
            };

            bool bookmarkExists = bookmarks.Any(b =>
                b.BookPath == currentBookPath &&
                b.ChapterIndex == currentChapterIndex &&
                Math.Abs(b.ScrollOffset - contentScrollViewer.VerticalOffset) < 10); // Tolerance for scroll offset

            if (bookmarkExists)
            {
                MessageBox.Show("Bookmark tại vị trí này đã tồn tại!", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            bookmarks.Add(newBookmark);
            SaveBookmarks();
            PopulateBookmarkList();
        }

        private void BtnDeleteBookmark_Click(object sender, RoutedEventArgs e)
        {
            if (lstBookmarks.SelectedItem is Bookmark selectedBookmark)
            {
                var result = MessageBox.Show(
                    $"Bạn có chắc muốn xóa bookmark: {selectedBookmark.Note}?",
                    "Xác nhận xóa",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (result == MessageBoxResult.Yes)
                {
                    bookmarks.Remove(selectedBookmark);
                    SaveBookmarks();
                    lstBookmarks.SelectedItem = null; // Clear selection
                    PopulateBookmarkList();
                }
            }
            else
            {
                MessageBox.Show("Vui lòng chọn một bookmark để xóa.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private async void LstBookmarks_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (isLoadingBookmark) return; // Prevent recursive calls

            if (lstBookmarks.SelectedItem is Bookmark selectedBookmark)
            {
                try
                {
                    isLoadingBookmark = true;
                    Console.WriteLine($"Bookmark selected: {selectedBookmark.Note}, ChapterIndex={selectedBookmark.ChapterIndex}, ScrollOffset={selectedBookmark.ScrollOffset}");
                    if (selectedBookmark.BookPath == currentBookPath)
                    {
                        await LoadChapter(selectedBookmark.ChapterIndex, selectedBookmark.ScrollOffset);
                        EnableNavigationButtons();
                        lstBookmarks.ScrollIntoView(selectedBookmark);
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Lỗi khi tải bookmark: {ex.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                finally
                {
                    isLoadingBookmark = false;
                }
            }
            btnDeleteBookmark.IsEnabled = lstBookmarks.SelectedItem is Bookmark; // Update delete button state
        }

        private void SaveBookmarks()
        {
            try
            {
                string bookmarkFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EPUBReader", "bookmarks.json");
                Directory.CreateDirectory(Path.GetDirectoryName(bookmarkFile));
                using (var stream = new FileStream(bookmarkFile, FileMode.Create))
                {
                    var serializer = new DataContractJsonSerializer(typeof(List<Bookmark>));
                    serializer.WriteObject(stream, bookmarks);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi lưu bookmark: {ex.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void LoadBookmarks()
        {
            try
            {
                string bookmarkFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EPUBReader", "bookmarks.json");
                if (File.Exists(bookmarkFile))
                {
                    using (var stream = new FileStream(bookmarkFile, FileMode.Open))
                    {
                        var serializer = new DataContractJsonSerializer(typeof(List<Bookmark>));
                        bookmarks = (List<Bookmark>)serializer.ReadObject(stream);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi tải bookmark: {ex.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnSearch_Click(object sender, RoutedEventArgs e)
        {
            string keyword = txtSearch.Text.Trim();
            if (string.IsNullOrEmpty(keyword)) return;

            var results = new List<(int chapterIndex, string snippet)>();
            for (int i = 0; i < availableChapters.Count; i++)
            {
                if (availableChapters[i].Content.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                {
                    int index = availableChapters[i].Content.IndexOf(keyword, StringComparison.OrdinalIgnoreCase);
                    int start = Math.Max(0, index - 50);
                    int length = Math.Min(100, availableChapters[i].Content.Length - start);
                    string snippet = availableChapters[i].Content.Substring(start, length);
                    results.Add((i, snippet));
                }
            }

            lstSearchResults.Items.Clear();
            foreach (var result in results)
            {
                lstSearchResults.Items.Add(new SearchResult
                {
                    ChapterIndex = result.chapterIndex,
                    Snippet = result.snippet,
                    Title = $"Chapter {result.chapterIndex + 1}: {availableChapters[result.chapterIndex].Title}"
                });
            }

            groupBoxSearchResults.Visibility = results.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void BtnCloseSearchResults_Click(object sender, RoutedEventArgs e)
        {
            groupBoxSearchResults.Visibility = Visibility.Collapsed;
            lstSearchResults.Items.Clear();
        }

        private async void LstSearchResults_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (lstSearchResults.SelectedItem is SearchResult selectedResult)
            {
                await LoadChapter(selectedResult.ChapterIndex);
                EnableNavigationButtons();
            }
        }

        private void SaveReadingProgress()
        {
            if (availableChapters == null || availableChapters.Count == 0) return;

            Properties.Settings.Default.LastBookPath = currentBookPath;
            Properties.Settings.Default.LastChapterIndex = currentChapterIndex;
            Properties.Settings.Default.LastScrollOffset = contentScrollViewer.VerticalOffset;
            Properties.Settings.Default.Save();
        }

        private void LoadReadingProgress()
        {
            if (!string.IsNullOrEmpty(Properties.Settings.Default.LastBookPath))
            {
                currentBookPath = Properties.Settings.Default.LastBookPath;
                LoadEpubFile(currentBookPath).ContinueWith(_ =>
                {
                    Dispatcher.Invoke(() =>
                    {
                        LoadChapter(Properties.Settings.Default.LastChapterIndex, Properties.Settings.Default.LastScrollOffset);
                    });
                });
            }
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            SaveReadingProgress();
            SaveBookmarks();
            base.OnClosing(e);
        }
    }

    public class ChapterItem
    {
        public string Title { get; set; }
        public int Index { get; set; }
        public string Content { get; set; }
    }

    public class Bookmark
    {
        public string Id { get; set; }
        public string BookPath { get; set; }
        public int ChapterIndex { get; set; }
        public double ScrollOffset { get; set; }
        public string Note { get; set; }
        public DateTime Timestamp { get; set; }

        public override string ToString()
        {
            var shortTitle = Note.Length > 50 ? Note.Substring(0, 47) + "..." : Note;
            return $"{shortTitle} ({Timestamp:dd/MM/yyyy HH:mm})";
        }
    }

    public class SearchResult
    {
        public int ChapterIndex { get; set; }
        public string Snippet { get; set; }
        public string Title { get; set; }
    }
}