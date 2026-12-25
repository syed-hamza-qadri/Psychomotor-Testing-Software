namespace PsychomotorTesting.Desktop.Views.Preview;

// One module of a report: a title, a one line result, a status line, detail lines ("Label: value" or a plain note)
// and, for Two Hand Coordination only, the ten comparable run durations for the bar chart.
internal sealed record ReportSection(string Title,string Summary,string Status,string[] Lines,double?[]? RunTimes=null);

// Everything a printed report needs. It holds text only, so a report can be built and tested without any window.
internal sealed record AssessmentReport(string Organization,string Candidate,string CandidateId,string Session,string Date,string Mode,string Norm,string Status,string Reason,string Warning,string Interpretation,ReportSection[] Sections,bool Demo,string Product="");
