using System;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MPAD;

sealed class DailyQuote : IDisposable
{
    internal sealed record Entry(DateTime Day, string Text, string Author);
    static readonly string CachePath=Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MPAD","daily-quote.json");
    readonly HttpClient http=new() { Timeout=TimeSpan.FromSeconds(8) };
    DateTimeOffset retryAfter;
    public Entry? Current { get; private set; }=ReadCache();

    public async Task<bool> Refresh(CancellationToken cancellation)
    {
        var now=DateTimeOffset.UtcNow;
        // The free endpoint can serve a cached response for an hour after midnight CST.
        var day=now.UtcDateTime.AddHours(-7).Date;
        if(Current?.Day>=day || now<retryAfter) return false;
        retryAfter=now.AddMinutes(15);
        try {
            using var stream=await http.GetStreamAsync("https://zenquotes.io/api/today",cancellation);
            using var data=await JsonDocument.ParseAsync(stream,cancellationToken:cancellation);
            var results=data.RootElement;
            if(results.ValueKind!=JsonValueKind.Array || results.GetArrayLength()==0) return false;
            var quote=results[0];
            if(quote.ValueKind!=JsonValueKind.Object || !quote.TryGetProperty("q",out var text) ||
                text.ValueKind!=JsonValueKind.String || !quote.TryGetProperty("a",out var author) ||
                author.ValueKind!=JsonValueKind.String) return false;
            var entry=new Entry(day,text.GetString()!.Trim(),author.GetString()!.Trim());
            if(!Valid(entry) || entry.Author.Equals("zenquotes.io",StringComparison.OrdinalIgnoreCase)) return false;
            Current=entry;
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(CachePath)!);
                File.WriteAllText(CachePath+".tmp",JsonSerializer.Serialize(entry));
                File.Move(CachePath+".tmp",CachePath,true);
            } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            return true;
        } catch (Exception ex) when (ex is HttpRequestException or JsonException or IOException or OperationCanceledException) {
            return false;
        }
    }

    static bool Valid(Entry? entry) =>
        entry is { Text.Length: >0 and <=2048, Author.Length: >0 and <=128 };

    static Entry? ReadCache()
    {
        try {
            var entry=JsonSerializer.Deserialize<Entry>(File.ReadAllText(CachePath));
            return Valid(entry)?entry:null;
        } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) {
            return null;
        }
    }

    public void Dispose() => http.Dispose();
}
