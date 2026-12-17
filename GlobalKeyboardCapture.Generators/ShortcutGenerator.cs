using System.Collections.Immutable;
using System.Text;
using GlobalKeyboardCapture.Maui.Core.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace GlobalKeyboardCapture.Generators;

[Generator(LanguageNames.CSharp)]
public sealed class ShortcutGenerator : IIncrementalGenerator
{
    private const string AttributeName = "GlobalKeyboardCapture.Maui.Generated.KeyboardShortcutAttribute";
    private static readonly DiagnosticDescriptor InvalidMethod = new("GKC001", "Invalid shortcut method",
        "'{0}' must be an instance method on a top-level non-generic partial class, returning void() or Task(CancellationToken)",
        "Keyboard", DiagnosticSeverity.Error, true);
    private static readonly DiagnosticDescriptor InvalidGesture = new("GKC002", "Invalid gesture",
        "Invalid keyboard gesture '{0}'", "Keyboard", DiagnosticSeverity.Error, true);
    private static readonly DiagnosticDescriptor Duplicate = new("GKC003", "Duplicate shortcut",
        "Gesture '{0}' is already registered in this class", "Keyboard", DiagnosticSeverity.Error, true);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        context.RegisterPostInitializationOutput(static output =>
        {
            output.AddSource("KeyboardShortcutAttribute.g.cs", """
                namespace GlobalKeyboardCapture.Maui.Generated
                {
                    [global::System.AttributeUsage(global::System.AttributeTargets.Method, Inherited = false)]
                    internal sealed class KeyboardShortcutAttribute : global::System.Attribute
                    {
                        public KeyboardShortcutAttribute(string gesture) { Gesture = gesture; }
                        public string Gesture { get; }
                    }
                }
                """);
            output.AddSource("ShortcutLease.g.cs", """
                namespace GlobalKeyboardCapture.Maui.Generated
                {
                    internal sealed class ShortcutLease : global::System.IDisposable
                    {
                        private readonly global::System.Collections.Generic.Stack<global::System.IDisposable> _items = new();
                        internal void Add(global::System.IDisposable item) => _items.Push(item);
                        public void Dispose()
                        {
                            lock (_items)
                                while (_items.Count != 0) _items.Pop().Dispose();
                        }
                    }
                }
                """);
        });
        var methods = context.SyntaxProvider.ForAttributeWithMetadataName(AttributeName,
            static (node, _) => node is MethodDeclarationSyntax,
            static (match, _) => (IMethodSymbol)match.TargetSymbol);
        context.RegisterSourceOutput(methods.Collect(), Emit);
    }

    private static void Emit(SourceProductionContext context, ImmutableArray<IMethodSymbol> methods)
    {
        foreach (var group in methods.GroupBy(m => m.ContainingType.ToDisplayString()))
        {
            var type = group.First().ContainingType;
            var statements = new StringBuilder();
            var seen = new HashSet<(KeyboardKey, char?, KeyModifiers)>();
            foreach (var method in group)
            {
                var location = method.Locations.FirstOrDefault();
                var asyncMethod = method.ReturnType.ToDisplayString() == "System.Threading.Tasks.Task"
                    && method.Parameters.Length == 1 && method.Parameters[0].RefKind == RefKind.None
                    && method.Parameters[0].Type.ToDisplayString() == "System.Threading.CancellationToken";
                if (method.IsStatic || method.IsGenericMethod || method.IsAbstract || type.IsGenericType
                    || type.IsFileLocal || type.ContainingType != null || type.IsRecord || type.TypeKind != TypeKind.Class
                    || !type.DeclaringSyntaxReferences.All(r => r.GetSyntax() is ClassDeclarationSyntax c
                        && c.Modifiers.Any(SyntaxKind.PartialKeyword))
                    || (!asyncMethod && (!method.ReturnsVoid || method.IsAsync || method.Parameters.Length != 0)))
                {
                    context.ReportDiagnostic(Diagnostic.Create(InvalidMethod, location, method.Name));
                    continue;
                }

                var attribute = method.GetAttributes().First(a => a.AttributeClass?.ToDisplayString() == AttributeName);
                var text = attribute.ConstructorArguments.FirstOrDefault().Value as string;
                if (!KeyGestureSyntax.TryParse(text, out var key, out var character, out var modifiers))
                {
                    context.ReportDiagnostic(Diagnostic.Create(InvalidGesture, location, text));
                    continue;
                }
                if (!seen.Add((key, character, modifiers)))
                {
                    context.ReportDiagnostic(Diagnostic.Create(Duplicate, location, text));
                    continue;
                }

                var target = "this.@" + method.Name;
                if (asyncMethod)
                    statements.AppendLine($"            lease.Add(handler.RegisterHotkeyAsync({SymbolDisplay.FormatLiteral(text!, true)}, {target}));");
                else
                {
                    const string models = "global::GlobalKeyboardCapture.Maui.Core.Models.";
                    var value = character.HasValue ? SymbolDisplay.FormatLiteral(character.Value, true) : models + "KeyboardKey." + key;
                    statements.AppendLine($"            lease.Add(handler.RegisterHotkey(new {models}KeyGesture({value}, ({models}KeyModifiers){(int)modifiers}), {target}));");
                }
            }
            if (statements.Length == 0) continue;
            var ns = type.ContainingNamespace.IsGlobalNamespace ? "" : $"namespace {type.ContainingNamespace.ToDisplayString()};";
            context.AddSource(group.Key + ".Keyboard.g.cs", $$"""
                #nullable enable
                {{ns}}
                partial class @{{type.Name}}
                {
                    /// <summary>Registers the declared shortcuts and returns their shared lifetime.</summary>
                    public global::System.IDisposable RegisterKeyboardShortcuts(global::GlobalKeyboardCapture.Maui.Handlers.HotkeyHandler handler)
                    {
                        global::System.ArgumentNullException.ThrowIfNull(handler);
                        var lease = new global::GlobalKeyboardCapture.Maui.Generated.ShortcutLease();
                        try
                        {
                {{statements}}
                            return lease;
                        }
                        catch
                        {
                            lease.Dispose();
                            throw;
                        }
                    }
                }
                """);
        }
    }
}
