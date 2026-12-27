namespace PsychomotorTesting.Core.Scoring;

public static class DtScoring
{
    public const int CuesPerPhase = 135;

    // Phase score = 100 x on time correct answers / 135. Late, wrong or missing answers get no credit.
    public static double? PhaseScore(int onTimeCorrect, int cues) =>
        cues == CuesPerPhase && onTimeCorrect >= 0 && onTimeCorrect <= cues ? 100.0 * onTimeCorrect / cues : null;
}

public static class SignalScoring
{
    public const int Targets = 40, NonTargets = 200;

    // H = target intervals with a hit, F = distinct non target intervals with a false alarm.
    // Signal = clamp(100 x (H / 40 - F / 200), 0, 100).
    public static double? Score(int hits, int falseAlarmIntervals) =>
        hits < 0 || hits > Targets || falseAlarmIntervals < 0 || falseAlarmIntervals > NonTargets ? null :
        Grades.Clamp(100.0 * ((double)hits / Targets - (double)falseAlarmIntervals / NonTargets));
}

// One scored run. T is the actual duration, E the share of the time outside the path. A run that timed out keeps its measured values.
public readonly record struct TwoHandRun(int Run, double Seconds, double ErrorPercent, bool TimedOut, int Mistakes = 0);

public sealed record TwoHandRunScore(int Run, double Duration, double Accuracy, double Score);

public sealed record TwoHandTrainability(double? DurationPercent, double ErrorPoints, int FirstMistakes, int LastMistakes,
    bool FirstCompleted, bool LastCompleted);

public sealed record TwoHandResult(double MeanDuration, double MeanAccuracy, double Score, int Timeouts,
    IReadOnlyList<TwoHandRunScore> Runs, TwoHandTrainability Trainability);

public static class TwoHandScoring
{
    public const int ScoredRuns = 10;
    public const double LimitSeconds = 180;

    private static readonly (double T, double D)[] Anchors = [(20, 100), (30, 90), (45, 80), (60, 70), (90, 60), (180, 0)];

    // Duration score D, interpolated linearly between the anchors of the specification.
    public static double Duration(double seconds)
    {
        if (seconds <= Anchors[0].T) return 100;
        for (int i = 1; i < Anchors.Length; i++)
        {
            var (t1, d1) = Anchors[i];
            if (seconds > t1) continue;
            var (t0, d0) = Anchors[i - 1];
            return d0 + (d1 - d0) * (seconds - t0) / (t1 - t0);
        }
        return 0;
    }

    // Accuracy score A = clamp(100 - 2 E, 0, 100).
    public static double Accuracy(double errorPercent) => Grades.Clamp(100 - 2 * errorPercent);

    public static TwoHandRunScore ScoreRun(TwoHandRun run)
    {
        if (run.TimedOut || run.Seconds >= LimitSeconds) return new(run.Run, 0, 0, 0);
        double d = Duration(run.Seconds), a = Accuracy(run.ErrorPercent);
        return new(run.Run, d, a, Math.Sqrt(d * a));
    }

    // All ten outcomes are used, numbered 1 to 10 once each. Otherwise there is no result.
    public static TwoHandResult? Evaluate(IReadOnlyList<TwoHandRun> runs)
    {
        if (runs.Count != ScoredRuns) return null;
        var scores = new TwoHandRunScore[ScoredRuns];
        var byRun = new TwoHandRun[ScoredRuns];
        var seen = new bool[ScoredRuns + 1];
        int timeouts = 0;
        foreach (var run in runs)
        {
            if (run.Run < 1 || run.Run > ScoredRuns || seen[run.Run]) return null;
            if (!double.IsFinite(run.Seconds) || !double.IsFinite(run.ErrorPercent) || run.Seconds < 0 || run.ErrorPercent < 0 || run.ErrorPercent > 100) return null;
            seen[run.Run] = true;
            byRun[run.Run - 1] = run;
            scores[run.Run - 1] = ScoreRun(run);
            if (run.TimedOut) timeouts++;
        }
        var first = byRun[0];
        var last = byRun[ScoredRuns - 1];
        bool bothReached = !first.TimedOut && !last.TimedOut;
        var trainability = new TwoHandTrainability(bothReached && first.Seconds > 0 ? 100 * (first.Seconds - last.Seconds) / first.Seconds : null,
            first.ErrorPercent - last.ErrorPercent, first.Mistakes, last.Mistakes, !first.TimedOut, !last.TimedOut);
        return new TwoHandResult(scores.Average(x => x.Duration), scores.Average(x => x.Accuracy), scores.Average(x => x.Score), timeouts, scores, trainability);
    }
}

