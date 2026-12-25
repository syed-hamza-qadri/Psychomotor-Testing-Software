namespace PsychomotorTesting.Desktop.Views.Preview;

internal sealed record ModuleDefinition(string Code, string Name, string Description, string Controls);
internal static class PreviewModules
{
    internal static readonly ModuleDefinition[] All =
    [
        new("DT", "Determination Test", "Respond to visual and audible stimuli using the indicated controls.", "Colour buttons, audio buttons and foot pedals"),
        new("SIGNAL", "Signal Detection", "Identify the designated target patterns among other signals.", "Green / red response and audio controls"),
        new("2HAND", "Two-Hand Coordination", "Guide the cursor using both joystick axes.", "Left and right analog joysticks"),
        new("ZBA", "Time and Movement Anticipation", "Estimate the time and position of the moving object after it disappears.", "Green time response; green/red position; black confirmation"),
        new("COG", "Cognitrone", "Compare a reference figure with the presented alternatives.", "Green = yes; red = no")
    ];
}

internal sealed record PreviewCandidate(string Id, string Name, string Department, string BirthDate,
    string Gender, string NormGroup, bool Consent, string Notes, string Registered, long Revision = 0, string Cnic = "", string Mobile = "")
{
    public string ConsentStatus => Consent ? (Revision > 0 ? "Recorded" : "Recorded (preview)") : "Not recorded";
    public string Display => $"{Id} — {Name}";
}
internal sealed record PreviewSession(string Id, string CandidateId, string Candidate, string Mode,
    string Date, string Status, string Reason, string Modules)
{
    public string ModuleNames => string.Join(", ", PreviewModules.All
        .Where(m => Modules.Split(", ").Contains(m.Code)).Select(m => m.Name));
}
internal sealed record PreviewAccount(string Username, string Role, string Status);
internal sealed record ModuleResultRow(string Module, string Raw, string Percentile, string Grade, string Status);
