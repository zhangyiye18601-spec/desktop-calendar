using DesktopCalendar.App.Models;
using DesktopCalendar.App.ViewModels;

namespace DesktopCalendar.Tests;

public sealed class MainViewModelTests
{
    [Fact]
    public void AddTask_CreatesTaskForSelectedDateAndRefreshesDayCell()
    {
        var data = new CalendarData();
        var viewModel = new MainViewModel(data, () => new DateTimeOffset(2026, 5, 10, 9, 0, 0, TimeSpan.Zero));

        viewModel.AddTask(new DateOnly(2026, 5, 12), "准备组会汇报");

        var task = Assert.Single(data.Tasks);
        Assert.Equal(new DateOnly(2026, 5, 12), task.Date);
        Assert.Equal("准备组会汇报", task.Title);
        Assert.False(task.IsCompleted);
        Assert.Contains(viewModel.VisibleDays, day => day.Date == task.Date && day.Tasks.Any(item => item.Title == task.Title));
    }

    [Fact]
    public void ToggleTaskCompletion_UpdatesTaskAndDisplayState()
    {
        var task = new CalendarTask
        {
            Id = Guid.Parse("bfec2669-e98e-482c-a57f-9a171ddf7261"),
            Date = new DateOnly(2026, 5, 10),
            Title = "检查模拟结果",
            CreatedAt = new DateTimeOffset(2026, 5, 10, 9, 0, 0, TimeSpan.Zero)
        };
        var data = new CalendarData { Tasks = [task] };
        var viewModel = new MainViewModel(data, () => new DateTimeOffset(2026, 5, 10, 17, 0, 0, TimeSpan.Zero));

        viewModel.ToggleTaskCompletion(task.Id);

        Assert.True(task.IsCompleted);
        Assert.Equal(new DateTimeOffset(2026, 5, 10, 17, 0, 0, TimeSpan.Zero), task.CompletedAt);
        Assert.True(viewModel.VisibleDays.SelectMany(day => day.Tasks).Single(item => item.Id == task.Id).IsCompleted);

        viewModel.ToggleTaskCompletion(task.Id);

        Assert.False(task.IsCompleted);
        Assert.Null(task.CompletedAt);
    }

    [Fact]
    public void ToggleTaskImportance_UpdatesOnlyTheSelectedTask()
    {
        var first = new CalendarTask
        {
            Id = Guid.Parse("f51f8a5c-2a2a-4310-8d18-c1182051d695"),
            Date = new DateOnly(2026, 5, 10),
            Title = "重要任务",
            CreatedAt = new DateTimeOffset(2026, 5, 10, 9, 0, 0, TimeSpan.Zero)
        };
        var second = new CalendarTask
        {
            Id = Guid.Parse("8c0d74e6-0fc4-48a7-8780-16d144c89e89"),
            Date = new DateOnly(2026, 5, 10),
            Title = "普通任务",
            CreatedAt = new DateTimeOffset(2026, 5, 10, 10, 0, 0, TimeSpan.Zero)
        };
        var data = new CalendarData { Tasks = [first, second] };
        var viewModel = new MainViewModel(data, () => new DateTimeOffset(2026, 5, 10, 17, 0, 0, TimeSpan.Zero));

        viewModel.ToggleTaskImportance(first.Id);

        Assert.True(first.IsImportant);
        Assert.False(second.IsImportant);
        Assert.True(viewModel.VisibleDays.SelectMany(day => day.Tasks).Single(item => item.Id == first.Id).IsImportant);
        Assert.False(viewModel.VisibleDays.SelectMany(day => day.Tasks).Single(item => item.Id == second.Id).IsImportant);
    }

    [Fact]
    public void SetViewMode_RebuildsVisibleCalendar()
    {
        var data = new CalendarData();
        var viewModel = new MainViewModel(data, () => new DateTimeOffset(2026, 5, 10, 9, 0, 0, TimeSpan.Zero));

        viewModel.SetViewMode(CalendarViewMode.Week);

        Assert.Equal(CalendarViewMode.Week, data.Settings.ViewMode);
        Assert.Equal(7, viewModel.VisibleDays.Count);

        viewModel.SetViewMode(CalendarViewMode.Year);

        Assert.Equal(CalendarViewMode.Year, data.Settings.ViewMode);
        Assert.Equal(12, viewModel.YearMonths.Count);
    }

