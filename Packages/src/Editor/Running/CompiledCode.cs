using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Reads the compiled code of the tests. What cannot be read counts as not there, whatever the reason, because a run must not end for
    /// something that only adds to its report.
    /// </summary>
    internal static class CompiledCode
    {
        private const byte TwoByteCode = 0xFE;

        private static readonly IReadOnlyDictionary<short, OpCode> Codes = typeof(OpCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(field => (OpCode)field.GetValue(null))
            .ToDictionary(code => code.Value);

        /// <summary>
        /// Whether <paramref name="method"/> or the one that it overrides has an attribute of a type with one of these
        /// <paramref name="names"/>. No attribute is made for that, because its code can be of the target, and the mutants in there would
        /// count as reached.
        /// </summary>
        public static bool HasAttribute(MethodInfo method, IReadOnlyCollection<string> names)
        {
            return new[] { method, method.GetBaseDefinition() }
                .SelectMany(declared => OrNull(declared.GetCustomAttributesData) ?? Array.Empty<CustomAttributeData>())
                .Any(attribute => names.Contains(attribute.AttributeType.Name));
        }

        /// <summary>
        /// The methods that <paramref name="caller"/> calls itself or makes a delegate of, such as a lambda. Those of an async method or an
        /// iterator are in the type that the compiler makes of it. A generic method or type comes without its type arguments, because a
        /// method that calls itself with larger and larger ones would have no end of callers.
        /// </summary>
        public static IReadOnlyList<MethodBase> CalledBy(MethodBase caller)
        {
            MethodBase body = OrNull(() => ResumedBy(caller)) ?? caller;
            return OrNull(() => CallsIn(body)) ?? Array.Empty<MethodBase>();
        }

        private static MethodBase ResumedBy(MethodBase caller)
        {
            Type stateMachine = caller.GetCustomAttribute<StateMachineAttribute>()?.StateMachineType;
            return stateMachine?.GetMethod("MoveNext", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        }

        private static IReadOnlyList<MethodBase> CallsIn(MethodBase body)
        {
            byte[] il = body.GetMethodBody()?.GetILAsByteArray() ?? Array.Empty<byte>();
            List<MethodBase> called = new List<MethodBase>();
            int position = 0;
            while (position < il.Length)
            {
                OpCode code = CodeAt(il, position);
                position += code.Size;
                if (code.OperandType == OperandType.InlineMethod)
                {
                    int token = BitConverter.ToInt32(il, position);
                    called.Add(OrNull(() => DefinitionOf(body, token)));
                }

                position += OperandSize(code.OperandType, il, position);
            }

            return called.Where(method => method != null).ToList();
        }

        private static OpCode CodeAt(byte[] il, int position)
        {
            short value = il[position] == TwoByteCode ? unchecked((short)((TwoByteCode << 8) | il[position + 1])) : il[position];
            return Codes[value];
        }

        private static int OperandSize(OperandType type, byte[] il, int position)
        {
            switch (type)
            {
                case OperandType.InlineNone:
                    return 0;
                case OperandType.ShortInlineBrTarget:
                case OperandType.ShortInlineI:
                case OperandType.ShortInlineVar:
                    return 1;
                case OperandType.InlineVar:
                    return 2;
                case OperandType.InlineI8:
                case OperandType.InlineR:
                    return 8;
                case OperandType.InlineSwitch:
                    return 4 + (4 * BitConverter.ToInt32(il, position));
                default:
                    return 4;
            }
        }

        private static MethodBase DefinitionOf(MethodBase caller, int token)
        {
            Type[] typeArguments = caller.DeclaringType?.IsGenericType == true ? caller.DeclaringType.GetGenericArguments() : null;
            Type[] methodArguments = caller.IsGenericMethod ? caller.GetGenericArguments() : null;
            MethodBase called = caller.Module.ResolveMethod(token, typeArguments, methodArguments);
            bool isGeneric = called.IsGenericMethod || called.DeclaringType?.IsGenericType == true;
            return isGeneric ? called.Module.ResolveMethod(called.MetadataToken) : called;
        }

        private static T OrNull<T>(Func<T> read) where T : class
        {
            try
            {
                return read();
            }
            catch (Exception)
            {
                // Such as a type of an assembly that is missing, or code that another tool wrote in its own way.
                return null;
            }
        }
    }
}
