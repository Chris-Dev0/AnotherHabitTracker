using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using Avalonia.Media;
using AnotherHabitTracker.Models;
using AnotherHabitTracker.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AnotherHabitTracker.ViewModels;

public class HabitRow
{
    public Guid HabitId { get; }
    public string Name { get; }
    public string TodayStatus { get; }

    public HabitRow(Guid habitId, string name, string todayStatus)
    {
        HabitId = habitId;
        Name = name;
        TodayStatus = todayStatus;
    }
}

public class HistoryDayRow
{
    public DateOnly Date { get; }
    public string DateLabel { get; }
    public string DayName { get; }
    public string ShortDate { get; }
    public string Status { get; }
    public string ShortStatus { get; }
    public bool IsAvailable { get; }
    public IBrush TileBackground { get; }
    public ICommand ToggleCommand { get; }

    public HistoryDayRow(DateOnly date, string status, ICommand toggleCommand)
    {
        Date = date;
        DateLabel = date.ToString("ddd, yyyy-MM-dd");
        DayName = date.ToString("ddd");
        ShortDate = date.ToString("MMM d");
        Status = status;
        IsAvailable = !status.StartsWith("Not applicable", StringComparison.Ordinal);
        ShortStatus = !IsAvailable ? "N/A" : status == "Completed" ? "Done ✓" : "Not done";
        TileBackground = !IsAvailable
            ? new SolidColorBrush(Color.Parse("#ECEFEB"))
            : status == "Completed"
                ? new SolidColorBrush(Color.Parse("#DDF3E2"))
                : new SolidColorBrush(Color.Parse("#F5FAF6"));
        ToggleCommand = toggleCommand;
    }
}

public partial class MainViewModel : ViewModelBase
{
    private readonly JsonStorageService _storage;
    private HabitData _data = new();
    private bool _canSave = true;
    private Guid? _pendingDeleteHabitId;
    private DateOnly _displayedDate = DateOnly.FromDateTime(DateTime.Today);
    private bool _refreshingForDateChange;

    [ObservableProperty]
    private bool isAddHabitOpen;

    [ObservableProperty]
    private bool isDeleteConfirmationOpen;

    public string DeleteConfirmationMessage => _pendingDeleteHabitId is Guid id
        ? $"Delete \"{_data.Habits.FirstOrDefault(h => h.HabitId == id)?.Name}\"? This will also remove all its completion records."
        : "Delete the selected habit?";

    [ObservableProperty]
    private string newHabitName = "";

    [ObservableProperty]
    private string errorMessage = "";

    [ObservableProperty]
    private HabitRow? selectedHabit;

    [ObservableProperty]
    private HistoryDayRow? selectedHistoryDay;

    public ObservableCollection<HabitRow> HabitList { get; } = new();
    public ObservableCollection<HistoryDayRow> HistoryList { get; } = new();

    public string TodayLabel => $"Today: {DateTime.Today:yyyy-MM-dd}";

    public string HistoryHeading => SelectedHabit is null
        ? "Last 7 days — select a habit above"
        : $"Last 7 days — {SelectedHabit.Name}";

    public MainViewModel() : this(new JsonStorageService())
    {
    }
    public MainViewModel(JsonStorageService storage)
    {
        _storage = storage ?? throw new ArgumentNullException(nameof(storage));
        try
        {
            _data = _storage.Load();
            RefreshHabitList();
        }
        catch (Exception ex)
        {
            // Do not overwrite an existing JSON file if it could not be loaded.
            _canSave = false;
            ErrorMessage = $"Unable to load saved habits: {ex.Message}. The file was not changed.";
        }
    }

    partial void OnSelectedHabitChanged(HabitRow? value)
    {
        if (RefreshForDateChange()) return;

        RefreshHistoryList();
        OnPropertyChanged(nameof(HistoryHeading));
    }

