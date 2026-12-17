using System.Reflection;
using System.Reflection.Emit;
using System.Windows.Input;
using SavegameBunker.App.ViewModels;

namespace SavegameBunker.App.Tests;

/// <summary>
/// APP-02: no view model reaches a window, a dispatcher, a dialog or a control. A view model that names a
/// <c>System.Windows</c> type (or a <c>Wpf.Ui</c> type) cannot be built in a test without a UI thread and
/// would let a window decision leak into logic, so the one type allowed is <see cref="ICommand"/>.
/// The scan reads the declared types of fields, properties, parameters, returns and locals, the base type and
/// interfaces, and every member the method bodies call or load, so a body that uses a window type while its
/// signatures look clean is found as well. It is an ordinary test, not a guard (PA-07).
/// </summary>
public sealed class ViewModelBoundaryTests
{
    private const string ViewModelNamespace = "SavegameBunker.App.ViewModels";

    private static readonly Dictionary<short, OpCode> OpCodesByValue = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(field => (OpCode)field.GetValue(null)!)
        .ToDictionary(opCode => opCode.Value);

    [Fact]
    [Trait("Behavior", "BHV-UI-101")]
    public void No_view_model_type_references_a_window_type_other_than_ICommand()
    {
        Type[] viewModelTypes =
        [
            .. typeof(ShellViewModel).Assembly.GetTypes().Where(type => type.Namespace == ViewModelNamespace),
        ];

        Assert.Contains(typeof(ShellViewModel), viewModelTypes);
        Assert.Contains(typeof(CommandGate), viewModelTypes);
        Assert.Contains(typeof(QueueBridge), viewModelTypes);

        string[] violations = [.. Violations(viewModelTypes)];

        Assert.True(violations.Length == 0, "View models reference window types: " + string.Join("; ", violations));
    }

    [Fact]
    public void The_scan_reports_a_window_type_in_a_field_and_one_used_only_inside_a_method_body()
    {
        string[] violations = [.. Violations([typeof(FieldViolation), typeof(BodyViolation)])];

        Assert.Contains(violations, violation => violation.Contains(nameof(FieldViolation), StringComparison.Ordinal) && violation.Contains("System.Windows.Window", StringComparison.Ordinal));
        Assert.Contains(violations, violation => violation.Contains(nameof(BodyViolation), StringComparison.Ordinal) && violation.Contains("System.Windows.Application", StringComparison.Ordinal));
    }

    [Fact]
    public void The_scan_allows_ICommand_and_reports_nothing_for_a_type_that_only_uses_it()
    {
        Assert.Empty(Violations([typeof(CommandOnly)]));
    }

    private static IEnumerable<string> Violations(IEnumerable<Type> types)
    {
        foreach (Type type in types)
        {
            foreach (Type used in UsedTypes(type))
            {
                if (IsForbidden(used))
                {
                    yield return $"{type.FullName} uses {used.FullName}";
                }
            }
        }
    }

    private static bool IsForbidden(Type type) =>
        type != typeof(ICommand)
        && type.Namespace is { } ns
        && (ns == "System.Windows" || ns.StartsWith("System.Windows.", StringComparison.Ordinal) || ns == "Wpf.Ui" || ns.StartsWith("Wpf.Ui.", StringComparison.Ordinal));

    private static IEnumerable<Type> UsedTypes(Type type)
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        foreach (Type related in Expand(type.BaseType).Concat(type.GetInterfaces().SelectMany(Expand)))
            yield return related;

        foreach (FieldInfo field in type.GetFields(all))
            foreach (Type used in Expand(field.FieldType))
                yield return used;

        foreach (PropertyInfo property in type.GetProperties(all))
            foreach (Type used in Expand(property.PropertyType))
                yield return used;

        foreach (MethodBase method in type.GetMethods(all).Cast<MethodBase>().Concat(type.GetConstructors(all)))
        {
            if (method is MethodInfo info)
            {
                foreach (Type used in Expand(info.ReturnType))
                    yield return used;
            }

            foreach (ParameterInfo parameter in method.GetParameters())
                foreach (Type used in Expand(parameter.ParameterType))
                    yield return used;

            MethodBody? body = method.GetMethodBody();
            if (body is null)
                continue;

            foreach (LocalVariableInfo local in body.LocalVariables)
                foreach (Type used in Expand(local.LocalType))
                    yield return used;

            foreach (MemberInfo member in MembersTouchedBy(method, body))
            {
                foreach (Type used in Expand(member.DeclaringType))
                    yield return used;

                switch (member)
                {
                    case MethodInfo called:
                        foreach (Type used in Expand(called.ReturnType).Concat(called.GetParameters().SelectMany(parameter => Expand(parameter.ParameterType))))
                            yield return used;
                        break;
                    case FieldInfo loaded:
                        foreach (Type used in Expand(loaded.FieldType))
                            yield return used;
                        break;
                    case Type token:
                        foreach (Type used in Expand(token))
                            yield return used;
                        break;
                }
            }
        }
    }

    // The type itself, its element type, and every generic argument, recursively.
    private static IEnumerable<Type> Expand(Type? type)
    {
        if (type is null)
            yield break;

        yield return type;

        if (type.HasElementType)
        {
            foreach (Type used in Expand(type.GetElementType()))
                yield return used;
        }

        if (type.IsGenericType)
        {
            foreach (Type argument in type.GetGenericArguments())
                foreach (Type used in Expand(argument))
                    yield return used;
        }
    }

    // Walks the IL with the operand size of every opcode and resolves each member, field and type token.
    private static IEnumerable<MemberInfo> MembersTouchedBy(MethodBase method, MethodBody body)
    {
        byte[] il = body.GetILAsByteArray() ?? [];
        Type[]? typeArguments = method.DeclaringType is { IsGenericType: true } declaring ? declaring.GetGenericArguments() : null;
        Type[]? methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;
        Module module = method.Module;

        int position = 0;
        while (position < il.Length)
        {
            short value = il[position++];
            if (value == 0xFE)
                value = (short)(0xFE00 | il[position++]);

            OpCode opCode = OpCodesByValue[value];
            int operandStart = position;
            position += opCode.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + (4 * BitConverter.ToInt32(il, operandStart)),
                _ => 4,
            };

            if (opCode.OperandType is OperandType.InlineMethod or OperandType.InlineField or OperandType.InlineType or OperandType.InlineTok)
                yield return module.ResolveMember(BitConverter.ToInt32(il, operandStart), typeArguments, methodArguments)!;
        }
    }

    // Sample types for the scan itself; they are not view models and sit outside the scanned namespace.
    private static class FieldViolation
    {
        internal static System.Windows.Window? Held { get; set; }
    }

    private static class BodyViolation
    {
        internal static System.Windows.Application? Touch() => System.Windows.Application.Current;
    }

    private static class CommandOnly
    {
        internal static bool Run(ICommand command) => command.CanExecute(null);
    }
}
