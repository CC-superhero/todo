using System.IO;
using System.Text.Json;

namespace TodoDeskWpf;

public static class TaskStorage
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private static string DataPath => Path.Combine(AppContext.BaseDirectory, "tasks-wpf.json");

    public static async Task<IReadOnlyList<TodoItem>> LoadAsync()
    {
        if (!File.Exists(DataPath))
        {
            return [];
        }

        try
        {
            await using FileStream stream = File.OpenRead(DataPath);
            var items = await JsonSerializer.DeserializeAsync<List<TodoItem>>(stream, JsonOptions);
            return items?.Select(NormalizeTask).ToList() ?? [];
        }
        catch
        {
            return [];
        }
    }

    public static async Task SaveAsync(IEnumerable<TodoItem> items)
    {
        await using FileStream stream = File.Create(DataPath);
        await JsonSerializer.SerializeAsync(stream, items.Select(NormalizeTask), JsonOptions);
    }

    private static TodoItem NormalizeTask(TodoItem item)
    {
        item.Category = item.Category switch
        {
            "work" => "work",
            "life" => "life",
            _ => "life",
        };
        return item;
    }
}
