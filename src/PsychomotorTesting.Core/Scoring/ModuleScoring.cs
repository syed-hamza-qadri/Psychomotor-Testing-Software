namespace PsychomotorTesting.Core.Scoring;

public static class DtScoring
{
    public const int CuesPerPhase = 135;

    // On time correct answers of one phase. Late, wrong or missing answers get no credit.
    public static double? PhaseAccuracy(int onTimeCorrect, int cues) =>
        cues == CuesPerPhase && onTimeCorrect >= 0 && onTimeCorrect <= cues ? 100.0 * onTimeCorrect / cues : null;
}

public static class SignalScoring
{
    public const int Targets = 40, NonTargets = 200;

    // d prime = z(hit rate) minus z(false alarm rate), with the log linear correction:
    // hit rate = (hits + 0.5) / (targets + 1), false alarm rate = (false alarm intervals + 0.5) / (non target intervals + 1).
    // For 40 targets and 200 non targets the denominators are 41 and 201.
    public static double? DPrime(int hits, int targets, int falseAlarmIntervals, int nonTargetIntervals)
    {
        if (targets <= 0 || nonTargetIntervals <= 0) return null;
        if (hits < 0 || hits > targets || falseAlarmIntervals < 0 || falseAlarmIntervals > nonTargetIntervals) return null;
        double hitRate = (hits + 0.5) / (targets + 1);
        double falseAlarmRate = (falseAlarmIntervals + 0.5) / (nonTargetIntervals + 1);
        return NormalDistribution.InverseCdf(hitRate) - NormalDistribution.InverseCdf(falseAlarmRate);
    }
}

// One scored run. A run that timed out is kept with its measured values.
public readonly record struct TwoHandRun(int Run, double Seconds, double ErrorPercent, bool TimedOut);

public readonly record struct TwoHandAdjusted(double Seconds, double ErrorPercent);

public sealed record TwoHandResult(double MeanSeconds, double MeanErrorPercent, double TrainabilityTimePercent,
    double TrainabilityErrorPoints, int Timeouts, IReadOnlyList<TwoHandAdjusted> Runs);

public static class TwoHandScoring
{
    public const int ScoredRuns = 10;

    // Adjusted T = T + (cap - T) x E / 100 and adjusted E = E. A timeout is adjusted T = cap and adjusted E = 100.
    public static TwoHandAdjusted Adjust(TwoHandRun run, double capSeconds) =>
        run.TimedOut ? new(capSeconds, 100) : new(run.Seconds + (capSeconds - run.Seconds) * run.ErrorPercent / 100, run.ErrorPercent);

    // All ten outcomes are used. Runs must be numbered 1 to 10 once each. Otherwise there is no result.
    public static TwoHandResult? Evaluate(IReadOnlyList<TwoHandRun> runs, double capSeconds)
    {
        if (runs.Count != ScoredRuns || !(capSeconds > 0)) return null;
        var adjusted = new TwoHandAdjusted[ScoredRuns];
        var seen = new bool[ScoredRuns + 1];
        int timeouts = 0;
        foreach (var run in runs)
        {
            if (run.Run < 1 || run.Run > ScoredRuns || seen[run.Run]) return null;
            if (!double.IsFinite(run.Seconds) || !double.IsFinite(run.ErrorPercent) || run.Seconds < 0 || run.ErrorPercent < 0 || run.ErrorPercent > 100) return null;
            seen[run.Run] = true;
            var item = Adjust(run with { Seconds = Math.Min(run.Seconds, capSeconds) }, capSeconds);
            adjusted[run.Run - 1] = item;
            if (run.TimedOut) timeouts++;
        }
        double t = adjusted.Average(x => x.Seconds), e = adjusted.Average(x => x.ErrorPercent);
        double first = adjusted[0].Seconds, last = adjusted[ScoredRuns - 1].Seconds;
        double trainTime = first > 0 ? 100 * (first - last) / first : 0;
        return new TwoHandResult(t, e, trainTime, adjusted[0].ErrorPercent - adjusted[ScoredRuns - 1].ErrorPercent, timeouts, adjusted);
    }
}

public static class ZbaScoring
{
    public const int Trials = 48;
    // Only the second phase asks for a position, so a direction score can use at most 24 responses.
    public const int DirectionTrials = 24;

    public static double? Median(IReadOnlyList<double> values)
    {
        if (values.Count == 0) return null;
        var sorted = values.Where(double.IsFinite).Order().ToArray();
        if (sorted.Length != values.Count) return null;
        int mid = sorted.Length / 2;
        return sorted.Length % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
    }

    // Normalised score of the median of the valid responses, multiplied by valid / trials.
    // A component without a valid response scores 0.
    public static double ComponentScore(double? normalised, int valid, int trials) =>
        valid <= 0 || normalised is null || trials <= 0 ? 0 : Math.Clamp(normalised.Value, 0, 100) * Math.Min(valid, trials) / trials;
}

public static class CogScoring
{
    public const int Items = 200, MatchItems = 80, NonMatchItems = 120;

    public static double? Accuracy(int correctMatches, int correctRejections) =>
        correctMatches >= 0 && correctMatches <= MatchItems && correctRejections >= 0 && correctRejections <= NonMatchItems
            ? 100.0 * (correctMatches + correctRejections) / Items : null;

    // Decision speed remark. It is shown only when all 200 items were answered, nothing was omitted or restarted,
    // and the accuracy is at least 85 % in both categories. Otherwise the reason is returned.
    public static (string? Remark, string? Withheld) SpeedRemark(double meanSeconds, int answered, int omissions, int restarted, int correctMatches, int correctRejections)
    {
        if (answered != Items) return (null, "Not all 200 items were answered.");
        if (omissions > 0) return (null, "There were omissions.");
        if (restarted > 0) return (null, "A scored exposure was restarted.");
        if (100.0 * correctMatches / MatchItems < 85 || 100.0 * correctRejections / NonMatchItems < 85)
            return (null, "Accuracy is below 85 % in at least one category.");
        string remark = meanSeconds <= 2 ? "Very quick" : meanSeconds <= 3 ? "Good" : meanSeconds <= 4 ? "Normal" :
            meanSeconds <= 5 ? "Slightly delayed" : meanSeconds <= 6 ? "Delayed" : "Significantly delayed";
        return (remark, null);
    }
}
