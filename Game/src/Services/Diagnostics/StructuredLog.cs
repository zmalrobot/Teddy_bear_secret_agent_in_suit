using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;

namespace BlipBlopClone.Services.Diagnostics;

public enum LogLevel
{
    Debug,
    Info,
    Warn,
    Error
}

/// <summary>
/// High-throughput structured logging to stdout as JSON lines.
/// Designed to be safe in the main loop: enqueue is non-blocking; writes occur on a background thread.
/// </summary>
public static class StructuredLog
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    private static readonly ConcurrentQueue<string> Queue = new();
    private static readonly AutoResetEvent Signal = new(false);
    private static readonly CancellationTokenSource ShutdownTokenSource = new();
    private static readonly Thread Worker;

    private static int _queueSize;
    private const int MaxQueueSize = 10_000;

    private static long _frame;
    private static string? _scene;
    private static string? _level;

    // Throttle helpers.
    private static readonly ConcurrentDictionary<string, long> LastFrameByKey = new(StringComparer.Ordinal);

    public static bool Enabled { get; set; } = true;
    public static LogLevel MinimumLevel { get; set; } = LogLevel.Debug;

    static StructuredLog()
    {
        Worker = new Thread(WorkerLoop)
        {
            IsBackground = true,
            Name = "StructuredLog-Worker"
        };
        Worker.Start();
    }

    public static void SetFrame(long frameNumber) => Interlocked.Exchange(ref _frame, frameNumber);

    public static void SetScene(string? sceneName, string? levelName = null)
    {
        _scene = sceneName;
        _level = levelName;
    }

    public static long Frame => Interlocked.Read(ref _frame);
    public static string? Scene => _scene;
    public static string? Level => _level;

    public static bool ShouldLogEveryNFrames(string key, int everyNFrames)
    {
        if (everyNFrames <= 1)
        {
            return true;
        }

        var frame = Frame;
        var last = LastFrameByKey.GetOrAdd(key, -1);
        if (frame - last < everyNFrames)
        {
            return false;
        }

        LastFrameByKey[key] = frame;
        return true;
    }

    public static void Debug(string system, string component, string function, string message, object? metadata = null, string? entityId = null)
        => Log(LogLevel.Debug, system, component, function, message, metadata, entityId);

    public static void Info(string system, string component, string function, string message, object? metadata = null, string? entityId = null)
        => Log(LogLevel.Info, system, component, function, message, metadata, entityId);

    public static void Warn(string system, string component, string function, string message, object? metadata = null, string? entityId = null)
        => Log(LogLevel.Warn, system, component, function, message, metadata, entityId);

    public static void Error(string system, string component, string function, string message, Exception ex, object? metadata = null, string? entityId = null)
        => Log(LogLevel.Error, system, component, function, message, metadata, entityId, ex);

    public static void Log(LogLevel level, string system, string component, string function, string message, object? metadata = null, string? entityId = null, Exception? exception = null)
    {
        if (!Enabled || level < MinimumLevel)
        {
            return;
        }

        // Avoid throwing from logging.
        try
        {
            var payload = new
            {
                timestamp = DateTimeOffset.UtcNow.ToString("O"),
                level = level.ToString().ToUpperInvariant(),
                system,
                component,
                function,
                entityId,
                scene = _scene,
                levelName = _level,
                frame = (long?)Frame,
                message,
                metadata,
                exception = exception?.GetType().FullName,
                exceptionMessage = exception?.Message,
                stackTrace = exception?.StackTrace
            };

            var json = JsonSerializer.Serialize(payload, JsonOptions);
            Enqueue(json);
        }
        catch
        {
            // Intentionally swallow: diagnostics must not crash the game.
        }
    }

    public static IDisposable Measure(string system, string component, string function, string operationName, object? metadata = null, string? entityId = null, LogLevel level = LogLevel.Debug)
    {
        return new TimingScope(system, component, function, operationName, metadata, entityId, level);
    }

    public static void Shutdown(TimeSpan? flushTimeout = null)
    {
        try
        {
            var timeout = flushTimeout ?? TimeSpan.FromMilliseconds(250);
            ShutdownTokenSource.Cancel();
            Signal.Set();
            Worker.Join(timeout);

            // Best-effort final drain.
            DrainOnce();
        }
        catch
        {
            // Ignore.
        }
    }

    private static void Enqueue(string line)
    {
        // Drop logs if overwhelmed to protect the main loop.
        if (Interlocked.Increment(ref _queueSize) > MaxQueueSize)
        {
            Interlocked.Decrement(ref _queueSize);
            // Emit a single warning occasionally.
            if (ShouldLogEveryNFrames("StructuredLog.QueueOverflow", 300))
            {
                var payload = new
                {
                    timestamp = DateTimeOffset.UtcNow.ToString("O"),
                    level = "WARN",
                    system = "Diagnostics",
                    component = "StructuredLog",
                    function = "Enqueue",
                    entityId = (string?)null,
                    scene = _scene,
                    levelName = _level,
                    frame = (long?)Frame,
                    message = "Log queue overflow; dropping log lines",
                    metadata = new { maxQueueSize = MaxQueueSize }
                };

                try
                {
                    var json = JsonSerializer.Serialize(payload, JsonOptions);
                    Queue.Enqueue(json);
                    Signal.Set();
                }
                catch
                {
                    // Ignore.
                }
            }

            return;
        }

        Queue.Enqueue(line);
        Signal.Set();
    }

    private static void WorkerLoop()
    {
        var token = ShutdownTokenSource.Token;
        while (!token.IsCancellationRequested)
        {
            // Wait for either new work or periodic wake to avoid missing signals.
            Signal.WaitOne(50);
            DrainOnce();
        }

        // Final drain on shutdown.
        DrainOnce();
    }

    private static void DrainOnce()
    {
        while (Queue.TryDequeue(out var line))
        {
            Interlocked.Decrement(ref _queueSize);
            try
            {
                Console.WriteLine(line);
            }
            catch
            {
                // Ignore I/O errors.
            }
        }
    }

    private sealed class TimingScope : IDisposable
    {
        private readonly string _system;
        private readonly string _component;
        private readonly string _function;
        private readonly string _operation;
        private readonly object? _metadata;
        private readonly string? _entityId;
        private readonly LogLevel _level;
        private readonly Stopwatch _sw;

        public TimingScope(string system, string component, string function, string operation, object? metadata, string? entityId, LogLevel level)
        {
            _system = system;
            _component = component;
            _function = function;
            _operation = operation;
            _metadata = metadata;
            _entityId = entityId;
            _level = level;
            _sw = Stopwatch.StartNew();

            Log(_level, _system, _component, _function, $"{_operation} start", _metadata, _entityId);
        }

        public void Dispose()
        {
            _sw.Stop();
            var combinedMetadata = new
            {
                elapsedMs = _sw.Elapsed.TotalMilliseconds,
                data = _metadata
            };
            Log(_level, _system, _component, _function, $"{_operation} end", combinedMetadata, _entityId);
        }
    }
}