    // Rebuild date-dependent rows when the local calendar date changes.
    // This check runs on window activation and at the start of user actions.
    public bool RefreshForDateChange()
    {
        if (_refreshingForDateChange) return false;

        DateOnly currentDate = DateOnly.FromDateTime(DateTime.Today);
        if (currentDate == _displayedDate) return false;

        Guid? selectedId = SelectedHabit?.HabitId;
        DateOnly? selectedDate = SelectedHistoryDay?.Date;
        _refreshingForDateChange = true;

        try
        {
            RefreshHabitList(selectedId, selectedDate);
        }
        finally
        {
            _refreshingForDateChange = false;
        }

        return true;
    }

    // Open the Add Habit dialog. The actual insert happens only after confirmation.
    [RelayCommand]
    private void OpenAddHabit()
    {
        RefreshForDateChange();
        NewHabitName = "";
        ErrorMessage = "";
        IsAddHabitOpen = true;

        // Keep the Add dialog usable for displaying the load/save guard message.
        CanSave();
    }

    [RelayCommand]
    private void AddHabit()
    {
        RefreshForDateChange();
        if (!CanSave()) return;

        string name = (NewHabitName ?? "").Trim();
        if (name.Length is < 1 or > 60)
        {
            ErrorMessage = "Habit name must be 1 to 60 characters.";
            return;
        }

        var candidate = CopyData();
        var habit = new Habit
        {
            HabitId = Guid.NewGuid(),
            Name = name,
            CreatedDate = DateOnly.FromDateTime(DateTime.Today)
        };
        candidate.Habits.Add(habit);

        // Keep the dialog open if saving fails; close it only after a successful save.
        if (SaveCandidate(candidate, habit.HabitId))
        {
            NewHabitName = "";
            ErrorMessage = "";
            IsAddHabitOpen = false;
        }
    }

    // Cancel a draft without creating or saving a habit.
    [RelayCommand]
    private void CancelAddHabit()
    {
        RefreshForDateChange();
        NewHabitName = "";
        ErrorMessage = "";
        IsAddHabitOpen = false;
    }

    // The Delete button opens a confirmation instead of deleting immediately.
    [RelayCommand]
    private void DeleteHabit()
    {
        RefreshForDateChange();
        if (!CanSave()) return;

        if (SelectedHabit is null)
        {
            ErrorMessage = "Please select a habit first.";
            return;
        }

        _pendingDeleteHabitId = SelectedHabit.HabitId;
        OnPropertyChanged(nameof(DeleteConfirmationMessage));
        ErrorMessage = "";
        IsDeleteConfirmationOpen = true;
    }

    [RelayCommand]
    private void CancelDeleteHabit()
    {
        RefreshForDateChange();
        IsDeleteConfirmationOpen = false;
        _pendingDeleteHabitId = null;
        OnPropertyChanged(nameof(DeleteConfirmationMessage));
    }

    [RelayCommand]
    private void ConfirmDeleteHabit()
    {
        RefreshForDateChange();
        if (!CanSave()) return;
        if (_pendingDeleteHabitId is not Guid habitId) return;

        var candidate = CopyData();
        if (!candidate.Habits.Any(h => h.HabitId == habitId))
        {
            ErrorMessage = "The selected habit no longer exists.";
            CancelDeleteHabit();
            return;
        }

        candidate.Habits.RemoveAll(h => h.HabitId == habitId);
        candidate.Completions.RemoveAll(c => c.HabitId == habitId);

        // Keep the dialog open if saving fails so the user can cancel safely.
        if (SaveCandidate(candidate))
            CancelDeleteHabit();
    }

    [RelayCommand]
    private void ToggleCompletion()
    {
        RefreshForDateChange();
        if (SelectedHabit is null)
        {
            ErrorMessage = "Please select a habit first.";
            return;
        }

        ToggleDate(SelectedHabit.HabitId, DateOnly.FromDateTime(DateTime.Today));
    }

    [RelayCommand]
    private void ToggleHistoryDay()
    {
        RefreshForDateChange();
        if (SelectedHabit is null)
        {
            ErrorMessage = "Please select a habit first.";
            return;
        }

        if (SelectedHistoryDay is null)
        {
            ErrorMessage = "Please select a date from the seven-day history.";
            return;
        }

        DateOnly selectedDate = SelectedHistoryDay.Date;
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);
        if (selectedDate > today || selectedDate < today.AddDays(-6))
        {
            ErrorMessage = "Only dates in the last seven days can be changed.";
            return;
        }

