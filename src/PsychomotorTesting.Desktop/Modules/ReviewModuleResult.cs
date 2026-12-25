using System.Text.Json;
namespace PsychomotorTesting.Desktop.Modules;
internal sealed record ReviewModuleResult(string Code,bool Completed,string Summary,string Payload,bool PracticeSkipped=false,string? EndReason=null,long VerifiedGeneration=-1)
{
    internal static ReviewModuleResult Create(string code,bool complete,string summary,object payload)
        => new(code,complete,summary,JsonSerializer.Serialize(payload));
}