    [Fact]
    public void RefreshHeightProperties_DoesNotRebuildVisibleDayCells()
    {
        var data = new CalendarData
        {
            Settings = new CalendarSettings
            {
                CellHeight = 74
            }
        };
        var viewModel = new MainViewModel(data, () => new DateTimeOffset(2026, 5, 10, 9, 0, 0, TimeSpan.Zero));
        var firstDay = viewModel.VisibleDays[0];
        var originalCount = viewModel.VisibleDays.Count;

        data.Settings.CellHeight = 120;
        viewModel.RefreshHeightProperties();

        Assert.Equal(originalCount, viewModel.VisibleDays.Count);
        Assert.Same(firstDay, viewModel.VisibleDays[0]);
        Assert.Equal(120, viewModel.MonthCellHeight);
        Assert.Equal(216, viewModel.WeekCellHeight);
        Assert.Equal(45.6, viewModel.YearCellHeight, 1);
    }

    [Fact]
    public void RenameTask_UpdatesExistingTaskWithoutAddingAnotherTask()
    {
        var task = new CalendarTask
        {
            Id = Guid.Parse("75df4319-6154-4f34-b340-371e35b68e79"),
            Date = new DateOnly(2026, 5, 10),
            Title = "旧任务",
            CreatedAt = new DateTimeOffset(2026, 5, 10, 9, 0, 0, TimeSpan.Zero)
        };
        var data = new CalendarData { Tasks = [task] };
        var viewModel = new MainViewModel(data, () => new DateTimeOffset(2026, 5, 10, 10, 0, 0, TimeSpan.Zero));

        viewModel.RenameTask(task.Id, "新任务");

        var renamed = Assert.Single(data.Tasks);
        Assert.Equal(task.Id, renamed.Id);
        Assert.Equal("新任务", renamed.Title);
        Assert.Single(viewModel.VisibleDays.SelectMany(day => day.Tasks), item => item.Id == task.Id);
        Assert.Equal("新任务", viewModel.VisibleDays.SelectMany(day => day.Tasks).Single(item => item.Id == task.Id).Title);
    }

    [Fact]
    public void DeleteTask_RemovesOnlyTheSelectedTask()
    {
        var first = new CalendarTask
        {
            Id = Guid.Parse("cf74813b-8769-4823-b91f-2b1da8fdd85f"),
            Date = new DateOnly(2026, 5, 3),
            Title = "要删除",
            CreatedAt = new DateTimeOffset(2026, 5, 3, 9, 0, 0, TimeSpan.Zero)
        };
        var second = new CalendarTask
        {
            Id = Guid.Parse("9d4021a9-d8b9-4743-a04d-566dfaa25f89"),
            Date = new DateOnly(2026, 5, 3),
            Title = "保留",
            CreatedAt = new DateTimeOffset(2026, 5, 3, 10, 0, 0, TimeSpan.Zero)
        };
        var data = new CalendarData { Tasks = [first, second] };
        var viewModel = new MainViewModel(data, () => new DateTimeOffset(2026, 5, 3, 11, 0, 0, TimeSpan.Zero));

        viewModel.DeleteTask(first.Id);

        var remaining = Assert.Single(data.Tasks);
        Assert.Equal(second.Id, remaining.Id);
        Assert.DoesNotContain(viewModel.VisibleDays.SelectMany(day => day.Tasks), task => task.Id == first.Id);
        Assert.Contains(viewModel.VisibleDays.SelectMany(day => day.Tasks), task => task.Id == second.Id);
    }

    [Fact]
    public void Holidays_AppearOnMatchingDayCells()
    {
        var holidays = new[]
        {
            new ChinaHoliday
            {
                Date = new DateOnly(2026, 5, 1),
                Name = "劳动节",
                IsHoliday = true,
                Source = "test",
                UpdatedAt = new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero)
            },
            new ChinaHoliday
            {
                Date = new DateOnly(2026, 5, 9),
                Name = "劳动节后补班",
                IsHoliday = false,
                IsMakeupWorkday = true,
                Source = "test",
                UpdatedAt = new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero)
            }
        };
        var viewModel = new MainViewModel(
            new CalendarData(),
            () => new DateTimeOffset(2026, 5, 10, 9, 0, 0, TimeSpan.Zero),
            holidays);

        var laborDay = viewModel.VisibleDays.Single(day => day.Date == new DateOnly(2026, 5, 1));
        var makeupDay = viewModel.VisibleDays.Single(day => day.Date == new DateOnly(2026, 5, 9));

        Assert.Equal("休 劳动节", Assert.Single(laborDay.Holidays).BadgeText);
        Assert.Equal("班 劳动节后补班", Assert.Single(makeupDay.Holidays).BadgeText);
    }
}
