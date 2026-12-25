using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace UniMutation.Launcher
{
    /// <summary>
    /// Turns the signals that would end the launcher at once into a stop request: Ctrl+C, the kill command and a closed terminal. An Editor
    /// that was left behind would go on without anything that limits its memory or notices that it is stuck.
    /// </summary>
    internal sealed class StopSignals : IDisposable
    {
        private static readonly PosixSignal[] Signals = { PosixSignal.SIGINT, PosixSignal.SIGTERM, PosixSignal.SIGHUP };

        private readonly List<PosixSignalRegistration> registrations = new List<PosixSignalRegistration>();

        public StopSignals(StopRequest stop)
        {
            foreach (PosixSignal signal in Signals)
            {
                registrations.Add(PosixSignalRegistration.Create(signal, context =>
                {
                    context.Cancel = true;
                    stop.Request();
                }));
            }
        }

        public void Dispose()
        {
            foreach (PosixSignalRegistration registration in registrations)
            {
                registration.Dispose();
            }
        }
    }
}
