using System.Collections.ObjectModel;

namespace DesktopCalendar.App.ViewModels;

public sealed class DayCellViewModel : ViewModelBase
{
    private bool _isAddingTask;
    private string _draftTitle = string.Empty;

    public DayCellViewModel(
        DateOnly date,
        bool isInCurrentMonth,
        bool isToday,
        IEnumerable<TaskItemViewModel> tasks,
        IEnumerable<DesktopCalendar.App.Models.ChinaHoliday> holidays)
    {
        Date = date;
        IsInCurrentMonth = isInCurrentMonth;
        IsToday = isToday;
        Tasks = new ObservableCollection<TaskItemViewModel>(tasks);
        Holidays = new ObservableCollection<DesktopCalendar.App.Models.ChinaHoliday>(holidays);
    }

    public DateOnly Date { get; }
    public bool IsInCurrentMonth { get; }
    public bool IsToday { get; }
    public ObservableCollection<TaskItemViewModel> Tasks { get; }
    public ObservableCollection<DesktopCalendar.App.Models.ChinaHoliday> Holidays { get; }
    public string DayNumber => Date.Day.ToString();
    public string Header => $"{Date:MM月dd日}";
    public int CompletedCount => Tasks.Count(task => task.IsCompleted);
    public int OpenCount => Tasks.Count(task => !task.IsCompleted);
    public bool HasHolidays => Holidays.Count > 0;
    public string FirstHolidayBadge => Holidays.FirstOrDefault()?.YearBadgeText ?? string.Empty;

    public bool IsAddingTask
    {
        get => _isAddingTask;
        set => SetProperty(ref _isAddingTask, value);
    }

    public string DraftTitle
    {
        get => _draftTitle;
        set => SetProperty(ref _draftTitle, value);
    }

    public void BeginAdd()
    {
        DraftTitle = string.Empty;
        IsAddingTask = true;
    }

    public void CancelAdd()
    {
        DraftTitle = string.Empty;
        IsAddingTask = false;
    }
}
