// Stand ins for two types that live in projects needing Windows or database packages.
namespace PsychomotorTesting.Infrastructure.Authentication
{
    public sealed record AssessmentModuleSummary(string Code,bool Completed,string Summary,string Payload);
}
namespace PsychomotorTesting.Desktop
{
    internal static class DiagnosticLog{internal static void Fault(string operation,Exception ex){}}
}
