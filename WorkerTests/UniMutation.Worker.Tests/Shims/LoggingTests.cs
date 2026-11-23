using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Worker.StrykerShims;

namespace UniMutation.Worker.Tests.Shims
{
    [TestClass]
    public class LoggingTests
    {
        /// <summary>
        /// The typed CreateLogger extension must hand creation to the factory it is called on, so that replacing the
        /// application-wide factory also redirects the loggers the ported code creates with CreateLogger&lt;T&gt;.
        /// </summary>
        [TestMethod]
        public void CreateLoggerOfT_DelegatesToTheFactory()
        {
            RecordingLoggerFactory factory = new RecordingLoggerFactory();

            ILogger<LoggingTests> logger = factory.CreateLogger<LoggingTests>();
            logger.LogWarning("hello");

            factory.CategoryNames.ShouldBe(new[] { typeof(LoggingTests).FullName });
            factory.Messages.ShouldBe(new[] { "Warning hello" });
        }

        /// <summary>
        /// Messages below Warning are dropped so the worker's standard error only carries problems.
        /// </summary>
        [TestMethod]
        public void Write_BelowWarning_WritesNothing()
        {
            StringWriter writer = new StringWriter();
            WriterLogger logger = new WriterLogger("Category", writer);

            logger.LogTrace("trace");
            logger.LogDebug("debug");
            logger.LogInformation("information");

            writer.ToString().ShouldBeEmpty();
        }

        /// <summary>
        /// Warning, Error and Critical are written as one prefixed line each, with placeholders filled in.
        /// </summary>
        [TestMethod]
        public void Write_WarningAndAbove_WritesPrefixedFormattedLine()
        {
            StringWriter writer = new StringWriter();
            WriterLogger logger = new WriterLogger("Category", writer);

            logger.LogWarning("w {A}", 1);
            logger.LogError("e {A}", 2);
            logger.LogCritical("c {A}", 3);

            writer.ToString().ShouldBe(
                "[Stryker] Warning Category: w 1" + Environment.NewLine +
                "[Stryker] Error Category: e 2" + Environment.NewLine +
                "[Stryker] Critical Category: c 3" + Environment.NewLine);
        }

        /// <summary>
        /// The exception passed with a message is written after it, so the stack trace is not lost.
        /// </summary>
        [TestMethod]
        public void Write_WithException_AppendsTheException()
        {
            StringWriter writer = new StringWriter();
            WriterLogger logger = new WriterLogger("Category", writer);
            InvalidOperationException exception = new InvalidOperationException("boom");

            logger.LogError(exception, "failed");

            writer.ToString().ShouldBe("[Stryker] Error Category: failed" + Environment.NewLine + exception + Environment.NewLine);
        }

        /// <summary>
        /// Placeholders are replaced by position, not by name, matching the real logging package.
        /// </summary>
        [TestMethod]
        public void Format_ReplacesPlaceholdersInOrder()
        {
            string text = MessageTemplate.Format("{Second} then {First}", new object?[] { "a", "b" });

            text.ShouldBe("a then b");
        }

        /// <summary>
        /// A placeholder without a matching argument is kept as written instead of throwing.
        /// </summary>
        [TestMethod]
        public void Format_MissingArgument_KeepsThePlaceholder()
        {
            string text = MessageTemplate.Format("{A} and {B}", new object?[] { 1 });

            text.ShouldBe("1 and {B}");
        }

        /// <summary>
        /// An opening brace without a closing one is copied as is.
        /// </summary>
        [TestMethod]
        public void Format_UnclosedBrace_CopiesTheRest()
        {
            string text = MessageTemplate.Format("x {A} {open", new object?[] { 1 });

            text.ShouldBe("x 1 {open");
        }

        private sealed class RecordingLoggerFactory : ILoggerFactory
        {
            public List<string> CategoryNames { get; } = new List<string>();

            public List<string> Messages { get; } = new List<string>();

            public ILogger CreateLogger(string categoryName)
            {
                CategoryNames.Add(categoryName);
                return new RecordingLogger(Messages);
            }
        }

        private sealed class RecordingLogger : ILogger
        {
            private readonly List<string> messages;

            public RecordingLogger(List<string> messages)
            {
                this.messages = messages;
            }

            public void Write(LogLevel level, Exception? exception, string message, object?[] args)
            {
                messages.Add(level + " " + MessageTemplate.Format(message, args));
            }
        }
    }
}
