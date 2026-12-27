namespace PsychomotorTesting.Core.Scoring;

public sealed record ScoredItem(string Name, double Score, string Grade, string Performance);

public sealed record ModuleScore(string Code, string Name, double Score, string Grade, string Performance, IReadOnlyList<ScoredItem> Components);

public sealed record DtMeasures(double Normal, double Stress, double Recovery);
public sealed record TwoHandMeasures(double MeanSeconds, double MeanErrorPercent);
// Medians of the valid responses (null without a valid response) and the number of valid responses.
public sealed record ZbaMeasures(double? Mdt, int TimeValid, double? Mdd, int DirectionValid);

// A module that is missing, incomplete or invalid is null and gives no overall score.
public sealed record AssessmentMeasures(DtMeasures? Dt, double? SignalDPrime, TwoHandMeasures? TwoHand, ZbaMeasures? Zba, double? CogAccuracy);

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

    public static AssessmentScore Score(ReferenceData reference, AssessmentMeasures m)
    {
        var modules = new ModuleScore?[ModuleCount];
        if (m.Dt is { } dt)
        {
            double n = reference.Score(ScoreMetric.DtNormal, dt.Normal, false);
            double s = reference.Score(ScoreMetric.DtStress, dt.Stress, false);
            double r = reference.Score(ScoreMetric.DtRecovery, dt.Recovery, false);
            modules[0] = Module(0, (n + s + r) / 3, Item("Normal phase", n), Item("Stress phase", s), Item("Recovery phase", r));
        }
        if (m.SignalDPrime is double dp)
            modules[1] = Module(1, reference.Score(ScoreMetric.SignalDPrime, dp, false));
        if (m.TwoHand is { } th)
        {
            double d = reference.Score(ScoreMetric.TwoHandDuration, th.MeanSeconds, true);
            double e = reference.Score(ScoreMetric.TwoHandError, th.MeanErrorPercent, true);
            modules[2] = Module(2, (d + e) / 2, Item("Mean duration", d), Item("Mean error duration", e));
        }
        if (m.Zba is { } z)
        {
            double t = ZbaScoring.ComponentScore(z.Mdt is double a ? reference.Score(ScoreMetric.ZbaMdt, a, true) : null, z.TimeValid, ZbaScoring.Trials);
            double p = ZbaScoring.ComponentScore(z.Mdd is double b ? reference.Score(ScoreMetric.ZbaMdd, b, true) : null, z.DirectionValid, ZbaScoring.DirectionTrials);
            modules[3] = Module(3, (t + p) / 2, Item("Time anticipation (MDT)", t), Item("Direction anticipation (MDD)", p));
        }
        if (m.CogAccuracy is double c)
            modules[4] = Module(4, reference.Score(ScoreMetric.CogAccuracy, c, false));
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
