using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace BimOpenToolkit.Ui
{
    /// <summary>Row with a tick box.</summary>
    public class PickRow<T> : INotifyPropertyChanged
    {
        private bool _selected;
        public PickRow(T item) { Item = item; }
        public T Item { get; }
        public bool Selected
        {
            get => _selected;
            set { if (_selected == value) return; _selected = value; Notify(nameof(Selected)); }
        }
        public event PropertyChangedEventHandler? PropertyChanged;
        protected void Notify(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    /// <summary>Standard tool window: heading, content, status line and buttons.</summary>
    public class ToolWindow : Window
    {
        private readonly StackPanel _buttons = new StackPanel { Orientation = Orientation.Horizontal };
        private readonly TextBlock _status = new TextBlock
        { VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 12, 0) };
        private readonly DockPanel _top = new DockPanel { LastChildFill = false };
        private readonly ContentControl _body = new ContentControl { Margin = new Thickness(0, 10, 0, 10), Focusable = false };

        public ToolWindow(string title, string description, IntPtr owner, double width = 860, double height = 600)
        {
            Title = title;
            Width = width; Height = height; MinWidth = 480; MinHeight = 320;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            Background = Brushes.White; Foreground = Brushes.Black;
            FontFamily = new FontFamily("Segoe UI"); FontSize = 12.5;
            if (owner != IntPtr.Zero) new WindowInteropHelper(this).Owner = owner;

            var heading = new StackPanel();
            heading.Children.Add(new TextBlock { Text = title, FontSize = 19, FontWeight = FontWeights.SemiBold });
            heading.Children.Add(new TextBlock { Text = description, Foreground = Kit.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });

            var footer = new DockPanel();
            DockPanel.SetDock(_buttons, Dock.Right);
            footer.Children.Add(_buttons);
            footer.Children.Add(_status);

            var root = new DockPanel { Margin = new Thickness(18, 14, 18, 14) };
            DockPanel.SetDock(heading, Dock.Top);
            DockPanel.SetDock(footer, Dock.Bottom);
            root.Children.Add(heading);
            root.Children.Add(footer);
            root.Children.Add(_body);
            Content = root;
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
        }

        public UIElement Body { set => _body.Content = value; }
        public string Status { set => _status.Text = value; get => _status.Text; }

        public Button AddButton(string text, Action click, bool primary = false)
        {
            var b = Kit.Button(text, () => Guard(click), primary);
            b.Margin = new Thickness(8, 0, 0, 0);
            _buttons.Children.Add(b);
            return b;
        }

        /// <summary>Runs an action with a wait cursor and reports errors instead of crashing the host.</summary>
        public void Guard(Action action)
        {
            Mouse.OverrideCursor = Cursors.Wait;
            try { action(); }
            catch (Exception ex)
            {
                Mouse.OverrideCursor = null;
                MessageBox.Show(this, ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally { Mouse.OverrideCursor = null; }
        }

        public bool Confirm(string question)
        {
            Mouse.OverrideCursor = null;
            return MessageBox.Show(this, question, Title, MessageBoxButton.OKCancel, MessageBoxImage.Question) == MessageBoxResult.OK;
        }
    }

    public static class Kit
    {
        public static readonly Brush Muted = Frozen(0x5B, 0x64, 0x70);
        public static readonly Brush Accent = Frozen(0x0B, 0x6E, 0x99);
        private static readonly Brush Line = Frozen(0xD5, 0xDA, 0xE0);
        private static readonly Brush Stripe = Frozen(0xF6, 0xF8, 0xFA);

        private static Brush Frozen(byte r, byte g, byte b)
        { var x = new SolidColorBrush(Color.FromRgb(r, g, b)); x.Freeze(); return x; }

        public static Button Button(string text, Action click, bool primary = false)
        {
            var b = new Button { Content = text, Padding = new Thickness(14, 5, 14, 5), MinWidth = 78, VerticalAlignment = VerticalAlignment.Center };
            if (primary)
            {
                b.Background = Accent; b.Foreground = Brushes.White; b.FontWeight = FontWeights.SemiBold;
                // A disabled button turns pale grey, where white text cannot be read.
                b.IsEnabledChanged += (s, e) => b.Foreground = b.IsEnabled ? Brushes.White : Muted;
            }
            b.Click += (s, e) => click();
            return b;
        }

        public static TextBox Text(string value = "", double width = 160, Action? changed = null)
        {
            var t = new TextBox { Text = value, Width = width, Padding = new Thickness(4, 3, 4, 3), VerticalContentAlignment = VerticalAlignment.Center };
            if (changed != null) t.TextChanged += (s, e) => changed();
            return t;
        }

        public static CheckBox Check(string text, bool value = false, Action? changed = null)
        {
            var c = new CheckBox { Content = text, IsChecked = value, VerticalAlignment = VerticalAlignment.Center };
            if (changed != null) { c.Checked += (s, e) => changed(); c.Unchecked += (s, e) => changed(); }
            return c;
        }

        public static ComboBox Combo(IEnumerable<object> items, double width = 160, Action? changed = null)
        {
            var c = new ComboBox { ItemsSource = items.ToList(), Width = width, Padding = new Thickness(6, 4, 6, 4) };
            c.SelectedIndex = c.Items.Count > 0 ? 0 : -1;
            if (changed != null) c.SelectionChanged += (s, e) => changed();
            return c;
        }

        public static TextBlock Label(string text) => new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center };

        /// <summary>Controls side by side, wrapping when the window is narrow.</summary>
        public static WrapPanel Row(params UIElement[] items)
        {
            var p = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            foreach (var i in items)
            {
                ((FrameworkElement)i).Margin = new Thickness(0, 2, i is TextBlock ? 6 : 14, 2);
                p.Children.Add(i);
            }
            return p;
        }

        /// <summary>Stacks the header rows and lets the last element fill the rest.</summary>
        public static DockPanel Fill(UIElement last, params UIElement[] headers)
        {
            var d = new DockPanel();
            foreach (var h in headers) { DockPanel.SetDock(h, Dock.Top); d.Children.Add(h); }
            d.Children.Add(last);
            return d;
        }

        public static DataGrid Table(params (string Header, string Path, double Stars)[] columns)
        {
            var g = new DataGrid
            {
                AutoGenerateColumns = false, CanUserAddRows = false, CanUserDeleteRows = false, IsReadOnly = true,
                HeadersVisibility = DataGridHeadersVisibility.Column, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                HorizontalGridLinesBrush = Line, BorderBrush = Line, Background = Brushes.White, AlternatingRowBackground = Stripe,
                RowHeight = 25, EnableRowVirtualization = true
            };
            foreach (var c in columns)
                g.Columns.Add(new DataGridTextColumn
                {
                    Header = c.Header,
                    Binding = new Binding(c.Path) { Mode = BindingMode.OneWay },
                    Width = c.Stars > 0 ? new DataGridLength(c.Stars, DataGridLengthUnitType.Star) : DataGridLength.Auto,
                    ElementStyle = CellStyle()
                });
            return g;
        }

        private static Style CellStyle()
        {
            var s = new Style(typeof(TextBlock));
            s.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center));
            s.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(5, 0, 5, 0)));
            s.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
            return s;
        }

        /// <summary>Adds a leading tick-box column bound to Selected; one click ticks.</summary>
        public static DataGrid WithTicks(this DataGrid g)
        {
            var box = new FrameworkElementFactory(typeof(CheckBox));
            box.SetBinding(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty,
                new Binding("Selected") { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
            box.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            box.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            g.Columns.Insert(0, new DataGridTemplateColumn { CellTemplate = new DataTemplate { VisualTree = box }, Width = 32 });
            return g;
        }

        public static string? PickFolder(string start)
        {
            using (var d = new System.Windows.Forms.FolderBrowserDialog { SelectedPath = start })
                return d.ShowDialog() == System.Windows.Forms.DialogResult.OK ? d.SelectedPath : null;
        }

        public static string? SaveFile(string name, string filter = "Excel workbook (*.xlsx)|*.xlsx")
        {
            var d = new Microsoft.Win32.SaveFileDialog { FileName = Core.FileNames.Sanitize(name), Filter = filter, AddExtension = true };
            return d.ShowDialog() == true ? d.FileName : null;
        }

        public static string? OpenFile(string filter = "Excel workbook (*.xlsx)|*.xlsx")
        {
            var d = new Microsoft.Win32.OpenFileDialog { Filter = filter };
            return d.ShowDialog() == true ? d.FileName : null;
        }

        public static void Reveal(string path) =>
            System.Diagnostics.Process.Start("explorer.exe", System.IO.Directory.Exists(path) ? $"\"{path}\"" : $"/select,\"{path}\"");
    }
}
