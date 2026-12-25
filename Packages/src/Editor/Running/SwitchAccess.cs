using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UniMutation.Editor.Protocol;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Reads and sets the static fields of the mutant switches the worker added to the target assemblies, as if they were one.
    /// No two targets have a mutant with the same id, so every switch gets the same values. The switches are generated code
    /// compiled into the targets, so they are reached by reflection.
    /// </summary>
    internal sealed class SwitchAccess
    {
        private const BindingFlags StaticFields = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly FieldInfo[] activeId;
        private readonly FieldInfo[] guardsEnabled;
        private readonly FieldInfo[] deadlineTimestamp;
        private readonly FieldInfo[] guardFired;
        private readonly FieldInfo[] guardFiredKind;
        private readonly FieldInfo[] reached;

        private SwitchAccess(IReadOnlyCollection<Type> switchTypes)
        {
            activeId = Fields(switchTypes, "ActiveId", typeof(int));
            guardsEnabled = Fields(switchTypes, "GuardsEnabled", typeof(bool));
            deadlineTimestamp = Fields(switchTypes, "DeadlineTimestamp", typeof(long));
            guardFired = Fields(switchTypes, "GuardFired", typeof(bool));
            guardFiredKind = Fields(switchTypes, "GuardFiredKind", typeof(string));
            reached = Fields(switchTypes, "Reached", typeof(bool[]));
        }

        /// <summary>Whether a guard fired since the last <see cref="ResetGuard"/>.</summary>
        public bool GuardFired => guardFired.Any(field => (bool)field.GetValue(null));

        /// <summary>
        /// The kind of the first guard that fired, or null when none fired. When guards of several targets fired, it is that of
        /// the target that comes first.
        /// </summary>
        public string GuardFiredKind => guardFiredKind.Select(field => (string)field.GetValue(null)).FirstOrDefault(kind => kind != null);

        /// <summary>
        /// Finds the switch types in the loaded target assemblies.
        /// </summary>
        /// <exception cref="InvalidOperationException">There is no switch, or one of them or of their fields is missing.</exception>
        public static SwitchAccess Resolve(IReadOnlyCollection<SwitchData> switches)
        {
            if (switches.Count == 0)
            {
                throw new InvalidOperationException("The session has no mutant switch.");
            }

            return new SwitchAccess(switches.Select(FindType).ToArray());
        }

        /// <summary>Selects the mutant to run; -1 runs the original code.</summary>
        public void SetActiveId(int id)
        {
            SetAll(activeId, id);
        }

        public void SetGuardsEnabled(bool enabled)
        {
            SetAll(guardsEnabled, enabled);
        }

        /// <summary>Sets when the guards fire, in <see cref="System.Diagnostics.Stopwatch.GetTimestamp"/> units.</summary>
        public void SetDeadline(long timestamp)
        {
            SetAll(deadlineTimestamp, timestamp);
        }

        /// <summary>
        /// Records that a guard outside the mutated code fired. The kind of a guard that fired before stays. Any thread can call it.
        /// </summary>
        public void RecordGuard(string kind)
        {
            if (GuardFiredKind == null)
            {
                guardFiredKind[0].SetValue(null, kind);
            }

            guardFired[0].SetValue(null, true);
        }

        /// <summary>Clears the record of a fired guard. The guards never clear it themselves.</summary>
        public void ResetGuard()
        {
            SetAll(guardFired, false);
            SetAll(guardFiredKind, null);
        }

        /// <summary>
        /// Has the switches mark the mutants the code passes in <paramref name="marks"/>, indexed by mutant id, from now on;
        /// null ends the marking. Returns the marks made until now, or null when there were none to make.
        /// </summary>
        public bool[] ExchangeReached(bool[] marks)
        {
            // They all mark in the same array, so any of them has it.
            bool[] previous = (bool[])reached[0].GetValue(null);
            SetAll(reached, marks);
            return previous;
        }

        private static Type FindType(SwitchData data)
        {
            Type switchType = Type.GetType(data.typeName + ", " + data.assemblyName);
            if (switchType == null)
            {
                // Running without the switch would run the original code for every mutant, and they would all look
                // like survivors.
                throw new InvalidOperationException(
                    "The mutant switch " + data.typeName + " is not in the loaded " + data.assemblyName + "; the mutated code was not compiled.");
            }

            return switchType;
        }

        private static FieldInfo[] Fields(IReadOnlyCollection<Type> switchTypes, string name, Type fieldType)
        {
            return switchTypes.Select(switchType => Field(switchType, name, fieldType)).ToArray();
        }

        private static FieldInfo Field(Type switchType, string name, Type fieldType)
        {
            FieldInfo field = switchType.GetField(name, StaticFields);
            if (field == null || field.FieldType != fieldType)
            {
                throw new InvalidOperationException("The mutant switch " + switchType.FullName + " has no static " + fieldType.Name + " field " + name + ".");
            }

            return field;
        }

        private static void SetAll(FieldInfo[] fields, object value)
        {
            foreach (FieldInfo field in fields)
            {
                field.SetValue(null, value);
            }
        }
    }
}
