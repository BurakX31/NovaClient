using System.Buffers.Binary;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace NovaLauncher;

internal sealed class DiscordPresence : IAsyncDisposable
{
    private const string ApplicationId = "1563142203381911612";
    private NamedPipeClientStream? _pipe;
    private int _activityProcessId;
    private long _activityStartTime;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<bool> SetMinecraftAsync(int processId, string version, string playerName)
    {
        await _gate.WaitAsync();
        try
        {
            if (_pipe is null || !_pipe.IsConnected)
            {
                await DisposePipeAsync();
                _pipe = await ConnectAsync();
                if (_pipe is null) return false;
            }

            if (_activityStartTime == 0) _activityStartTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var activity = new
            {
                type = 0,
                details = $"Sürüm {version}",
                state = $"{playerName} ile oynuyor",
                assets = new
                {
                    large_image = "nova-discord",
                    large_text = "Nova Launcher"
                },
                timestamps = new { start = _activityStartTime }
            };
            var command = new
            {
                cmd = "SET_ACTIVITY",
                args = new { pid = processId, activity },
                nonce = Guid.NewGuid().ToString("N")
            };
            await WriteFrameAsync(_pipe, 1, JsonSerializer.Serialize(command));
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            await ReadFrameAsync(_pipe, timeout.Token);
            _activityProcessId = processId;
            return true;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or ObjectDisposedException or OperationCanceledException)
        {
            await DisposePipeAsync();
            return false;
        }
        finally { _gate.Release(); }
    }

    public async Task ClearAsync()
    {
        await _gate.WaitAsync();
        try
        {
            if (_pipe is { IsConnected: true })
            {
                var command = new
                {
                    cmd = "SET_ACTIVITY",
                    args = new { pid = _activityProcessId == 0 ? Environment.ProcessId : _activityProcessId, activity = (object?)null },
                    nonce = Guid.NewGuid().ToString("N")
                };
                await WriteFrameAsync(_pipe, 1, JsonSerializer.Serialize(command));
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                await ReadFrameAsync(_pipe, timeout.Token);
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or ObjectDisposedException or OperationCanceledException) { }
        finally
        {
            await DisposePipeAsync();
            _activityProcessId = 0;
            _activityStartTime = 0;
            _gate.Release();
        }
    }

    private static async Task<NamedPipeClientStream?> ConnectAsync()
    {
        for (var index = 0; index < 10; index++)
        {
            var pipe = new NamedPipeClientStream(".", $"discord-ipc-{index}", PipeDirection.InOut, PipeOptions.Asynchronous);
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
                await pipe.ConnectAsync(timeout.Token);
                var handshake = JsonSerializer.Serialize(new { v = 1, client_id = ApplicationId });
                await WriteFrameAsync(pipe, 0, handshake);
                var ready = await ReadFrameAsync(pipe, timeout.Token);
                using var response = JsonDocument.Parse(ready.Payload);
                if (response.RootElement.TryGetProperty("evt", out var evt) && evt.GetString() == "READY") return pipe;
            }
            catch (Exception ex) when (ex is IOException or TimeoutException or OperationCanceledException or JsonException or InvalidOperationException or ObjectDisposedException) { }
            pipe.Dispose();
        }
        return null;
    }

    private static async Task WriteFrameAsync(Stream stream, int opcode, string payload)
    {
        var bytes = Encoding.UTF8.GetBytes(payload);
        var header = new byte[8];
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(0, 4), opcode);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(4, 4), bytes.Length);
        await stream.WriteAsync(header);
        await stream.WriteAsync(bytes);
        await stream.FlushAsync();
    }

    private static async Task<(int Opcode, string Payload)> ReadFrameAsync(Stream stream, CancellationToken cancellationToken)
    {
        var header = new byte[8];
        await stream.ReadExactlyAsync(header, cancellationToken);
        var opcode = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(0, 4));
        var length = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4, 4));
        if (length < 0 || length > 1024 * 1024) throw new InvalidDataException("Discord IPC frame length is invalid.");
        var payload = new byte[length];
        await stream.ReadExactlyAsync(payload, cancellationToken);
        return (opcode, Encoding.UTF8.GetString(payload));
    }

    private async Task DisposePipeAsync()
    {
        if (_pipe is not null)
        {
            await _pipe.DisposeAsync();
            _pipe = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await ClearAsync();
        _gate.Dispose();
    }
}
