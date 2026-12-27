namespace PsychomotorTesting.Core.Scoring;

public sealed record ScoredItem(string Name, double Score, string Grade, string Performance);

public sealed record ModuleScore(string Code, string Name, double Score, string Grade, string Performance, IReadOnlyList<ScoredItem> Components);

public sealed record DtMeasures(double Normal, double Stress, double Recovery);

// A module that is missing, incomplete or invalid is null and gives no overall score.
public sealed record AssessmentMeasures(DtMeasures? Dt, double? Signal, TwoHandResult? TwoHand, ZbaResult? Zba, double? Cog);

public sealed record AssessmentScore(IReadOnlyList<ModuleScore?> Modules, ScoredItem? Overall);

public static class AssessmentScoring
{
    public const int ModuleCount = 5;
    public static readonly string[] ModuleNames = ["Determination Test", "Signal Detection", "Two Hand Coordination", "Time and Movement Anticipation", "Cognitrone"];
    public static readonly string[] ModuleCodes = ["DT", "SIGNAL", "2HAND", "ZBA", "COG"];

    private static ScoredItem Item(string name, double score)
    {
        var (grade, performance) = Grades.Lookup(score);
        return new ScoredItem(name, score, grade, performance);
    }

    private static ModuleScore Module(int index, double score, params ScoredItem[] components)
    {
        var (grade, performance) = Grades.Lookup(score);
        return new ModuleScore(ModuleCodes[index], ModuleNames[index], score, grade, performance, components);
    }

    public static AssessmentScore Score(AssessmentMeasures m)
    {
        var modules = new ModuleScore?[ModuleCount];
        if (m.Dt is { } dt)
            modules[0] = Module(0, (dt.Normal + dt.Stress + dt.Recovery) / 3, Item("Normal phase", dt.Normal), Item("Stress phase", dt.Stress), Item("Recovery phase", dt.Recovery));
        if (m.Signal is double sg)
            modules[1] = Module(1, sg);
        if (m.TwoHand is { } th)
            modules[2] = Module(2, th.Score, Item("Mean duration score (D)", th.MeanDuration), Item("Mean error score (A)", th.MeanAccuracy));
        if (m.Zba is { } z)
            modules[3] = Module(3, z.Final, Item("Phase 1 time (T1)", z.T1), Item("Phase 2 time (T2)", z.T2), Item("Phase 2 direction (D2)", z.D2), Item("Phase 2 combined", z.Phase2));
        if (m.Cog is double c)
            modules[4] = Module(4, c);
        return new AssessmentScore(modules, Overall(modules.Select(x => x?.Score).ToArray()));
    }

    // Equal weights of 20 %. Unrounded module scores are averaged. No partial overall score.
    public static ScoredItem? Overall(IReadOnlyList<double?> moduleScores)
    {
        if (moduleScores.Count != ModuleCount) return null;
        double sum = 0;
        foreach (var score in moduleScores)
        {
            if (score is null || !double.IsFinite(score.Value) || score.Value < 0 || score.Value > 100) return null;
            sum += score.Value;
        }
        return Item("Overall assessment", sum / ModuleCount);
    }
}
