using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using AIDs.Shared.Shared.Mcp;
using AIDs.Shared.Shared.Mcp.Protocol;

namespace AIDs.Shared.Shared.Mcp.Implementation;

public sealed class StdioMcpClient : IMcpClient, IAsyncDisposable, IDisposable
{
    private readonly Process _process;
    private readonly StreamWriter _stdin;
    private readonly StreamReader _stdout;
    private readonly StreamReader _stderr;
    private readonly CancellationTokenSource _cts = new();
    private readonly ConcurrentDictionary<string, TaskCompletionSource<JsonRpcResponse>> _pending = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly Task _readerTask;
    private readonly Task _stderrTask;

    private StdioMcpClient(Process process)
    {
        _process = process;
        _stdin = process.StandardInput;
        _stdout = process.StandardOutput;
        _stderr = process.StandardError;
        _readerTask = Task.Run(() => ReadLoopAsync(_cts.Token));
        _stderrTask = Task.Run(() => DrainErrorStreamAsync(_cts.Token));
    }

    public static Task<StdioMcpClient> StartAsync(
        string command,
        string? arguments = null,
        string? workingDirectory = null,
        CancellationToken cancellationToken = default)
    {
        var psi = new ProcessStartInfo(command)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        if (!string.IsNullOrWhiteSpace(arguments))
        {
            psi.Arguments = arguments;
        }

        if (!string.IsNullOrWhiteSpace(workingDirectory))
        {
            psi.WorkingDirectory = workingDirectory;
        }

        var process = Process.Start(psi) ?? throw new InvalidOperationException($"Failed to start MCP server process '{command}'.");
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(new StdioMcpClient(process));
    }

    public async Task<IReadOnlyList<McpTool>> ListToolsAsync(CancellationToken cancellationToken = default)
    {
        var req = new JsonRpcRequest { Id = Guid.NewGuid().ToString("n"), Method = "tools/list" };
        var resp = await SendAsync(req, cancellationToken).ConfigureAwait(false);
        if (resp.Error is not null)
        {
            throw new InvalidOperationException(resp.Error.Message);
        }

        var json = JsonSerializer.SerializeToElement(resp.Result ?? new { });
        if (!json.TryGetProperty("tools", out var toolsElement) || toolsElement.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<McpTool>();
        }

        var tools = JsonSerializer.Deserialize<McpTool[]>(toolsElement.GetRawText());
        return tools ?? Array.Empty<McpTool>();
    }

    public async Task<JsonElement> CallToolAsync(string name, JsonElement arguments, CancellationToken cancellationToken = default)
    {
        var payload = JsonSerializer.SerializeToElement(new { name, arguments });
        var req = new JsonRpcRequest { Id = Guid.NewGuid().ToString("n"), Method = "tools/call", Params = payload };
        var resp = await SendAsync(req, cancellationToken).ConfigureAwait(false);
        if (resp.Error is not null)
        {
            throw new InvalidOperationException(resp.Error.Message);
        }

        return JsonSerializer.SerializeToElement(resp.Result ?? new { });
    }

    private async Task<JsonRpcResponse> SendAsync(JsonRpcRequest request, CancellationToken cancellationToken)
    {
        if (request.Id is null)
        {
            request.Id = Guid.NewGuid().ToString("n");
        }

        var tcs = new TaskCompletionSource<JsonRpcResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[request.Id] = tcs;

        await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var json = JsonSerializer.Serialize(request);
            await _stdin.WriteLineAsync(json).ConfigureAwait(false);
            await _stdin.FlushAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            if (_pending.TryRemove(request.Id, out var pending))
            {
                pending.TrySetException(ex);
            }
            throw;
        }
        finally
        {
            _writeLock.Release();
        }

        using var reg = cancellationToken.Register(() => tcs.TrySetCanceled(cancellationToken));
        return await tcs.Task.ConfigureAwait(false);
    }

    private async Task ReadLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var line = await _stdout.ReadLineAsync().ConfigureAwait(false);
                if (line is null)
                {
                    break;
                }

                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                JsonRpcResponse? response = null;
                try
                {
                    response = JsonSerializer.Deserialize<JsonRpcResponse>(line);
                }
                catch
                {
                    // ignore malformed lines
                }

                if (response?.Id is null)
                {
                    continue;
                }

                if (_pending.TryRemove(response.Id, out var tcs))
                {
                    tcs.TrySetResult(response);
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            FailPending(ex);
        }
        finally
        {
            FailPending(new InvalidOperationException("MCP server connection closed."));
        }
    }

    private async Task DrainErrorStreamAsync(CancellationToken cancellationToken)
    {
        try
        {
            var buffer = new char[1024];
            while (!cancellationToken.IsCancellationRequested)
            {
                var read = await _stderr.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false);
                if (read == 0)
                {
                    break;
                }
                // discard but keep loop alive
            }
        }
        catch
        {
            // ignore errors from stderr drain
        }
    }

    private void FailPending(Exception ex)
    {
        foreach (var kvp in _pending.ToArray())
        {
            if (_pending.TryRemove(kvp.Key, out var tcs))
            {
                tcs.TrySetException(ex);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        Dispose();
        try
        {
            await Task.WhenAll(_readerTask, _stderrTask).ConfigureAwait(false);
        }
        catch
        {
            // ignored
        }
    }

    public void Dispose()
    {
        if (_cts.IsCancellationRequested)
        {
            return;
        }

        _cts.Cancel();
        try
        {
            if (!_process.HasExited)
            {
                _process.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // process might already be gone
        }
        finally
        {
            _cts.Dispose();
        }
    }
}
