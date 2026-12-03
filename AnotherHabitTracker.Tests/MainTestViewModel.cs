using System;
using System.IO;
using System.Linq;
using AnotherHabitTracker.Models;
using AnotherHabitTracker.Services;
using AnotherHabitTracker.ViewModels;
using Xunit;

namespace AnotherHabitTracker.Tests;
/// <summary>
/// AVALONIA TESTING DOCS: https://docs.avaloniaui.net/docs/testing/headless-xunit
/// https://docs.avaloniaui.net/docs/testing/
/// </summary>
public class MainViewModelTests
{
    private const string ValidationMessage =
        "Habit name must be 1 to 60 characters.";

    private const string SelectionMessage =
        "Please select a habit first.";

    [Fact]
    public void TC01_AddValidHabit_TrimsNameAndStartsNotCompleted()
    {
        using var testData = new TestDataFile();
        MainViewModel viewModel = testData.CreateViewModel();

        AddThroughDialog(viewModel, " Exercise ");

        var habit = Assert.Single(viewModel.HabitList);

        Assert.Equal("Exercise", habit.Name);
        Assert.Equal("Not completed", habit.TodayStatus);
        Assert.Empty(viewModel.NewHabitName);
        Assert.False(viewModel.IsAddHabitOpen);
        Assert.Empty(viewModel.ErrorMessage);

        Habit savedHabit = Assert.Single(testData.ReadData().Habits);

        Assert.Equal("Exercise", savedHabit.Name);
        Assert.NotEqual(Guid.Empty, savedHabit.HabitId);
        Assert.Equal(
            DateOnly.FromDateTime(DateTime.Today),
            savedHabit.CreatedDate);
    }

    [Fact]
    public void TC02_RejectsEmptyAndWhitespaceOnlyNames()
    {
        using var testData = new TestDataFile();
        MainViewModel viewModel = testData.CreateViewModel();

        viewModel.OpenAddHabitCommand.Execute(null);
        viewModel.AddHabitCommand.Execute(null);

        Assert.Equal(ValidationMessage, viewModel.ErrorMessage);
        Assert.Empty(viewModel.HabitList);
        Assert.True(viewModel.IsAddHabitOpen);

        viewModel.NewHabitName = "     \t  ";
        viewModel.AddHabitCommand.Execute(null);

        Assert.Equal(ValidationMessage, viewModel.ErrorMessage);
        Assert.Empty(viewModel.HabitList);
        Assert.False(File.Exists(testData.FilePath));
    }

    [Fact]
    public void TC03_RejectsNameLongerThanSixtyCharacters()
    {
        using var testData = new TestDataFile();
        MainViewModel viewModel = testData.CreateViewModel();

        string tooLongName = new('X', 61);

        AddThroughDialog(viewModel, tooLongName);

        Assert.Equal(ValidationMessage, viewModel.ErrorMessage);
        Assert.Empty(viewModel.HabitList);
        Assert.True(viewModel.IsAddHabitOpen);
        Assert.False(File.Exists(testData.FilePath));
    }

    [Fact]
    public void TC04_AllowsDuplicateNamesWithDifferentHabitIds()
    {
        using var testData = new TestDataFile();
        MainViewModel viewModel = testData.CreateViewModel();

        AddThroughDialog(viewModel, "Exercise");
        AddThroughDialog(viewModel, "Exercise");

        Assert.Equal(2, viewModel.HabitList.Count);

        Assert.All(
            viewModel.HabitList,
            habit => Assert.Equal("Exercise", habit.Name));

        Assert.NotEqual(
            viewModel.HabitList[0].HabitId,
            viewModel.HabitList[1].HabitId);

        Assert.DoesNotContain(
            viewModel.HabitList,
            habit => habit.HabitId == Guid.Empty);

        HabitData savedData = testData.ReadData();

        Assert.Equal(2, savedData.Habits.Count);

        Assert.All(
            savedData.Habits,
            habit => Assert.Equal("Exercise", habit.Name));

        Assert.Equal(
            2,
            savedData.Habits
                .Select(habit => habit.HabitId)
                .Distinct()
                .Count());
    }

    [Fact]
    public void TC05_CompleteAndDeleteRequireASelection()
    {
        using var testData = new TestDataFile();

        MainViewModel creator = testData.CreateViewModel();
        AddThroughDialog(creator, "Exercise");

        string originalJson = File.ReadAllText(testData.FilePath);

        MainViewModel restartedViewModel = testData.CreateViewModel();

        Assert.Single(restartedViewModel.HabitList);
        Assert.Null(restartedViewModel.SelectedHabit);

        restartedViewModel.ToggleCompletionCommand.Execute(null);

        Assert.Equal(
            SelectionMessage,
            restartedViewModel.ErrorMessage);

        restartedViewModel.DeleteHabitCommand.Execute(null);

        Assert.Equal(
            SelectionMessage,
            restartedViewModel.ErrorMessage);

        Assert.False(restartedViewModel.IsDeleteConfirmationOpen);

        Assert.Equal(
            originalJson,
            File.ReadAllText(testData.FilePath));

        HabitData savedData = testData.ReadData();

        Assert.Single(savedData.Habits);
        Assert.Empty(savedData.Completions);
    }

