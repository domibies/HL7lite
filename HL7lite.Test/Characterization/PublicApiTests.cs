using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Xunit;

namespace HL7lite.Test.Characterization
{
    /// <summary>
    /// Guards the public API surface. Any difference from PublicApi.approved.txt fails the build;
    /// regenerate with HL7LITE_UPDATE_API=1 only after the change has been approved.
    /// </summary>
    public class PublicApiTests
    {
        private const string ApprovedFile = "PublicApi.approved.txt";

        [Fact]
        public void PublicApi_MatchesApprovedBaseline()
        {
            var actual = Describe(typeof(Message).Assembly);
            var sourcePath = Path.Combine(SourceDirectory(), "..", ApprovedFile);

            if (Environment.GetEnvironmentVariable("HL7LITE_UPDATE_API") == "1")
            {
                File.WriteAllText(sourcePath, actual);
                return;
            }

            var approvedPath = Path.Combine(AppContext.BaseDirectory, ApprovedFile);
            var approved = File.ReadAllText(approvedPath).Replace("\r\n", "\n");
            var approvedLines = new HashSet<string>(approved.Split('\n'));
            var actualLines = new HashSet<string>(actual.Split('\n'));
            var removed = approvedLines.Except(actualLines).OrderBy(l => l, StringComparer.Ordinal).ToList();
            var added = actualLines.Except(approvedLines).OrderBy(l => l, StringComparer.Ordinal).ToList();

            Assert.True(removed.Count == 0 && added.Count == 0,
                "Public API changed.\nRemoved:\n  " + string.Join("\n  ", removed) + "\nAdded:\n  " + string.Join("\n  ", added));
        }

        private static string SourceDirectory([CallerFilePath] string path = null) => Path.GetDirectoryName(path);

        private static string Describe(Assembly assembly)
        {
            var lines = new List<string>();
            foreach (var type in assembly.GetTypes().Where(IsVisible))
            {
                var typeName = Name(type);
                var kind = type.IsInterface ? "interface" : type.IsEnum ? "enum" : type.IsValueType ? "struct"
                    : typeof(Delegate).IsAssignableFrom(type) ? "delegate" : "class";
                var modifiers = type.IsAbstract && type.IsSealed ? "static " : type.IsAbstract && !type.IsInterface ? "abstract " : type.IsSealed && !type.IsValueType ? "sealed " : "";
                var bases = new List<string>();
                if (type.BaseType != null && type.BaseType != typeof(object) && type.BaseType != typeof(ValueType) && type.BaseType != typeof(Enum))
                    bases.Add(Name(type.BaseType));
                // Interfaces inherited from the base type differ between runtimes; list only the type's own
                var inherited = type.BaseType?.GetInterfaces() ?? Type.EmptyTypes;
                bases.AddRange(type.GetInterfaces().Except(inherited).Select(Name).OrderBy(n => n, StringComparer.Ordinal));
                lines.Add($"{modifiers}{kind} {typeName}" + (bases.Count > 0 ? " : " + string.Join(", ", bases) : ""));

                const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
                foreach (var member in type.GetMembers(flags))
                {
                    var text = Describe(member);
                    if (text != null)
                        lines.Add($"{typeName}: {text}");
                }
            }

            lines.Sort(StringComparer.Ordinal);
            return string.Join("\n", lines) + "\n";
        }

        private static bool IsVisible(Type type) =>
            type.IsPublic || (type.IsNested && (type.IsNestedPublic || type.IsNestedFamily || type.IsNestedFamORAssem) && IsVisible(type.DeclaringType));

        private static bool IsVisible(MethodBase method) =>
            method != null && (method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly);

        private static string Access(MethodBase method) => method.IsPublic ? "public" : "protected";

        private static string Modifiers(MethodBase method)
        {
            if (method.IsStatic) return " static";
            if (method.IsAbstract) return " abstract";
            if (method.IsVirtual && !method.IsFinal)
                return method is MethodInfo mi && mi.GetBaseDefinition() != mi ? " override" : " virtual";
            return "";
        }

