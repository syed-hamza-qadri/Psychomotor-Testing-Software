namespace PsychomotorTesting.Core.Scoring;

// Module measures from the client document "Workflow and Scoring v1.1".
public static class SignalScoring
{
    // d prime = z(hit rate) minus z(false alarm rate), with the log linear correction:
    // hit rate = (hits + 0.5) / (targets + 1), false alarm rate = (false alarm intervals + 0.5) / (non target intervals + 1).
    // For 40 targets among 480 intervals this is (hits + 0.5) / 41 and (false alarm intervals + 0.5) / 441.
    public static double? DPrime(int hits, int targets, int falseAlarmIntervals, int nonTargetIntervals)
    {
        if (targets <= 0 || nonTargetIntervals <= 0) return null;
        if (hits < 0 || hits > targets || falseAlarmIntervals < 0 || falseAlarmIntervals > nonTargetIntervals) return null;
        double hitRate = (hits + 0.5) / (targets + 1);
        double falseAlarmRate = (falseAlarmIntervals + 0.5) / (nonTargetIntervals + 1);
        return NormalDistribution.InverseCdf(hitRate) - NormalDistribution.InverseCdf(falseAlarmRate);
    }
}

public readonly record struct TwoHandRunMeasure(int Run, bool Comparable, double DurationSeconds, double ErrorPercent);

public sealed record TwoHandMeans(double MeanDurationSeconds, double MeanErrorPercent);

public static class TwoHandScoring
{
    public const int ScoredRuns = 10;

    // Mean duration and mean error percent of the ten scored runs. All ten runs must be present,
    // numbered 1 to 10 once each, and comparable. Otherwise there is no result (null).
    public static TwoHandMeans? Means(IReadOnlyList<TwoHandRunMeasure> runs)
    {
        if (runs.Count != ScoredRuns) return null;
        var seen = new bool[ScoredRuns + 1];
        double duration = 0, error = 0;
        foreach (var run in runs)
        {
            if (run.Run < 1 || run.Run > ScoredRuns || seen[run.Run] || !run.Comparable) return null;
            if (!double.IsFinite(run.DurationSeconds) || !double.IsFinite(run.ErrorPercent) || run.DurationSeconds < 0 || run.ErrorPercent < 0) return null;
            seen[run.Run] = true;
            duration += run.DurationSeconds;
            error += run.ErrorPercent;
        }
        return new TwoHandMeans(duration / ScoredRuns, error / ScoredRuns);
    }
}
