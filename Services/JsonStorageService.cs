using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using AnotherHabitTracker.Models;

namespace AnotherHabitTracker.Services;

public class JsonStorageService
{
    public string FilePath { get; }

    // Each application instance remembers the exact file version it last loaded/saved.
    // Null represents a data file that did not exist.
    private string? _lastKnownFingerprint;
    public JsonStorageService(string? filePath = null)
    {
        FilePath = filePath ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AnotherHabitTracker", "habits.json");
    }
    public HabitData Load()
    {
        // Use the same cross-process lock as Save, so the initial snapshot cannot
        // be taken in the middle of another instance's read-check-write operation.
        using FileStream guard = AcquireDataLock();

        if (!File.Exists(FilePath))
        {
            _lastKnownFingerprint = null;
            return new HabitData();
        }

        byte[] bytes = File.ReadAllBytes(FilePath);
        string json;
        using (var reader = new StreamReader(new MemoryStream(bytes),
                   System.Text.Encoding.UTF8, detectEncodingFromByteOrderMarks: true))
        {
            json = reader.ReadToEnd();
        }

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
        _lastKnownFingerprint = Fingerprint(bytes);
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

    private FileStream AcquireDataLock()
    {
        string directory = Path.GetDirectoryName(FilePath)!;
        Directory.CreateDirectory(directory);

        // Lock a separate file so the data file can still be replaced atomically.
        // FileShare.None also prevents two Habit Tracker processes from saving at once.
        return new FileStream(FilePath + ".lock", FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None);
    }

    private static string Fingerprint(byte[] bytes) =>
        Convert.ToHexString(SHA256.HashData(bytes));

    public void Save(HabitData data)
    {
        // Reject invalid candidate data before touching the existing saved file.
        Validate(data);

        using FileStream guard = AcquireDataLock();

        // Compare while still holding the lock; otherwise two instances could
        // both pass the comparison and overwrite each other's changes.
        string? diskFingerprint = File.Exists(FilePath)
            ? Fingerprint(File.ReadAllBytes(FilePath))
            : null;
        if (diskFingerprint != _lastKnownFingerprint)
        {
            throw new IOException(
                "Saved habits were changed by another window or process. " +
                "Your changes were not saved. Close and reopen this window to reload the latest data.");
        }

        string temporaryPath = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            byte[] bytes = System.Text.Encoding.UTF8.GetBytes(
                JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));
            File.WriteAllBytes(temporaryPath, bytes);
            File.Move(temporaryPath, FilePath, overwrite: true);
            // Update the expected version ONLY after replacement succeeds.
            _lastKnownFingerprint = Fingerprint(bytes);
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