        ToggleDate(SelectedHabit.HabitId, selectedDate);
    }

    // Each seven-day card executes this command with its own date.
    [RelayCommand]
    private void ToggleDay(DateOnly date)
    {
        RefreshForDateChange();
        if (SelectedHabit is null)
        {
            ErrorMessage = "Please select a habit first.";
            return;
        }

        DateOnly today = DateOnly.FromDateTime(DateTime.Today);
        if (date > today || date < today.AddDays(-6))
        {
            ErrorMessage = "Only dates in the last seven days can be changed.";
            return;
        }

        ToggleDate(SelectedHabit.HabitId, date);
    }

    private void ToggleDate(Guid habitId, DateOnly date)
    {
        if (!CanSave()) return;

        Habit? habit = _data.Habits.FirstOrDefault(h => h.HabitId == habitId);
        if (habit is null || date < habit.CreatedDate)
        {
            ErrorMessage = "This habit did not exist on the selected date.";
            return;
        }

        var candidate = CopyData();
        Completion? existing = candidate.Completions.FirstOrDefault(c =>
            c.HabitId == habitId && c.Date == date);

        if (existing is null)
            candidate.Completions.Add(new Completion { HabitId = habitId, Date = date });
        else
            candidate.Completions.Remove(existing);

        SaveCandidate(candidate, habitId, date);
    }

    private HabitData CopyData() => new()
    {
        Habits = new List<Habit>(_data.Habits),
        Completions = new List<Completion>(_data.Completions)
    };

    private bool CanSave()
    {
        if (_canSave) return true;

        ErrorMessage = "Saved data could not be loaded. Close the app and check the JSON file before making changes.";
        return false;
    }

    private bool SaveCandidate(
        HabitData candidate,
        Guid? selectHabitId = null,
        DateOnly? selectHistoryDate = null)
    {
        try
        {
            _storage.Save(candidate);
            _data = candidate;
            RefreshHabitList(selectHabitId, selectHistoryDate);
            ErrorMessage = "";
            return true;
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Could not save changes: {ex.Message}";
            return false;
        }
    }

    private void RefreshHabitList(Guid? selectHabitId = null, DateOnly? selectHistoryDate = null)
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);
        _displayedDate = today;
        HabitList.Clear();

        foreach (Habit habit in _data.Habits)
        {
            string status = today < habit.CreatedDate
                ? "Not applicable"
                : _data.Completions.Any(c => c.HabitId == habit.HabitId && c.Date == today)
                    ? "Completed"
                    : "Not completed";

            HabitList.Add(new HabitRow(habit.HabitId, habit.Name, status));
        }

        SelectedHabit = selectHabitId is Guid id
            ? HabitList.FirstOrDefault(h => h.HabitId == id)
            : null;

        // Keep the date selected after changing its completion status.
        RefreshHistoryList(selectHistoryDate);
        OnPropertyChanged(nameof(TodayLabel));
        OnPropertyChanged(nameof(HistoryHeading));
    }

    private void RefreshHistoryList(DateOnly? selectDate = null)
    {
        HistoryList.Clear();
        SelectedHistoryDay = null;

        if (SelectedHabit is null) return;

        Habit? habit = _data.Habits.FirstOrDefault(h => h.HabitId == SelectedHabit.HabitId);
        if (habit is null) return;

        DateOnly today = DateOnly.FromDateTime(DateTime.Today);
        for (int daysAgo = 6; daysAgo >= 0; daysAgo--)
        {
            DateOnly date = today.AddDays(-daysAgo);
            string status = date < habit.CreatedDate
                ? "Not applicable (before creation)"
                : _data.Completions.Any(c => c.HabitId == habit.HabitId && c.Date == date)
                    ? "Completed"
                    : "Not completed";

            HistoryList.Add(new HistoryDayRow(date, status, ToggleDayCommand));
        }

        SelectedHistoryDay = selectDate is DateOnly wanted
            ? HistoryList.FirstOrDefault(d => d.Date == wanted)
            : null;
    }
}
