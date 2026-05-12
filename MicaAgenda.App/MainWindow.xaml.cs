using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using MicaAgenda.App.Models;
using MicaAgenda.App.Services;
using MicaAgenda.App.ViewModels;

namespace MicaAgenda.App;

public partial class MainWindow : Window
{
    private readonly CalendarDataStore _store = new();
    private readonly ChinaHolidayService _holidayService = new();
    private readonly DispatcherTimer _clockTimer;
    private readonly DispatcherTimer _cellHeightSaveTimer;
    private MainViewModel? _viewModel;
    private int? _loadedHolidayYear;
    private bool _isApplyingSettings;
    private bool _fitWindowToContentQueued;
    private bool _settingsAppliedToWindow;
    private bool _closeAfterSaveRequested;

    public MainWindow()
    {
        InitializeComponent();

        _clockTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMinutes(1)
        };
        _clockTimer.Tick += async (_, _) =>
        {
            if (_viewModel is not null)
            {
                var previousYear = _viewModel.Today.Year;
                _viewModel.RefreshClock();
                if (_viewModel.Today.Year != previousYear)
                {
                    await RefreshHolidaysForVisibleYearAsync(force: true);
                }
            }

            await SaveAsync();
        };

        _cellHeightSaveTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(450)
        };
        _cellHeightSaveTimer.Tick += async (_, _) =>
        {
            _cellHeightSaveTimer.Stop();
            SaveCurrentViewBounds();
            await SaveAsync();
        };
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        var data = await _store.LoadAsync();
        if (data.Settings.AutoStart)
        {
            AutoStartService.SetEnabled(true);
        }
        data.Settings.ViewMode = CalendarViewMode.Month;
        data.Settings.AlwaysOnTop = false;
        var holidayYear = DateOnly.FromDateTime(DateTime.Now).Year;
        var holidays = await _holidayService.LoadCachedOrEmbeddedAsync(holidayYear);
        _loadedHolidayYear = holidayYear;

        _viewModel = new MainViewModel(data, holidays: holidays);
        DataContext = _viewModel;
        ApplySettingsToWindow();
        _clockTimer.Start();
        ApplyViewHeightPolicy();
        _ = RefreshHolidaysForVisibleYearAsync(force: true);
    }

    private async void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (_viewModel is null || _closeAfterSaveRequested)
        {
            return;
        }

        e.Cancel = true;
        _cellHeightSaveTimer.Stop();
        SaveCurrentViewBounds();
        await SaveAsync();
        _closeAfterSaveRequested = true;
        Close();
    }

    private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        ApplyShellClip();
        UpdateYearScrollLimit();
    }

    private void Shell_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        ApplyShellClip();
    }

    private void Window_SourceInitialized(object sender, EventArgs e)
    {
        if (_viewModel is not null)
        {
            WindowEffects.Apply(this, _viewModel.Settings.BackgroundMode);
        }
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            e.Handled = true;
            DragMove();
        }
    }

    private void Shell_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || e.ClickCount != 1 || IsInteractiveDragSource(e.OriginalSource))
        {
            return;
        }

        DragMove();
    }

    private async void YearView_Click(object sender, RoutedEventArgs e)
    {
        await SwitchViewModeAsync(CalendarViewMode.Year);
    }

    private async void MonthView_Click(object sender, RoutedEventArgs e)
    {
        await SwitchViewModeAsync(CalendarViewMode.Month);
    }

    private async void TitleText_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        await SwitchViewModeAsync(CalendarViewMode.Month);
    }

    private async void WeekView_Click(object sender, RoutedEventArgs e)
    {
        await SwitchViewModeAsync(CalendarViewMode.Week);
    }

    private async void Previous_Click(object sender, RoutedEventArgs e)
    {
        _viewModel?.MovePrevious();
        await RefreshHolidaysForVisibleYearAsync();
        ApplyViewHeightPolicy();
        await SaveAsync();
    }

    private async void Next_Click(object sender, RoutedEventArgs e)
    {
        _viewModel?.MoveNext();
        await RefreshHolidaysForVisibleYearAsync();
        ApplyViewHeightPolicy();
        await SaveAsync();
    }

    private async void Today_Click(object sender, RoutedEventArgs e)
    {
        _viewModel?.GoToday();
        await RefreshHolidaysForVisibleYearAsync();
        ApplyViewHeightPolicy();
        await SaveAsync();
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private async void AddTask_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel is null)
        {
            return;
        }

        await FocusInlineTaskInputAsync(_viewModel.SelectedDate);
    }

    private void DayCell_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_viewModel is null || (sender as FrameworkElement)?.DataContext is not DayCellViewModel day)
        {
            return;
        }

        if (e.OriginalSource is DependencyObject source && FindParent<TextBox>(source) is not null)
        {
            return;
        }

        _viewModel.SelectedDate = day.Date;
        if (e.ClickCount >= 2)
        {
            BeginAddTask(day);
        }
    }

    private void Task_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (e.ClickCount >= 2 && (sender as FrameworkElement)?.DataContext is TaskItemViewModel task)
        {
            BeginTaskEdit(task);
        }
    }

    private async void CompleteTask_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel is null || (sender as FrameworkElement)?.DataContext is not TaskItemViewModel task)
        {
            return;
        }

        if (!task.IsCompleted)
        {
            _viewModel.ToggleTaskCompletion(task.Id);
            await SaveAsync();
        }
    }

    private async void IncompleteTask_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel is null || (sender as FrameworkElement)?.DataContext is not TaskItemViewModel task)
        {
            return;
        }

        if (task.IsCompleted)
        {
            _viewModel.ToggleTaskCompletion(task.Id);
            await SaveAsync();
        }
    }

    private async void ImportantTask_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel is null || (sender as FrameworkElement)?.DataContext is not TaskItemViewModel task)
        {
            return;
        }

        if (!task.IsImportant)
        {
            _viewModel.ToggleTaskImportance(task.Id);
            await SaveAsync();
        }
    }

    private async void UnimportantTask_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel is null || (sender as FrameworkElement)?.DataContext is not TaskItemViewModel task)
        {
            return;
        }

        if (task.IsImportant)
        {
            _viewModel.ToggleTaskImportance(task.Id);
            await SaveAsync();
        }
    }

    private void EditTask_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is TaskItemViewModel task)
        {
            BeginTaskEdit(task);
        }
    }

    private async void DeleteTask_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel is null || (sender as FrameworkElement)?.DataContext is not TaskItemViewModel task)
        {
            return;
        }

        _viewModel.DeleteTask(task.Id);
        await SaveAsync();
    }

    private async void AutoStartBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_isApplyingSettings || _viewModel is null)
        {
            return;
        }

        _viewModel.Settings.AutoStart = AutoStartBox.IsChecked == true;
        AutoStartService.SetEnabled(_viewModel.Settings.AutoStart);
        await SaveAsync();
    }

    private async void BackgroundModeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isApplyingSettings || _viewModel is null || BackgroundModeBox.SelectedItem is not ComboBoxItem item)
        {
            return;
        }

        if (Enum.TryParse<CalendarBackgroundMode>(item.Tag?.ToString(), out var mode))
        {
            _viewModel.Settings.BackgroundMode = mode;
            ApplyBackground();
            ApplyViewHeightPolicy();
            await SaveAsync();
        }
    }

    private async void OpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isApplyingSettings || _viewModel is null)
        {
            return;
        }

        _viewModel.Settings.Opacity = Math.Round(OpacitySlider.Value, 2);
        ApplyBackground();
        await SaveAsync();
    }

    private void CellHeightSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isApplyingSettings || _viewModel is null)
        {
            return;
        }

        _viewModel.Settings.CellHeight = Math.Round(CellHeightSlider.Value, 0);
        _viewModel.RefreshHeightProperties();
        if (_viewModel.Settings.ViewMode == CalendarViewMode.Year)
        {
            ClampYearWindowHeight();
            UpdateYearScrollLimit();
        }
        else
        {
            QueueFitWindowToContent();
        }
        QueueCellHeightSave();
    }

    private async void InlineTaskTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox textBox)
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await CommitInlineTaskAsync(textBox);
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CancelInlineTask(textBox);
        }
    }

    private async void InlineTaskTextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox textBox)
        {
            await CommitInlineTaskAsync(textBox);
        }
    }

    private async void TaskEditTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox textBox)
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await CommitTaskEditAsync(textBox);
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CancelTaskEdit(textBox);
        }
    }

    private async void TaskEditTextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox textBox)
        {
            await CommitTaskEditAsync(textBox);
        }
    }

    private async Task CommitInlineTaskAsync(TextBox textBox)
    {
        if (_viewModel is null || textBox.DataContext is not DayCellViewModel day)
        {
            return;
        }

        var title = day.DraftTitle.Trim();
        day.CancelAdd();
        if (string.IsNullOrWhiteSpace(title))
        {
            return;
        }

        _viewModel.SelectedDate = day.Date;
        _viewModel.AddTask(day.Date, title);
        FitWindowToContent();
        await SaveAsync();
    }

    private void CancelInlineTask(TextBox textBox)
    {
        if (textBox.DataContext is DayCellViewModel day)
        {
            day.CancelAdd();
        }
    }

    private async Task CommitTaskEditAsync(TextBox textBox)
    {
        if (_viewModel is null || textBox.DataContext is not TaskItemViewModel task)
        {
            return;
        }

        var title = task.EditTitle.Trim();
        task.IsEditing = false;
        if (string.IsNullOrWhiteSpace(title))
        {
            task.CancelEdit();
            return;
        }

        _viewModel.RenameTask(task.Id, title);
        FitWindowToContent();
        await SaveAsync();
    }

    private void CancelTaskEdit(TextBox textBox)
    {
        if (textBox.DataContext is TaskItemViewModel task)
        {
            task.CancelEdit();
        }
    }

    private void BeginAddTask(DayCellViewModel day)
    {
        day.BeginAdd();
        Dispatcher.InvokeAsync(() => FocusDayInput(day.Date), DispatcherPriority.Background);
    }

    private void BeginTaskEdit(TaskItemViewModel task)
    {
        task.BeginEdit();
        Dispatcher.InvokeAsync(() => FocusTaskInput(task.Id), DispatcherPriority.Background);
    }

    private async Task FocusInlineTaskInputAsync(DateOnly date)
    {
        var day = _viewModel?.VisibleDays.FirstOrDefault(item => item.Date == date);
        if (day is not null)
        {
            BeginAddTask(day);
        }
        await Task.CompletedTask;
    }

    private void FocusDayInput(DateOnly date)
    {
        var input = FindVisualChildren<TextBox>(CalendarBody)
            .FirstOrDefault(textBox => textBox.DataContext is DayCellViewModel day && day.Date == date);
        input?.Focus();
    }

    private void FocusTaskInput(Guid taskId)
    {
        var input = FindVisualChildren<TextBox>(CalendarBody)
            .FirstOrDefault(textBox => textBox.DataContext is TaskItemViewModel task && task.Id == taskId);
        if (input is null)
        {
            return;
        }

        input.Focus();
        input.SelectAll();
    }

    private void ApplySettingsToWindow()
    {
        if (_viewModel is null)
        {
            return;
        }

        _isApplyingSettings = true;
        try
        {
            var settings = _viewModel.Settings;
            var bounds = GetBoundsForView(settings.ViewMode);
            ApplyWindowBounds(bounds);
            Topmost = false;
            AutoStartBox.IsChecked = settings.AutoStart;
            OpacitySlider.Value = settings.Opacity;
            CellHeightSlider.Value = settings.CellHeight;
            SelectBackgroundMode(settings.BackgroundMode);
            ApplyBackground();
            ApplyViewHeightPolicy();
        }
        finally
        {
            _settingsAppliedToWindow = true;
            _isApplyingSettings = false;
        }
    }

    private void SelectBackgroundMode(CalendarBackgroundMode mode)
    {
        if (mode == CalendarBackgroundMode.ClearBorder)
        {
            mode = CalendarBackgroundMode.None;
            if (_viewModel is not null)
            {
                _viewModel.Settings.BackgroundMode = mode;
            }
        }

        foreach (var item in BackgroundModeBox.Items.OfType<ComboBoxItem>())
        {
            if (item.Tag?.ToString() == mode.ToString())
            {
                BackgroundModeBox.SelectedItem = item;
                return;
            }
        }

        BackgroundModeBox.SelectedIndex = 0;
    }

    private async Task SwitchViewModeAsync(CalendarViewMode viewMode)
    {
        if (_viewModel is null)
        {
            return;
        }

        SaveCurrentViewBounds();
        _viewModel.SetViewMode(viewMode);
        await RefreshHolidaysForVisibleYearAsync();
        ApplyWindowBounds(GetBoundsForView(viewMode));
        ApplyViewHeightPolicy();
        SaveCurrentViewBounds();
        await SaveAsync();
    }

    private void SaveCurrentViewBounds()
    {
        if (_viewModel is null)
        {
            return;
        }

        var bounds = new WindowBounds(Left, Top, Width, Height);
        _viewModel.Settings.WindowBounds = bounds;
        switch (_viewModel.Settings.ViewMode)
        {
            case CalendarViewMode.Month:
                _viewModel.Settings.MonthWindowBounds = bounds with { Left = 0, Top = 0 };
                break;
            case CalendarViewMode.Week:
                _viewModel.Settings.WeekWindowBounds = bounds with { Left = 0, Top = 0 };
                break;
            case CalendarViewMode.Year:
                _viewModel.Settings.YearWindowBounds = bounds with
                {
                    Left = 0,
                    Top = 0,
                    Height = Math.Min(bounds.Height, GetYearMaximumWindowHeight())
                };
                break;
        }
    }

    private WindowBounds GetBoundsForView(CalendarViewMode viewMode)
    {
        if (_viewModel is null)
        {
            return new WindowBounds(Left, Top, Width, Height);
        }

        var settings = _viewModel.Settings;
        var fallback = settings.WindowBounds;
        var positionSource = _settingsAppliedToWindow && IsLoaded
            ? new WindowBounds(Left, Top, Math.Max(MinWidth, Width), Math.Max(MinHeight, Height))
            : fallback;
        var sizeFallback = _settingsAppliedToWindow && IsLoaded
            ? positionSource
            : fallback;
        var sizeSource = viewMode switch
        {
            CalendarViewMode.Month => settings.MonthWindowBounds ?? settings.WindowBounds,
            CalendarViewMode.Week => settings.WeekWindowBounds ?? sizeFallback,
            CalendarViewMode.Year => settings.YearWindowBounds ?? new WindowBounds(
                0,
                0,
                sizeFallback.Width,
                GetYearMaximumWindowHeight()),
            _ => fallback
        };

        return new WindowBounds(positionSource.Left, positionSource.Top, sizeSource.Width, sizeSource.Height);
    }

    private void ApplyWindowBounds(WindowBounds bounds)
    {
        var workArea = SystemParameters.WorkArea;
        var width = Math.Max(MinWidth, bounds.Width);
        var height = Math.Max(MinHeight, bounds.Height);

        if (_viewModel?.Settings.ViewMode == CalendarViewMode.Year)
        {
            height = Math.Min(height, GetYearMaximumWindowHeight());
        }

        Width = width;
        Height = height;
        Left = Math.Clamp(bounds.Left, workArea.Left, Math.Max(workArea.Left, workArea.Right - width));
        Top = Math.Clamp(bounds.Top, workArea.Top, Math.Max(workArea.Top, workArea.Bottom - Math.Min(height, workArea.Height)));
        UpdateYearScrollLimit();
    }

    private void ApplyBackground()
    {
        if (_viewModel is null)
        {
            return;
        }

        var settings = _viewModel.Settings;
        var alpha = (byte)Math.Clamp(settings.Opacity * 255, 80, 255);

        Shell.Background = settings.BackgroundMode switch
        {
            CalendarBackgroundMode.None => Brushes.Transparent,
            CalendarBackgroundMode.ClearBorder => Brushes.Transparent,
            CalendarBackgroundMode.Transparent => BrushFromArgb((byte)Math.Min((int)alpha, 150), 255, 255, 255),
            CalendarBackgroundMode.Solid => new SolidColorBrush(Color.FromArgb(245, 255, 255, 255)),
            CalendarBackgroundMode.FrostedGray => BrushFromArgb(alpha, 225, 229, 235),
            CalendarBackgroundMode.FrostedDark => BrushFromArgb((byte)Math.Min((int)alpha, 210), 28, 31, 36),
            CalendarBackgroundMode.AcrylicBlue => BrushFromArgb((byte)Math.Min((int)alpha, 210), 219, 234, 254),
            CalendarBackgroundMode.AcrylicMint => BrushFromArgb((byte)Math.Min((int)alpha, 210), 209, 250, 229),
            CalendarBackgroundMode.PaperLight => BrushFromArgb(245, 250, 248, 242),
            CalendarBackgroundMode.Graphite => BrushFromArgb((byte)Math.Min((int)alpha, 225), 17, 24, 39),
            _ => BrushFromArgb(alpha, 255, 255, 255)
        };

        ApplyBackgroundResources(settings.BackgroundMode);
        Shell.BorderBrush = (Brush)Resources["WindowEdgeBrush"];
        ApplyShellClip();

        WindowEffects.Apply(this, settings.BackgroundMode);
    }

    private void ApplyShellClip()
    {
        if (Shell.ActualWidth <= 0 || Shell.ActualHeight <= 0)
        {
            return;
        }

        Shell.Clip = CreateRoundedShellClip(Shell.ActualWidth, Shell.ActualHeight, Shell.CornerRadius.TopLeft);
    }

    internal static RectangleGeometry CreateRoundedShellClip(double width, double height, double radius)
    {
        return new RectangleGeometry(new Rect(0, 0, width, height), radius, radius);
    }

    private void ApplyBackgroundResources(CalendarBackgroundMode mode)
    {
        var noBackground = mode is CalendarBackgroundMode.None or CalendarBackgroundMode.ClearBorder;
        var dark = IsDarkMode(mode);

        Resources["PrimaryTextBrush"] = dark ? BrushFromArgb(255, 243, 244, 246) : BrushFromArgb(255, 17, 24, 39);
        Resources["MutedTextBrush"] = dark ? BrushFromArgb(255, 209, 213, 219) : BrushFromArgb(255, 75, 85, 99);
        Resources["CellBorderBrush"] = dark ? BrushFromArgb(70, 255, 255, 255) : BrushFromArgb(38, 17, 24, 39);
        Resources["TaskBorderBrush"] = dark ? BrushFromArgb(90, 255, 255, 255) : BrushFromArgb(55, 17, 24, 39);
        Resources["InlineInputBackgroundBrush"] = dark ? BrushFromArgb(210, 31, 41, 55) : BrushFromArgb(225, 255, 255, 255);
        Resources["TodayCellBackgroundBrush"] = dark ? BrushFromArgb(125, 30, 64, 175) : BrushFromArgb(190, 219, 234, 254);
        Resources["TodayCellBorderBrush"] = dark ? BrushFromArgb(190, 147, 197, 253) : BrushFromArgb(170, 37, 99, 235);
        Resources["ImportantTaskBackgroundBrush"] = dark ? BrushFromArgb(150, 127, 29, 29) : BrushFromArgb(230, 254, 202, 202);
        Resources["ImportantTaskBorderBrush"] = dark ? BrushFromArgb(210, 248, 113, 113) : BrushFromArgb(255, 239, 68, 68);
        Resources["ImportantTaskTextBrush"] = dark ? BrushFromArgb(255, 252, 165, 165) : BrushFromArgb(255, 185, 28, 28);
        Resources["HolidayBreakBrush"] = dark ? BrushFromArgb(130, 127, 29, 29) : BrushFromArgb(230, 254, 226, 226);
        Resources["HolidayWorkBrush"] = dark ? BrushFromArgb(130, 30, 64, 175) : BrushFromArgb(230, 219, 234, 254);
        Resources["HolidayTextBrush"] = dark ? BrushFromArgb(255, 254, 202, 202) : BrushFromArgb(255, 153, 27, 27);
        Resources["HolidayWorkTextBrush"] = dark ? BrushFromArgb(255, 191, 219, 254) : BrushFromArgb(255, 29, 78, 216);
        Resources["WindowEdgeBrush"] = mode switch
        {
            CalendarBackgroundMode.None => BrushFromArgb(34, 255, 255, 255),
            CalendarBackgroundMode.ClearBorder => BrushFromArgb(38, 255, 255, 255),
            CalendarBackgroundMode.FrostedDark or CalendarBackgroundMode.Graphite => BrushFromArgb(42, 255, 255, 255),
            _ => BrushFromArgb(30, 17, 24, 39)
        };
        Resources["ToolbarControlBackgroundBrush"] = mode switch
        {
            CalendarBackgroundMode.None or CalendarBackgroundMode.ClearBorder => BrushFromArgb(34, 255, 255, 255),
            CalendarBackgroundMode.FrostedDark or CalendarBackgroundMode.Graphite => BrushFromArgb(95, 17, 24, 39),
            CalendarBackgroundMode.AcrylicBlue => BrushFromArgb(125, 219, 234, 254),
            CalendarBackgroundMode.AcrylicMint => BrushFromArgb(125, 209, 250, 229),
            CalendarBackgroundMode.PaperLight => BrushFromArgb(155, 255, 251, 235),
            _ => BrushFromArgb(125, 255, 255, 255)
        };
        Resources["ToolbarControlBorderBrush"] = dark
            ? BrushFromArgb(70, 255, 255, 255)
            : BrushFromArgb(42, 17, 24, 39);
        Resources["ToolbarControlHoverBrush"] = dark
            ? BrushFromArgb(130, 31, 41, 55)
            : BrushFromArgb(170, 255, 255, 255);
        Resources["ToolbarControlPressedBrush"] = dark
            ? BrushFromArgb(160, 55, 65, 81)
            : BrushFromArgb(185, 229, 231, 235);
        Resources["ToolbarTrackBrush"] = dark
            ? BrushFromArgb(90, 255, 255, 255)
            : BrushFromArgb(85, 17, 24, 39);
        Resources["ToolbarThumbBrush"] = dark
            ? BrushFromArgb(225, 243, 244, 246)
            : BrushFromArgb(210, 31, 41, 55);

        if (noBackground)
        {
            Resources["DayCellBackgroundBrush"] = Brushes.Transparent;
            Resources["DayCellOutMonthBackgroundBrush"] = Brushes.Transparent;
            Resources["YearMonthBackgroundBrush"] = Brushes.Transparent;
            Resources["YearCellBackgroundBrush"] = Brushes.Transparent;
            Resources["TaskBackgroundBrush"] = dark ? BrushFromArgb(120, 31, 41, 55) : BrushFromArgb(130, 236, 253, 245);
            return;
        }

        if (dark)
        {
            Resources["DayCellBackgroundBrush"] = BrushFromArgb(95, 31, 41, 55);
            Resources["DayCellOutMonthBackgroundBrush"] = BrushFromArgb(45, 31, 41, 55);
            Resources["YearMonthBackgroundBrush"] = BrushFromArgb(105, 31, 41, 55);
            Resources["YearCellBackgroundBrush"] = BrushFromArgb(70, 31, 41, 55);
            Resources["TaskBackgroundBrush"] = BrushFromArgb(135, 55, 65, 81);
            return;
        }

        Resources["DayCellBackgroundBrush"] = mode switch
        {
            CalendarBackgroundMode.AcrylicBlue => BrushFromArgb(165, 239, 246, 255),
            CalendarBackgroundMode.AcrylicMint => BrushFromArgb(165, 236, 253, 245),
            CalendarBackgroundMode.FrostedGray => BrushFromArgb(155, 243, 244, 246),
            CalendarBackgroundMode.PaperLight => BrushFromArgb(180, 255, 251, 235),
            _ => BrushFromArgb(175, 255, 255, 255)
        };
        Resources["DayCellOutMonthBackgroundBrush"] = BrushFromArgb(92, 255, 255, 255);
        Resources["YearMonthBackgroundBrush"] = BrushFromArgb(145, 255, 255, 255);
        Resources["YearCellBackgroundBrush"] = BrushFromArgb(85, 255, 255, 255);
        Resources["TaskBackgroundBrush"] = mode switch
        {
            CalendarBackgroundMode.AcrylicBlue => BrushFromArgb(190, 219, 234, 254),
            CalendarBackgroundMode.AcrylicMint => BrushFromArgb(190, 209, 250, 229),
            CalendarBackgroundMode.PaperLight => BrushFromArgb(190, 254, 243, 199),
            _ => BrushFromArgb(186, 233, 247, 239)
        };
    }

    private static bool IsDarkMode(CalendarBackgroundMode mode)
    {
        return mode is CalendarBackgroundMode.FrostedDark or CalendarBackgroundMode.Graphite;
    }

    private static SolidColorBrush BrushFromArgb(byte a, byte r, byte g, byte b)
    {
        return new SolidColorBrush(Color.FromArgb(a, r, g, b));
    }

    private void ApplyCellScale()
    {
        CalendarBody.LayoutTransform = Transform.Identity;
    }

    private void QueueCellHeightSave()
    {
        _cellHeightSaveTimer.Stop();
        _cellHeightSaveTimer.Start();
    }

    private void ResizeGrip_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (_viewModel is null)
        {
            return;
        }

        if (Math.Abs(e.HorizontalChange) > 0.01)
        {
            Width = Math.Max(MinWidth, Width + e.HorizontalChange);
            if (_viewModel.Settings.ViewMode == CalendarViewMode.Year)
            {
                UpdateYearScrollLimit();
            }
        }

        if (Math.Abs(e.VerticalChange) > 0.01)
        {
            if (_viewModel.Settings.ViewMode == CalendarViewMode.Year)
            {
                Height = Math.Clamp(Height + e.VerticalChange, MinHeight, GetYearMaximumWindowHeight());
                UpdateYearScrollLimit();
            }
            else
            {
                var divisor = _viewModel.Settings.ViewMode == CalendarViewMode.Week ? 1.8 : 6.0;
                var nextCellHeight = Math.Clamp(_viewModel.Settings.CellHeight + e.VerticalChange / divisor, CellHeightSlider.Minimum, CellHeightSlider.Maximum);
                CellHeightSlider.Value = Math.Round(nextCellHeight, 0);
                QueueFitWindowToContent();
            }
        }

        SaveCurrentViewBounds();
        QueueCellHeightSave();
        e.Handled = true;
    }

    private void ApplyViewHeightPolicy()
    {
        if (_viewModel is null)
        {
            return;
        }

        if (_viewModel.Settings.ViewMode == CalendarViewMode.Year)
        {
            ClampYearWindowHeight();
            UpdateYearScrollLimit();
            return;
        }

        FitWindowToContent();
    }

    private void ClampYearWindowHeight()
    {
        if (_viewModel?.Settings.ViewMode != CalendarViewMode.Year)
        {
            return;
        }

        Height = Math.Min(Math.Max(MinHeight, Height), GetYearMaximumWindowHeight());
    }

    private double GetYearMaximumWindowHeight()
    {
        if (_viewModel is null)
        {
            return Math.Max(MinHeight, Height);
        }

        var toolbarHeight = ToolbarPanel.ActualHeight > 0 ? ToolbarPanel.ActualHeight : 30;
        var shellPadding = Shell.Padding.Top + Shell.Padding.Bottom;
        var shellBorder = Shell.BorderThickness.Top + Shell.BorderThickness.Bottom;
        var toolbarMargin = 6.0;
        var yearRows = 4.0;
        var monthCardOuterHeight = _viewModel.YearMonthHeight + 8.0;
        var resizeGripSpace = 24.0;
        var desiredHeight = shellPadding + shellBorder + toolbarHeight + toolbarMargin + yearRows * monthCardOuterHeight + resizeGripSpace + 2;
        var workAreaLimit = Math.Max(MinHeight, SystemParameters.WorkArea.Height);

        return Math.Max(MinHeight, Math.Min(desiredHeight, workAreaLimit));
    }

    private void UpdateYearScrollLimit()
    {
        if (_viewModel?.Settings.ViewMode != CalendarViewMode.Year)
        {
            return;
        }

        var toolbarHeight = ToolbarPanel.ActualHeight > 0 ? ToolbarPanel.ActualHeight : 30;
        var shellPadding = Shell.Padding.Top + Shell.Padding.Bottom;
        var shellBorder = Shell.BorderThickness.Top + Shell.BorderThickness.Bottom;
        var toolbarMargin = 6.0;
        var resizeGripSpace = 24.0;
        YearScrollViewer.MaxHeight = Math.Max(
            120,
            Height - shellPadding - shellBorder - toolbarHeight - toolbarMargin - resizeGripSpace);
    }

    private void FitWindowToContent()
    {
        if (_viewModel is null || _viewModel.Settings.ViewMode == CalendarViewMode.Year)
        {
            return;
        }

        if (_fitWindowToContentQueued)
        {
            return;
        }

        _fitWindowToContentQueued = true;
        Dispatcher.InvokeAsync(() =>
        {
            _fitWindowToContentQueued = false;
            FitWindowToContentNow();
        }, DispatcherPriority.Render);
    }

    private void QueueFitWindowToContent()
    {
        FitWindowToContent();
    }

    private void FitWindowToContentNow()
    {
        if (_viewModel is null || _viewModel.Settings.ViewMode == CalendarViewMode.Year)
        {
            return;
        }

        CalendarBody.UpdateLayout();
        Shell.Measure(new Size(Math.Max(MinWidth, Width), double.PositiveInfinity));
        var desiredHeight = Math.Ceiling(Shell.DesiredSize.Height) + 1;
        Height = Math.Max(MinHeight, desiredHeight);
    }

    private async Task RefreshHolidaysForVisibleYearAsync(bool force = false)
    {
        if (_viewModel is null)
        {
            return;
        }

        var year = _viewModel.SelectedDate.Year;
        if (!force && _loadedHolidayYear == year)
        {
            return;
        }

        var holidays = await _holidayService.LoadAndRefreshAsync(year);
        if (_viewModel is null)
        {
            return;
        }

        _loadedHolidayYear = year;
        _viewModel.SetHolidays(holidays);
        ApplyViewHeightPolicy();
    }

    private static bool IsInteractiveDragSource(object originalSource)
    {
        if (originalSource is not DependencyObject source)
        {
            return false;
        }

        if (FindParent<ButtonBase>(source) is not null ||
            FindParent<Slider>(source) is not null ||
            FindParent<ComboBox>(source) is not null ||
            FindParent<TextBox>(source) is not null ||
            FindParent<Thumb>(source) is not null ||
            FindParent<ScrollBar>(source) is not null)
        {
            return true;
        }

        return FindDataContext<DayCellViewModel>(source) is not null ||
               FindDataContext<TaskItemViewModel>(source) is not null ||
               FindDataContext<MonthSummaryViewModel>(source) is not null;
    }

    private static T? FindParent<T>(DependencyObject source)
        where T : DependencyObject
    {
        var current = source;
        while (current is not null)
        {
            if (current is T typed)
            {
                return typed;
            }

            current = VisualTreeHelper.GetParent(current);
        }

        return null;
    }

    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject source)
        where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(source); i++)
        {
            var child = VisualTreeHelper.GetChild(source, i);
            if (child is T typed)
            {
                yield return typed;
            }

            foreach (var descendant in FindVisualChildren<T>(child))
            {
                yield return descendant;
            }
        }
    }

    private static T? FindDataContext<T>(DependencyObject source)
        where T : class
    {
        var current = source;
        while (current is not null)
        {
            if (current is FrameworkElement element && element.DataContext is T dataContext)
            {
                return dataContext;
            }

            current = VisualTreeHelper.GetParent(current);
        }

        return null;
    }

    private async Task SaveAsync()
    {
        if (_viewModel is null)
        {
            return;
        }

        await _store.SaveAsync(_viewModel.Data);
    }
}
