using System;
using System.Windows;
using System.Windows.Controls;

namespace readingBook
{
    public partial class SettingsWindow : Window
    {
        public string FontFamily { get; set; }
        public string BackgroundColorLight { get; set; }
        public string BackgroundColorDark { get; set; }
        public int MarginSize { get; set; }

        public SettingsWindow()
        {
            InitializeComponent();
            InitializeControls();
        }

        private void InitializeControls()
        {
            // Populate font family combo box
            comboFontFamily.ItemsSource = new string[] { "Georgia", "Arial", "Times New Roman", "Open Sans" };
            comboFontFamily.SelectedItem = string.IsNullOrEmpty(FontFamily) ? "Georgia" : FontFamily;

            // Set default background colors
            txtBackgroundColorLight.Text = string.IsNullOrEmpty(BackgroundColorLight) ? "#fafafa" : BackgroundColorLight;
            txtBackgroundColorDark.Text = string.IsNullOrEmpty(BackgroundColorDark) ? "#1a1a1a" : BackgroundColorDark;

            // Set default margin size
            sliderMarginSize.Value = MarginSize > 0 ? MarginSize : 30;
        }

        private void ComboBackgroundColorLight_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (comboBackgroundColorLight.SelectedItem is ComboBoxItem cbi && cbi.Tag != null)
            {
                txtBackgroundColorLight.Text = cbi.Tag.ToString();
            }
        }

        private void ComboBackgroundColorDark_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (comboBackgroundColorDark.SelectedItem is ComboBoxItem cbi && cbi.Tag != null)
            {
                txtBackgroundColorDark.Text = cbi.Tag.ToString();
            }
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                FontFamily = comboFontFamily.SelectedItem?.ToString();
                BackgroundColorLight = txtBackgroundColorLight.Text;
                BackgroundColorDark = txtBackgroundColorDark.Text;
                MarginSize = (int)sliderMarginSize.Value;

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi lưu cài đặt: {ex.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}