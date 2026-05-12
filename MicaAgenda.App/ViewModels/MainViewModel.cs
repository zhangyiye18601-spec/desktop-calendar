using System.Collections.ObjectModel;
using DesktopCalendar.App.Models;
using DesktopCalendar.App.Services;

namespace DesktopCalendar.App.ViewModels;

public sealed class MainViewModel : ViewModelBase
{
    private readonly CalendarData _data;
    private readonly Func<DateTimeOffset> _nowProvider;
    private List<ChinaHoliday> _holidays;
    private DateOnly _selectedDate;
    private DateOnly _today;

    public MainViewModel(
        CalendarData data,
        Func<DateTimeOffset>? nowProvider = null,
        IEnumerable<ChinaHoliday>? holidays = null)
    {
        _data = data;
        _nowProvider = nowProvider ?? (() => DateTimeOffset.Now);
        _holidays = holidays?.ToList() ?? [];
        _today = DateOnly.FromDateTime(_nowProvider().LocalDateTime);
        _selectedDate = _today;
        VisibleDays = [];
        YearMonths = [];
        SetYearCommand = new RelayCommand(_ => SetViewMode(CalendarViewMode.Year));
        SetMonthCommand = new RelayCommand(_ => SetViewMode(CalendarViewMode.Month));
        SetWeekCommand = new RelayCommand(_ => SetViewMode(CalendarViewMode.Week));
        PreviousCommand = new RelayCommand(_ => MovePrevious());
        NextCommand = new RelayCommand(_ => MoveNext());
        TodayCommand = new RelayCommand(_ => GoToday());
        RebuildCalendar();
    }

    public CalendarData Data => _data;
    public CalendarSettings Settings => _data.Settings;
    public ObservableCollection<DayCellViewModel> VisibleDays { get; }
    public ObservableCollection<MonthSummaryViewModel> YearMonths { get; }
    public RelayCommand SetYearCommand { get; }
    public RelayCommand SetMonthCommand { get; }
    public RelayCommand SetWeekCommand { get; }
    public RelayCommand PreviousCommand { get; }
    public RelayCommand NextCommand { get; }
    public RelayCommand TodayCommand { get; }

    public DateOnly SelectedDate
    {
        get => _selectedDate;
        set
        {
            if (SetProperty(ref _selectedDate, value))
            {
                RebuildCalendar();
            }
        }
    }

    public DateOnly Today
    {
        get => _today;
        private set => SetProperty(ref _today, value);
    }

    public string Title => Settings.ViewMode switch
    {
        CalendarViewMode.Year => $"{SelectedDate.Year}年",
        CalendarViewMode.Week => $"{GetWeekStart(SelectedDate):MM月dd日} - {GetWeekStart(SelectedDate).AddDays(6):MM月dd日}",
        _ => $"{SelectedDate:yyyy年M月}"
    };

    public string ClockText => _nowProvider().LocalDateTime.ToString("yyyy-MM-dd HH:mm");
    public double MonthCellHeight => Math.Clamp(Settings.CellHeight, 48, 150);
    public double WeekCellHeight => Math.Clamp(Settings.CellHeight * 1.8, 88, 280);
    public double YearCellHeight => Math.Clamp(Settings.CellHeight * 0.38, 22, 58);
    public double YearMonthHeight => Math.Clamp(Settings.CellHeight * 2.85, 150, 360);
    public double CurrentDayCellHeight => Settings.ViewMode == CalendarViewMode.Week ? WeekCellHeight : MonthCellHeight;

    public void RefreshClock()
    {
        Today = DateOnly.FromDateTime(_nowProvider().LocalDateTime);
        OnPropertyChanged(nameof(ClockText));
        RebuildCalendar();
    }

    public CalendarTask AddTask(DateOnly date, string title)
    {
        var task = new CalendarTask
        {
            Date = date,
            Title = title.Trim(),
            CreatedAt = _nowProvider()
        };
        _data.Tasks.Add(task);
        RebuildCalendar();
        return task;
    }

    public void RenameTask(Guid taskId, string title)
    {
        var task = FindTask(taskId);
        if (task is null)
        {
            return;
        }

        task.Title = title.Trim();
        RebuildCalendar();
    }

