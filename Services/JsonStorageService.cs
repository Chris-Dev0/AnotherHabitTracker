using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using AnotherHabitTracker.Models;

namespace AnotherHabitTracker.Services;

public class JsonStorageService
{
    public string FilePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AnotherHabitTracker", "habits.json");

    public HabitData Load()
    {
        if (!File.Exists(FilePath))
            return new HabitData();

        string json = File.ReadAllText(FilePath);

        // A syntactically valid object like {} must NOT be treated as a new empty dataset.
        // Otherwise a future save could silently replace an incomplete existing file.
        using (JsonDocument document = JsonDocument.Parse(json))
        {
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("Habits", out JsonElement habits) ||
                habits.ValueKind != JsonValueKind.Array ||
                !root.TryGetProperty("Completions", out JsonElement completions) ||
                completions.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidDataException(
                    "The saved JSON file is missing required Habits or Completions arrays.");
            }
        }

        var data = JsonSerializer.Deserialize<HabitData>(json)
                   ?? throw new InvalidDataException("The JSON file is empty or invalid.");
        Validate(data);
        return data;
    }

    private static void Validate(HabitData data)
    {
        if (data.Habits is null || data.Completions is null ||
            data.Habits.Any(h => h is null || h.HabitId == Guid.Empty ||
                h.CreatedDate == default ||
                string.IsNullOrWhiteSpace(h.Name) || h.Name.Trim().Length > 60) ||
            data.Habits.Select(h => h.HabitId).Distinct().Count() != data.Habits.Count ||
            data.Completions.Any(c => c is null || c.Date == default ||
                !data.Habits.Any(h => h.HabitId == c.HabitId && c.Date >= h.CreatedDate)) ||
            data.Completions.Select(c => (c.HabitId, c.Date)).Distinct().Count() != data.Completions.Count)
        {
            throw new InvalidDataException("Saved habit data failed validation.");
        }
    }

    public void Save(HabitData data)
    {
        // Reject invalid candidate data before touching the existing saved file.
        Validate(data);

        string directory = Path.GetDirectoryName(FilePath)!;
        Directory.CreateDirectory(directory);

        // Write a separate temporary file before replacing the old one.
        string temporaryPath = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            string json = JsonSerializer.Serialize(data, new JsonSerializerOptions
            {
                WriteIndented = true
            });
            File.WriteAllText(temporaryPath, json);
            File.Move(temporaryPath, FilePath, overwrite: true);
        }
        finally
        {
            try
            {
                if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
            }
            catch (IOException) { /* Cleanup is best effort. */ }
            catch (UnauthorizedAccessException) { /* Cleanup is best effort. */ }
        }
    }
}
