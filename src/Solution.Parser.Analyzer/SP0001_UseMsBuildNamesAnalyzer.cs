using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Solution.Parser.Analyzer
{
    /// <summary>
    /// SP0001: a string literal is passed where <c>MsBuildNames</c> has a constant for it, as in
    /// <c>file.ItemsOf("PackageReference")</c>. A parameter takes part by carrying <c>[MsBuildName(kind)]</c>, so a
    /// new method of the API is covered the moment it is marked, without touching this analyzer.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class SP0001_UseMsBuildNamesAnalyzer : DiagnosticAnalyzer
    {
        public const string DiagnosticId = "SP0001";

        /// <summary>The key of the diagnostic property that lists the matching constants, as <c>Item.PackageReference|...</c>.</summary>
        public const string ConstantsProperty = "Constants";

        public const char ConstantsSeparator = '|';

        private static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(
            DiagnosticId,
            "Use the MsBuildNames constant",
            "'{0}' is MsBuildNames.{1}, use the constant instead of the string",
            "Usage",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            description: "A name MSBuild knows is written once, as a constant of MsBuildNames, not repeated as a string in every rule.");

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(OnCompilationStart);
        }

        private static void OnCompilationStart(CompilationStartAnalysisContext context)
        {
            var namesType = context.Compilation.GetTypeByMetadataName(MsBuildNameConstants.NamesTypeName);
            var attributeType = context.Compilation.GetTypeByMetadataName(MsBuildNameConstants.AttributeTypeName);

            if (namesType is null || attributeType is null)
            {
                return;
            }

            context.RegisterOperationAction(operationContext => Analyze(operationContext, namesType, attributeType), OperationKind.Invocation);
        }

        private static void Analyze(OperationAnalysisContext context,
                                    INamedTypeSymbol namesType,
                                    INamedTypeSymbol attributeType)
        {
            var invocation = (IInvocationOperation)context.Operation;

            foreach (var argument in invocation.Arguments)
            {
                var kinds = KindsOf(argument.Parameter, attributeType);

                if (kinds is null || Unwrap(argument.Value) is not ILiteralOperation { ConstantValue: { HasValue: true, Value: string name } } literal)
                {
                    continue;
                }

                var constants = MsBuildNameConstants.Find(namesType, kinds.Value, name);

                if (constants.Count == 0)
                {
                    continue;
                }

                var properties = ImmutableDictionary<string, string?>.Empty.Add(ConstantsProperty, string.Join(ConstantsSeparator.ToString(), constants));

                context.ReportDiagnostic(Diagnostic.Create(Rule, literal.Syntax.GetLocation(), properties, name, constants[0]));
            }
        }

        private static IOperation Unwrap(IOperation operation)
        {
            while (operation is IConversionOperation conversion)
            {
                operation = conversion.Operand;
            }

            return operation;
        }

        private static int? KindsOf(IParameterSymbol? parameter,
                                    INamedTypeSymbol attributeType)
        {
            var attribute = parameter?.GetAttributes().FirstOrDefault(data => SymbolEqualityComparer.Default.Equals(data.AttributeClass, attributeType));

            return attribute is { ConstructorArguments.Length: 1 } && attribute.ConstructorArguments[0].Value is int kinds ? kinds : null;
        }
    }
}