        private static string Describe(MemberInfo member)
        {
            switch (member)
            {
                case ConstructorInfo ctor when IsVisible(ctor) && !ctor.IsStatic:
                    return $"{Access(ctor)} .ctor({Parameters(ctor.GetParameters())})";
                case MethodInfo method when IsVisible(method) && !method.IsSpecialName:
                    var generic = method.IsGenericMethodDefinition ? "<" + string.Join(", ", method.GetGenericArguments().Select(Name)) + ">" : "";
                    return $"{Access(method)}{Modifiers(method)} {Name(method.ReturnType)} {method.Name}{generic}({Parameters(method.GetParameters())})";
                case MethodInfo op when IsVisible(op) && op.IsSpecialName && op.Name.StartsWith("op_", StringComparison.Ordinal):
                    return $"{Access(op)} static {Name(op.ReturnType)} {op.Name}({Parameters(op.GetParameters())})";
                case PropertyInfo property:
                    var getter = IsVisible(property.GetMethod) ? property.GetMethod : null;
                    var setter = IsVisible(property.SetMethod) ? property.SetMethod : null;
                    var accessor = getter ?? setter;
                    if (accessor == null) return null;
                    var index = property.GetIndexParameters();
                    var name = index.Length > 0 ? $"this[{Parameters(index)}]" : property.Name;
                    var accessors = (getter != null ? $" {Access(getter)} get;" : "") + (setter != null ? $" {Access(setter)} set;" : "");
                    return $"property{Modifiers(accessor)} {Name(property.PropertyType)} {name} {{{accessors} }}";
                case FieldInfo field when field.IsPublic || field.IsFamily || field.IsFamilyOrAssembly:
                    if (field.DeclaringType.IsEnum && field.IsSpecialName) return null;
                    var fieldKind = field.IsLiteral ? "const" : field.IsStatic ? "static field" : "field";
                    var value = field.IsLiteral ? " = " + Convert.ToString(field.GetRawConstantValue(), System.Globalization.CultureInfo.InvariantCulture) : "";
                    return $"{(field.IsPublic ? "public" : "protected")} {fieldKind}{(field.IsInitOnly ? " readonly" : "")} {Name(field.FieldType)} {field.Name}{value}";
                case EventInfo evt when IsVisible(evt.AddMethod):
                    return $"event {Name(evt.EventHandlerType)} {evt.Name}";
                default:
                    return null;
            }
        }

        private static string Parameters(ParameterInfo[] parameters) =>
            string.Join(", ", parameters.Select(p =>
                (p.IsOut ? "out " : p.ParameterType.IsByRef ? "ref " : "") + Name(p.ParameterType) + " " + p.Name
                + (p.HasDefaultValue ? " = " + (p.DefaultValue == null ? "null" : Convert.ToString(p.DefaultValue, System.Globalization.CultureInfo.InvariantCulture)) : "")));

        private static string Name(Type type)
        {
            if (type.IsByRef) return Name(type.GetElementType());
            if (type.IsArray) return Name(type.GetElementType()) + "[]";
            if (type.IsGenericParameter) return type.Name;
            var sb = new StringBuilder();
            if (type.IsNested) sb.Append(Name(type.DeclaringType)).Append('.');
            else if (!string.IsNullOrEmpty(type.Namespace)) sb.Append(type.Namespace).Append('.');
            if (type.IsGenericType)
            {
                var tick = type.Name.IndexOf('`');
                sb.Append(tick < 0 ? type.Name : type.Name.Substring(0, tick));
                var own = type.GetGenericArguments().Skip(type.IsNested ? type.DeclaringType.GetGenericArguments().Length : 0).ToArray();
                if (own.Length > 0) sb.Append('<').Append(string.Join(", ", own.Select(Name))).Append('>');
            }
            else sb.Append(type.Name);
            return sb.ToString();
        }
    }
}