// One scored trial. Hidden is the true hidden travel time, Line the length of the selectable crossing line.
// Time is the time after the dot disappeared, Error the selected minus the actual crossing position. Both are null without a response.
public readonly record struct ZbaTrial(bool TimingOnly, double Hidden, double Line, double? Time, double? PositionError);

public sealed record ZbaResult(double T1, double T2, double D2, double Phase1, double Phase2, double Final,
    double? MedianTimeError, double? MedianPositionError, double? TimeBias, int Early, int Late, int TimeMissing, int PositionMissing);

public static class ZbaScoring
{
    public const int PhaseTrials = 24, Trials = 48;

    public static double? Median(IReadOnlyList<double> values)
    {
        if (values.Count == 0) return null;
        var sorted = values.Order().ToArray();
        int mid = sorted.Length / 2;
        return sorted.Length % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
    }

    // Time = clamp(100 x (1 - |r - h| / h), 0, 100). Needs h > 0.
    public static double? TimeScore(double time, double hidden) =>
        hidden > 0 && double.IsFinite(time) ? Grades.Clamp(100 * (1 - Math.Abs(time - hidden) / hidden)) : null;

    // Direction = clamp(100 x (1 - |x - x0| / (0.25 L)), 0, 100). Needs L > 0.
    public static double? DirectionScore(double positionError, double line) =>
        line > 0 && double.IsFinite(positionError) ? Grades.Clamp(100 * (1 - Math.Abs(positionError) / (0.25 * line))) : null;

    // Exactly 24 time only and 24 time and position trials. A missing time response gives zero time and, in phase 2, zero direction.
    // A missing position gives zero direction and keeps the time score. Invalid geometry (h or L not above 0) gives no result.
    public static ZbaResult? Evaluate(IReadOnlyList<ZbaTrial> trials)
    {
        var one = trials.Where(t => t.TimingOnly).ToArray();
        var two = trials.Where(t => !t.TimingOnly).ToArray();
        if (trials.Count != Trials || one.Length != PhaseTrials || two.Length != PhaseTrials) return null;
        var t1 = new List<double>(); var t2 = new List<double>(); var d2 = new List<double>();
        foreach (var t in one)
        {
            if (!(t.Hidden > 0)) return null;
            t1.Add(t.Time is double r ? TimeScore(r, t.Hidden) ?? 0 : 0);
        }
        foreach (var t in two)
        {
            if (!(t.Hidden > 0) || !(t.Line > 0)) return null;
            t2.Add(t.Time is double r ? TimeScore(r, t.Hidden) ?? 0 : 0);
            d2.Add(t.Time is not null && t.PositionError is double e ? DirectionScore(e, t.Line) ?? 0 : 0);
        }
        double a = t1.Average(), b = t2.Average(), c = d2.Average();
        var errors = trials.Where(t => t.Time is not null).Select(t => t.Time!.Value - t.Hidden).ToArray();
        var positions = two.Where(t => t.Time is not null && t.PositionError is not null).Select(t => Math.Abs(t.PositionError!.Value)).ToArray();
        return new ZbaResult(a, b, c, a, (b + c) / 2, (a + b + 2 * c) / 4,
            Median(errors.Select(Math.Abs).ToArray()), Median(positions), errors.Length > 0 ? errors.Average() : null,
            errors.Count(x => x < 0), errors.Count(x => x > 0), trials.Count - errors.Length, PhaseTrials - positions.Length);
    }
}

public static class CogScoring
{
    public const int Items = 200, MatchItems = 80, NonMatchItems = 120;

    // COG = 50 x (M / 80 + R / 120). Incorrect or missing answers get no credit.
    public static double? Score(int correctMatches, int correctRejections) =>
        correctMatches >= 0 && correctMatches <= MatchItems && correctRejections >= 0 && correctRejections <= NonMatchItems
            ? 50.0 * ((double)correctMatches / MatchItems + (double)correctRejections / NonMatchItems) : null;

    // Raw accuracy 100 x (M + R) / 200, reported beside the score.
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
