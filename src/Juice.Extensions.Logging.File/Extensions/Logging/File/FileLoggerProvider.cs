using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Juice.Extensions.Logging.File
{
    [ProviderAlias("File")]
    internal class FileLoggerProvider : LoggerProvider
    {

        private readonly FileLoggerOptions _options;

        public FileLoggerOptions Options => _options;

        public FileLoggerProvider(IOptions<FileLoggerOptions> options)
        {
            _options = options.Value;
        }


        public override void WriteLog<TState>(LogEntry<TState> entry, string formattedMessage, IExternalScopeProvider? scopeProvider)
        {
            var log = new LogEntry(DateTimeOffset.Now, entry.Category, formattedMessage, entry.LogLevel, entry.Exception);

            object? serviceIdObj = null;
            string? serviceDescription = null;
            #region Collect log scopes
            scopeProvider?.ForEachScope((value, loggingProps) =>
            {
                if (value is IEnumerable<KeyValuePair<string, object>> props)
                {
                    if (props.Any(p => p.Key == "ServiceId"))
                    {
                        serviceIdObj = props.First(p => p.Key == "ServiceId").Value;
                    }
                    if (props.Any(p => p.Key == "ServiceDescription"))
                    {
                        serviceDescription = props.First(p => p.Key == "ServiceDescription").Value?.ToString();
                    }
                }
            }, entry.State);

            #endregion
            try
            {
                GetFileLogger(serviceIdObj, serviceDescription).Write(log);
            }
            catch (Exception ex)
            {
                // Handle exceptions from the logger to prevent application crashes
                Trace.TraceError($"[FileLogger] Failed to write log entry: {ex}");
            }
        }

        public override void ScopeStarted<TState>(string category, TState state, IExternalScopeProvider? scopeProvider)
        {
            object? serviceIdObj = null;
            string? serviceDescription = null;
            #region Collect log scopes
            scopeProvider?.ForEachScope((value, loggingProps) =>
            {
                if (value is IEnumerable<KeyValuePair<string, object>> props)
                {
                    if (props.Any(p => p.Key == "ServiceId"))
                    {
                        serviceIdObj = props.First(p => p.Key == "ServiceId").Value;
                    }
                    if (props.Any(p => p.Key == "ServiceDescription"))
                    {
                        serviceDescription = props.First(p => p.Key == "ServiceDescription").Value?.ToString();
                    }
                }
            }, state);

            #endregion
            try
            {
                GetFileLogger(serviceIdObj, serviceDescription).BeginScope(state);
            }
            catch (Exception ex)
            {
                // Handle exceptions from the logger to prevent application crashes
                Trace.TraceError($"[FileLogger] Failed to start log scope: {ex}");
            }
        }

        public override void ScopeDisposed<TState>(string category, TState state, IExternalScopeProvider? scopeProvider)
        {
            object? serviceIdObj = null;
            string? serviceDescription = null;
            #region Collect log scopes
            scopeProvider?.ForEachScope((value, loggingProps) =>
            {
                if (value is IEnumerable<KeyValuePair<string, object>> props)
                {
                    if (props.Any(p => p.Key == "ServiceId"))
                    {
                        serviceIdObj = props.First(p => p.Key == "ServiceId").Value;
                    }
                    if (props.Any(p => p.Key == "ServiceDescription"))
                    {
                        serviceDescription = props.First(p => p.Key == "ServiceDescription").Value?.ToString();
                    }
                }
            }, state);

            #endregion
            try
            {
                GetFileLogger(serviceIdObj, serviceDescription).EndScope(state);
            }
            catch (Exception ex)
            {
                // Handle exceptions from the logger to prevent application crashes
                Trace.TraceError($"[FileLogger] Failed to end log scope: {ex}");
            }
        }

        private ConcurrentDictionary<Guid, FileLogger> _loggers = new ConcurrentDictionary<Guid, FileLogger>();

        private FileLogger GetFileLogger(object? serviceIdObj, string? serviceDescription)
        {
            var serviceId = serviceIdObj != null ?
               (serviceIdObj.GetType() == typeof(Guid) ?
                   (Guid)serviceIdObj
                   : Guid.TryParse(serviceIdObj.ToString(), out var id) ? id : Guid.Empty)
                   : Guid.Empty;

            return _loggers.GetOrAdd(serviceId, (id) =>
            {
                var directory = Options.Directory
                    ?? throw new InvalidOperationException("FileLoggerOptions.Directory is not configured.");
                var logger = new FileLogger(Path.Combine(directory, serviceDescription ?? Options.GeneralName ?? "General"),
                                       Options, !string.IsNullOrEmpty(serviceDescription));
                logger.StartAsync().Wait();
                return logger;
            });
        }

        public static string GetForkedFileName(string traceId, string? operation)
        {
            var fileName = traceId;
            if (!string.IsNullOrEmpty(operation))
            {
                if (string.IsNullOrEmpty(fileName))
                {
                    fileName = operation;
                }
                else
                {
                    fileName += " - " + operation;
                }
            }
            return fileName;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                var tasks = new List<Task>();
                foreach (var logger in _loggers.Values)
                {
                    tasks.Add(logger.StopAsync(default));
                }
                if (tasks.Any())
                {
                    Task.WaitAll(tasks.ToArray());
                }
                foreach (var logger in _loggers.Values)
                {
                    logger.Dispose();
                }
            }
            base.Dispose(disposing);
        }
    }
}
