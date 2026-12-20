using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MPAD;

sealed class DiscordRoster(string token, string guild) : IDisposable
{
    readonly CancellationTokenSource stop = new();
    readonly object gate = new();
    readonly Dictionary<string, Entry> members = new();
    public string Guild => guild;
    public string Token => token;
    internal sealed record Entry(string Id, string Channel, string Name, string Avatar);

    public void Start() => _ = Task.Run(() => Run(stop.Token));
    public Entry[] InChannel(string channel, string user)
    {
        lock (gate) return members.Values.Where(m => m.Channel == channel)
            .OrderBy(m => m.Id != user).ThenBy(m => m.Id, StringComparer.Ordinal).ToArray();
    }

    async Task Run(CancellationToken ct)
    {
        int delay = 10;
        while (!ct.IsCancellationRequested)
        {
            var started = DateTimeOffset.UtcNow;
            using var session = CancellationTokenSource.CreateLinkedTokenSource(ct);
            using var socket = new ClientWebSocket();
            try { await Listen(socket, session); }
            catch (Exception ex) when (ex is WebSocketException or IOException or JsonException or OperationCanceledException or InvalidOperationException or System.Net.Http.HttpRequestException) { }
            finally
            {
                session.Cancel();
                lock (gate) members.Clear();
            }
            if ((int?)socket.CloseStatus is 4004 or 4013 or 4014) return;
            if (DateTimeOffset.UtcNow-started>TimeSpan.FromMinutes(1)) delay=10;
            try { await Task.Delay(TimeSpan.FromSeconds(delay), ct); }
            catch (OperationCanceledException) { return; }
            delay=Math.Min(delay*2,120);
        }
    }

    async Task Listen(ClientWebSocket socket, CancellationTokenSource session)
    {
        var ct = session.Token;
        session.CancelAfter(TimeSpan.FromSeconds(20));
        await socket.ConnectAsync(new("wss://gateway.discord.gg/?v=10&encoding=json"), ct);
        var buffer = new byte[16384];
        using var hello = await Read(socket, buffer, ct);
        if (hello == null || Code(hello.RootElement) != 10) return;
        int interval = hello.RootElement.GetProperty("d").GetProperty("heartbeat_interval").GetInt32();
        if (interval <= 0) return;
        session.CancelAfter(Timeout.InfiniteTimeSpan);
        using var sends = new SemaphoreSlim(1);
        int sequence = -1, acknowledged = 1;
        async Task Send(object payload)
        {
            await sends.WaitAsync(ct);
            try { await socket.SendAsync(JsonSerializer.SerializeToUtf8Bytes(payload).AsMemory(), WebSocketMessageType.Text, true, ct); }
            finally { sends.Release(); }
        }
        Task Beat()
        {
            Volatile.Write(ref acknowledged, 0);
            int last = Volatile.Read(ref sequence);
            return Send(new { op = 1, d = last < 0 ? (int?)null : last });
        }
        async Task Heartbeat()
        {
            try
            {
                await Task.Delay(Random.Shared.Next(interval), ct);
                while (Volatile.Read(ref acknowledged) == 1)
                {
                    await Beat();
                    await Task.Delay(interval, ct);
                }
            }
            catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or InvalidOperationException) { }
            finally { session.Cancel(); }
        }
        await Send(new { op = 2, d = new { token, intents = 129, properties = new { os = "windows", browser = "MPAD", device = "MPAD" } } });
        var heartbeat = Heartbeat();
        try
        {
            while (!ct.IsCancellationRequested)
            {
                using var message = await Read(socket, buffer, ct);
                if (message == null) return;
                var root = message.RootElement;
                if (root.TryGetProperty("s", out var seq) && seq.ValueKind == JsonValueKind.Number)
                    Volatile.Write(ref sequence, seq.GetInt32());
                switch (Code(root))
                {
                    case 0: Apply(Get(root, "t"), root.GetProperty("d")); break;
                    case 1: await Beat(); break;
                    case 7: case 9: return;
                    case 11: Volatile.Write(ref acknowledged, 1); break;
                }
            }
        }
        finally { session.Cancel(); await heartbeat; }
    }

    void Apply(string name, JsonElement data)
    {
        lock (gate)
        {
            if (name == "GUILD_CREATE" && Get(data, "id") == guild)
            {
                members.Clear();
                if (data.TryGetProperty("voice_states", out var states) && states.ValueKind == JsonValueKind.Array)
                    foreach (var state in states.EnumerateArray()) Set(state);
            }
            else if (name == "GUILD_DELETE" && Get(data, "id") == guild) members.Clear();
            else if (name == "VOICE_STATE_UPDATE" && Get(data, "guild_id") == guild) Set(data);
        }
    }

    void Set(JsonElement voice)
    {
        string id = Get(voice, "user_id"), channel = Get(voice, "channel_id");
        if (!ulong.TryParse(id, out _)) return;
        if (channel.Length == 0) { members.Remove(id); return; }
        string name = "", avatar = "";
        if (voice.TryGetProperty("member", out var member) && member.TryGetProperty("user", out var user))
        {
            name = Get(member, "nick");
            if (name.Length == 0) name = Get(user, "global_name");
            if (name.Length == 0) name = Get(user, "username");
            avatar = AvatarPath(user, id);
            var custom = Get(member, "avatar");
            if (custom.Length > 0) avatar = $"guilds/{guild}/users/{id}/avatars/{custom}.png?size=128";
        }
        else if (members.TryGetValue(id, out var previous)) (name, avatar) = (previous.Name, previous.Avatar);
        members[id] = new(id, channel, name, avatar);
    }

    internal static string AvatarPath(JsonElement user, string id)
    {
        string avatar = Get(user, "avatar");
        if (avatar.Length > 0) return $"avatars/{id}/{avatar}.png?size=128";
        var index = int.TryParse(Get(user, "discriminator"), out var tag) && tag != 0 ? (ulong)(tag % 5) : (ulong.Parse(id) >> 22) % 6;
        return $"embed/avatars/{index}.png";
    }

    static int Code(JsonElement data) => data.GetProperty("op").GetInt32();
    internal static string Get(JsonElement data, string key) =>
        data.ValueKind == JsonValueKind.Object && data.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? "" : "";

    static async Task<JsonDocument?> Read(ClientWebSocket socket, byte[] buffer, CancellationToken ct)
    {
        using var data = new MemoryStream();
        ValueWebSocketReceiveResult part;
        do
        {
            part = await socket.ReceiveAsync(buffer.AsMemory(), ct);
            if (part.MessageType != WebSocketMessageType.Text || data.Length + part.Count > 8 * 1024 * 1024) return null;
            data.Write(buffer, 0, part.Count);
        } while (!part.EndOfMessage);
        return JsonDocument.Parse(data.GetBuffer().AsMemory(0, (int)data.Length));
    }

    public void Dispose() => stop.Cancel();
}
