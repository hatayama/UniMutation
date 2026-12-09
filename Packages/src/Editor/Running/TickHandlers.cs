using System.Reflection;
using UnityEditor;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// The handlers of the Editor's tick, an internal event that Unity raises apart from the update, for example after a
    /// SignalTick. A project can add handlers there through internal access, and they run while the tests run, like those of
    /// the update.
    /// </summary>
    internal sealed class TickHandlers
    {
        private const string FieldName = "tick";

        private readonly FieldInfo field;

        private TickHandlers(FieldInfo field)
        {
            this.field = field;
        }

        /// <summary>
        /// Finds the event, or returns null when this Editor has none. No project can add a handler to it then.
        /// </summary>
        public static TickHandlers ResolveOrNull()
        {
            FieldInfo field = typeof(EditorApplication).GetField(FieldName, BindingFlags.Static | BindingFlags.NonPublic);
            return field != null && field.FieldType == typeof(EditorApplication.CallbackFunction) ? new TickHandlers(field) : null;
        }

        /// <summary>
        /// Puts <paramref name="before"/> in front of the handlers and <paramref name="after"/> behind them, in place of the
        /// ones that <paramref name="owner"/> had put there. Both can be null.
        /// </summary>
        public void Enclose(object owner, EditorApplication.CallbackFunction before, EditorApplication.CallbackFunction after)
        {
            EditorApplication.CallbackFunction handlers = (EditorApplication.CallbackFunction)field.GetValue(null);
            field.SetValue(null, UpdateHandlers.Enclose(handlers, owner, before, after));
        }
    }
}