    [Fact]
    public void TC06_ToggleCompletionAddsThenRemovesTodaysRecord()
    {
        using var testData = new TestDataFile();
        MainViewModel viewModel = testData.CreateViewModel();

        AddThroughDialog(viewModel, "Exercise");

        Guid habitId = Assert.Single(viewModel.HabitList).HabitId;

        viewModel.ToggleCompletionCommand.Execute(null);

        Assert.Equal(
            "Completed",
            Assert.Single(viewModel.HabitList).TodayStatus);

        Completion completion =
            Assert.Single(testData.ReadData().Completions);

        Assert.Equal(habitId, completion.HabitId);

        Assert.Equal(
            DateOnly.FromDateTime(DateTime.Today),
            completion.Date);

        viewModel.ToggleCompletionCommand.Execute(null);

        Assert.Equal(
            "Not completed",
            Assert.Single(viewModel.HabitList).TodayStatus);

        Assert.Empty(testData.ReadData().Completions);
    }

    [Fact]
    public void TC07_DeleteSelectedHabitRemovesHabitAndItsCompletionRecords()
    {
        using var testData = new TestDataFile();
        MainViewModel viewModel = testData.CreateViewModel();

        AddThroughDialog(viewModel, "Exercise");

        viewModel.ToggleCompletionCommand.Execute(null);

        Assert.Single(testData.ReadData().Completions);

        // The current UI requires confirmation.
        viewModel.DeleteHabitCommand.Execute(null);

        Assert.True(viewModel.IsDeleteConfirmationOpen);
        Assert.Contains(
            "Exercise",
            viewModel.DeleteConfirmationMessage);

        viewModel.ConfirmDeleteHabitCommand.Execute(null);

        Assert.Empty(viewModel.HabitList);
        Assert.False(viewModel.IsDeleteConfirmationOpen);

        HabitData savedData = testData.ReadData();

        Assert.Empty(savedData.Habits);
        Assert.Empty(savedData.Completions);

        MainViewModel afterRestart = testData.CreateViewModel();

        Assert.Empty(afterRestart.HabitList);
    }

    [Fact]
    public void TC08_RestartRestoresHabitAndTodaysCompletion()
    {
        using var testData = new TestDataFile();

        MainViewModel firstInstance = testData.CreateViewModel();

        AddThroughDialog(firstInstance, "Read Books");

        firstInstance.ToggleCompletionCommand.Execute(null);

        Assert.Equal(
            "Completed",
            Assert.Single(firstInstance.HabitList).TodayStatus);

        // A new view-model simulates closing and reopening the app.
        MainViewModel reopenedInstance = testData.CreateViewModel();

        var restoredHabit = Assert.Single(reopenedInstance.HabitList);

        Assert.Equal("Read Books", restoredHabit.Name);
        Assert.Equal("Completed", restoredHabit.TodayStatus);
        Assert.Null(reopenedInstance.SelectedHabit);
    }

    [Fact]
    public void TC09_MissingDataFileStartsEmptyAndCanSaveANewHabit()
    {
        using var testData = new TestDataFile();

        Assert.False(File.Exists(testData.FilePath));

        MainViewModel viewModel = testData.CreateViewModel();

        Assert.Empty(viewModel.HabitList);
        Assert.Empty(viewModel.ErrorMessage);
        Assert.False(File.Exists(testData.FilePath));

        AddThroughDialog(viewModel, "Test Habit");

        Assert.Equal("Test Habit", Assert.Single(viewModel.HabitList).Name);

        Assert.True(File.Exists(testData.FilePath));

        Assert.Equal(
            "Test Habit",
            Assert.Single(testData.ReadData().Habits).Name);
    }

    private static void AddThroughDialog(
        MainViewModel viewModel,
        string name)
    {
        viewModel.OpenAddHabitCommand.Execute(null);
        viewModel.NewHabitName = name;
        viewModel.AddHabitCommand.Execute(null);
    }

    private sealed class TestDataFile : IDisposable
    {
        private readonly string _directory = Path.Combine(
            Path.GetTempPath(),
            "AnotherHabitTracker.Tests",
            Guid.NewGuid().ToString("N"));

        public string FilePath =>
            Path.Combine(_directory, "habits.json");

        public MainViewModel CreateViewModel() =>
            new(new JsonStorageService(FilePath));

        public HabitData ReadData() =>
            new JsonStorageService(FilePath).Load();

        public void Dispose()
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, recursive: true);
            }
        }
    }
}