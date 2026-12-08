using System;
using System.Reflection;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Reads and sets the static fields of the mutant switch the worker added to the target assembly. The switch is
    /// generated code compiled into the target, so it is reached by reflection.
    /// </summary>
    internal sealed class SwitchAccess
    {
        private const BindingFlags StaticFields = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly FieldInfo activeId;
        private readonly FieldInfo guardsEnabled;
        private readonly FieldInfo deadlineTimestamp;
        private readonly FieldInfo guardFired;
        private readonly FieldInfo guardFiredKind;
        private readonly FieldInfo reached;

        private SwitchAccess(Type switchType)
        {
            activeId = Field(switchType, "ActiveId", typeof(int));
            guardsEnabled = Field(switchType, "GuardsEnabled", typeof(bool));
            deadlineTimestamp = Field(switchType, "DeadlineTimestamp", typeof(long));
            guardFired = Field(switchType, "GuardFired", typeof(bool));
            guardFiredKind = Field(switchType, "GuardFiredKind", typeof(string));
            reached = Field(switchType, "Reached", typeof(bool[]));
        }

        /// <summary>Whether a guard fired since the last <see cref="ResetGuard"/>.</summary>
        public bool GuardFired => (bool)guardFired.GetValue(null);

        /// <summary>The kind of the first guard that fired, or null when none fired.</summary>
        public string GuardFiredKind => (string)guardFiredKind.GetValue(null);

        /// <summary>
        /// Finds the switch type in the loaded target assembly.
        /// </summary>
        /// <exception cref="InvalidOperationException">The switch or one of its fields is missing.</exception>
        public static SwitchAccess Resolve(string typeName, string assemblyName)
        {
            Type switchType = Type.GetType(typeName + ", " + assemblyName);
            if (switchType == null)
            {
                // Running without the switch would run the original code for every mutant, and they would all look
                // like survivors.
                throw new InvalidOperationException(
                    "The mutant switch " + typeName + " is not in the loaded " + assemblyName + "; the mutated code was not compiled.");
            }

            return new SwitchAccess(switchType);
        }

        /// <summary>Selects the mutant to run; -1 runs the original code.</summary>
        public void SetActiveId(int id)
        {
            activeId.SetValue(null, id);
        }

        public void SetGuardsEnabled(bool enabled)
        {
            guardsEnabled.SetValue(null, enabled);
        }

        /// <summary>Sets when the guards fire, in <see cref="System.Diagnostics.Stopwatch.GetTimestamp"/> units.</summary>
        public void SetDeadline(long timestamp)
        {
            deadlineTimestamp.SetValue(null, timestamp);
        }

        /// <summary>Clears the record of a fired guard. The guards never clear it themselves.</summary>
        public void ResetGuard()
        {
            guardFired.SetValue(null, false);
            guardFiredKind.SetValue(null, null);
        }

        /// <summary>
        /// Has the switch mark the mutants the code passes in <paramref name="marks"/>, indexed by mutant id, from now on;
        /// null ends the marking. Returns the marks made until now, or null when there were none to make.
        /// </summary>
        public bool[] ExchangeReached(bool[] marks)
        {
            bool[] previous = (bool[])reached.GetValue(null);
            reached.SetValue(null, marks);
            return previous;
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
    }
}
