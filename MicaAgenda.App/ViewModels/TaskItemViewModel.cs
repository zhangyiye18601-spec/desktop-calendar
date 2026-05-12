using DesktopCalendar.App.Models;

namespace DesktopCalendar.App.ViewModels;

public sealed class TaskItemViewModel : ViewModelBase
{
    private readonly CalendarTask _task;
    private bool _isEditing;
    private string _editTitle;

    public TaskItemViewModel(CalendarTask task)
    {
        _task = task;
        _editTitle = task.Title;
    }

    public Guid Id => _task.Id;
    public DateOnly Date => _task.Date;

    public string Title
    {
        get => _task.Title;
        set
        {
            if (_task.Title == value)
            {
                return;
            }

            _task.Title = value;
            OnPropertyChanged();
        }
    }

    public bool IsCompleted => _task.IsCompleted;
    public bool IsImportant => _task.IsImportant;
    public CalendarTask Model => _task;

    public bool IsEditing
    {
        get => _isEditing;
        set => SetProperty(ref _isEditing, value);
    }

    public string EditTitle
    {
        get => _editTitle;
        set => SetProperty(ref _editTitle, value);
    }

    public void BeginEdit()
    {
        EditTitle = Title;
        IsEditing = true;
    }

    public void CancelEdit()
    {
        EditTitle = Title;
        IsEditing = false;
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(IsCompleted));
        OnPropertyChanged(nameof(IsImportant));
        OnPropertyChanged(nameof(IsEditing));
        OnPropertyChanged(nameof(EditTitle));
    }
}