    public void ToggleTaskCompletion(Guid taskId)
    {
        var task = FindTask(taskId);
        if (task is null)
        {
            return;
        }

        if (task.IsCompleted)
        {
            task.MarkIncomplete();
        }
        else
        {
            task.MarkCompleted(_nowProvider());
        }

        RebuildCalendar();
    }

    public void ToggleTaskImportance(Guid taskId)
    {
        var task = FindTask(taskId);
        if (task is null)
        {
            return;
        }

        task.IsImportant = !task.IsImportant;
        RebuildCalendar();
    }

    public void DeleteTask(Guid taskId)
    {
        var task = FindTask(taskId);
        if (task is null)
        {
            return;
        }

        _data.Tasks.Remove(task);
        RebuildCalendar();
    }

    public void SetViewMode(CalendarViewMode viewMode)
    {
        if (Settings.ViewMode == viewMode)
        {
            return;
        }

        Settings.ViewMode = viewMode;
        OnPropertyChanged(nameof(Settings));
        RebuildCalendar();
    }

    public void MovePrevious()
    {
        SelectedDate = Settings.ViewMode switch
        {
            CalendarViewMode.Year => SelectedDate.AddYears(-1),
            CalendarViewMode.Week => SelectedDate.AddDays(-7),
            _ => SelectedDate.AddMonths(-1)
        };
    }

    public void MoveNext()
    {
        SelectedDate = Settings.ViewMode switch
        {
            CalendarViewMode.Year => SelectedDate.AddYears(1),
            CalendarViewMode.Week => SelectedDate.AddDays(7),
            _ => SelectedDate.AddMonths(1)
        };
    }

    public void GoToday()
    {
        SelectedDate = Today;
    }

    public void SetHolidays(IEnumerable<ChinaHoliday> holidays)
    {
        _holidays = holidays.ToList();
        RebuildCalendar();
    }

    public void RefreshHeightProperties()
    {
        OnPropertyChanged(nameof(MonthCellHeight));
        OnPropertyChanged(nameof(WeekCellHeight));
        OnPropertyChanged(nameof(YearCellHeight));
        OnPropertyChanged(nameof(YearMonthHeight));
        OnPropertyChanged(nameof(CurrentDayCellHeight));
    }

    public void RebuildCalendar()
    {
        VisibleDays.Clear();
        YearMonths.Clear();

        if (Settings.ViewMode == CalendarViewMode.Year)
        {
            for (var month = 1; month <= 12; month++)
            {
                var days = CalendarService.BuildMonth(new DateOnly(SelectedDate.Year, month, 1), Today)
                    .Select(CreateDayCell)
                    .ToList();
                YearMonths.Add(new MonthSummaryViewModel(month, days));
            }
        }
        else
        {
            var days = Settings.ViewMode == CalendarViewMode.Week
                ? CalendarService.BuildWeek(SelectedDate, Today)
                : CalendarService.BuildMonth(SelectedDate, Today);

            foreach (var day in days.Select(CreateDayCell))
            {
                VisibleDays.Add(day);
            }
        }

        OnPropertyChanged(nameof(Title));
        RefreshHeightProperties();
    }

    private DayCellViewModel CreateDayCell(CalendarDay day)
    {
        var tasks = _data.Tasks
            .Where(task => task.Date == day.Date)
            .OrderByDescending(task => task.IsImportant)
            .ThenBy(task => task.IsCompleted)
            .ThenBy(task => task.CreatedAt)
            .Select(task => new TaskItemViewModel(task));
        var holidays = _holidays
            .Where(holiday => holiday.Date == day.Date)
            .OrderBy(holiday => holiday.IsMakeupWorkday)
            .ThenBy(holiday => holiday.Name);

        return new DayCellViewModel(day.Date, day.IsInCurrentMonth, day.IsToday, tasks, holidays);
    }

    private CalendarTask? FindTask(Guid taskId)
    {
        return _data.Tasks.FirstOrDefault(task => task.Id == taskId);
    }

    private static DateOnly GetWeekStart(DateOnly date)
    {
        return date.AddDays(-(int)date.DayOfWeek);
    }
}
