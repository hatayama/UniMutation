using System;
using System.IO;
using System.Text;

// UniMutation's own code, not derived from Stryker.NET.
// A minimal stand-in for the parts of Microsoft.Extensions.Logging that the ported Stryker.NET code calls.
// The worker is built with the compiler bundled in Unity, which cannot reference NuGet packages, so the real
// logging package is not available. The member names and overloads mirror that package so the ported files
// only need their using directive changed; this is why the extension methods below have overloads.
namespace UniMutation.Worker.StrykerShims
{
    public enum LogLevel
    {
        Trace,
        Debug,
        Information,
        Warning,
        Error,
        Critical,
        None
    }

    public interface ILogger
    {
        void Write(LogLevel level, Exception? exception, string message, object?[] args);
    }

    public interface ILogger<T> : ILogger
    {
    }

    public interface ILoggerFactory
    {
        ILogger CreateLogger(string categoryName);
    }

    /// <summary>
    /// Creates loggers that write warnings and above to standard error and drop everything else.
    /// Standard output is left alone because the worker reports its results through files, and the editor
    /// shows standard error in its log.
    /// </summary>
    public sealed class LoggerFactory : ILoggerFactory
    {
        public ILogger CreateLogger(string categoryName)
        {
            return new WriterLogger(categoryName, Console.Error);
        }
    }

    /// <summary>
    /// Writes warnings and above to a text writer, one line per message, and drops everything else.
    /// </summary>
    internal sealed class WriterLogger : ILogger
    {
        private readonly string categoryName;
        private readonly TextWriter writer;

        public WriterLogger(string categoryName, TextWriter writer)
        {
            this.categoryName = categoryName;
            this.writer = writer;
        }

        public void Write(LogLevel level, Exception? exception, string message, object?[] args)
        {
            if (level < LogLevel.Warning || level == LogLevel.None)
            {
                return;
            }

            string text = "[Stryker] " + level + " " + categoryName + ": " + MessageTemplate.Format(message, args);
            if (exception != null)
            {
                text += Environment.NewLine + exception;
            }

            writer.WriteLine(text);
        }
    }

    /// <summary>
    /// Gives a logger made by a factory the ILogger&lt;T&gt; type the ported code expects.
    /// </summary>
    internal sealed class TypedLogger<T> : ILogger<T>
    {
        private readonly ILogger inner;

        public TypedLogger(ILogger inner)
        {
            this.inner = inner;
        }

        public void Write(LogLevel level, Exception? exception, string message, object?[] args)
        {
            inner.Write(level, exception, message, args);
        }
    }

    public static class LoggerFactoryExtensions
    {
        /// <summary>
        /// Asks the factory for a logger whose category is the full name of <typeparamref name="T"/>, like the real
        /// logging package, so replacing the factory also redirects these loggers.
        /// </summary>
        public static ILogger<T> CreateLogger<T>(this ILoggerFactory factory)
        {
            return new TypedLogger<T>(factory.CreateLogger(typeof(T).FullName ?? typeof(T).Name));
        }
    }

    public static class LoggerExtensions
    {
        public static void LogTrace(this ILogger logger, string message, params object?[] args)
        {
            logger.Write(LogLevel.Trace, null, message, args);
        }

        public static void LogDebug(this ILogger logger, string message, params object?[] args)
        {
            logger.Write(LogLevel.Debug, null, message, args);
        }

        public static void LogInformation(this ILogger logger, string message, params object?[] args)
        {
            logger.Write(LogLevel.Information, null, message, args);
        }

        public static void LogWarning(this ILogger logger, string message, params object?[] args)
        {
            logger.Write(LogLevel.Warning, null, message, args);
        }

        public static void LogWarning(this ILogger logger, Exception exception, string message, params object?[] args)
        {
            logger.Write(LogLevel.Warning, exception, message, args);
        }

        public static void LogError(this ILogger logger, string message, params object?[] args)
        {
            logger.Write(LogLevel.Error, null, message, args);
        }

        public static void LogError(this ILogger logger, Exception exception, string message, params object?[] args)
        {
            logger.Write(LogLevel.Error, exception, message, args);
        }

        public static void LogCritical(this ILogger logger, string message, params object?[] args)
        {
            logger.Write(LogLevel.Critical, null, message, args);
        }
    }

    /// <summary>
    /// Replaces each named placeholder such as {Name} with the next argument, in order, like the real logging package.
    /// </summary>
    internal static class MessageTemplate
    {
        public static string Format(string message, object?[] args)
        {
            StringBuilder builder = new StringBuilder(message.Length);
            int argumentIndex = 0;
            int position = 0;
            while (position < message.Length)
            {
                int open = message.IndexOf('{', position);
                if (open < 0)
                {
                    builder.Append(message, position, message.Length - position);
                    break;
                }

                int close = message.IndexOf('}', open + 1);
                if (close < 0)
                {
                    builder.Append(message, position, message.Length - position);
                    break;
                }

                builder.Append(message, position, open - position);
                if (argumentIndex < args.Length)
                {
                    builder.Append(args[argumentIndex]);
                    argumentIndex++;
                }
                else
                {
                    builder.Append(message, open, close - open + 1);
                }

                position = close + 1;
            }

            return builder.ToString();
        }
    }
}
