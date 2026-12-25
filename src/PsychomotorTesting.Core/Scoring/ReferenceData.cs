namespace PsychomotorTesting.Core.Scoring;

public enum ScoreMetric { DtAccuracy, SignalDPrime, TwoHandDuration, TwoHandError, ZbaMdt, ZbaMdd, CogAccuracy }

// Reference results used to turn a raw measure into a 0 to 100 score (empirical reference midrank):
// the percentage of reference results that are worse than the candidate, plus half of the ties.
// No validated reference data is installed with the software, so without a data file there is no combined score.
public sealed class ReferenceData
{
    // Smallest number of reference results per measure. This is a safety limit chosen by us, not by the client document.
    public const int MinimumResults = 30;
    private const double TieTolerance = 1e-9;
    private readonly Dictionary<ScoreMetric, double[]> _results;

    public string Version { get; }

    private ReferenceData(string version, Dictionary<ScoreMetric, double[]> results)
    {
        Version = version;
        _results = results;
    }

    public static ReferenceData? Create(string version, IReadOnlyDictionary<ScoreMetric, IReadOnlyList<double>> results, out string problem)
    {
        problem = "";
        var copy = new Dictionary<ScoreMetric, double[]>();
        foreach (var metric in Enum.GetValues<ScoreMetric>())
        {
            if (!results.TryGetValue(metric, out var list) || list.Count < MinimumResults)
            { problem = $"{metric} needs at least {MinimumResults} reference results."; return null; }
            foreach (var value in list)
                if (!double.IsFinite(value)) { problem = $"{metric} has a value that is not a number."; return null; }
            copy[metric] = list.ToArray();
        }
        return new ReferenceData(string.IsNullOrWhiteSpace(version) ? "unnamed" : version.Trim(), copy);
    }

    public double Midrank(ScoreMetric metric, double value, bool lowerIsBetter)
    {
        var results = _results[metric];
        double worse = 0, ties = 0;
        foreach (var other in results)
        {
            if (Math.Abs(other - value) <= TieTolerance) ties++;
            else if (lowerIsBetter ? other > value : other < value) worse++;
        }
        return 100.0 * (worse + 0.5 * ties) / results.Length;
    }
}

public sealed record ModuleMeasures(double? DtAccuracy, double? SignalDPrime, double? TwoHandDuration, double? TwoHandError,
    double? ZbaMdt, double? ZbaMdd, double? CogAccuracy);

public static class NormalisedScoring
{
    // Module scores in the order Determination, Signal Detection, Two Hand, Time and Movement, Cognitrone.
    // Two Hand and Time and Movement use the average of their two measures (equal weight inside the module).
    // Lower is better for duration, error and the Time and Movement deviations.
    public static double?[] ModuleScores(ReferenceData reference, ModuleMeasures m) =>
    [
        m.DtAccuracy is double dt ? reference.Midrank(ScoreMetric.DtAccuracy, dt, false) : null,
        m.SignalDPrime is double dp ? reference.Midrank(ScoreMetric.SignalDPrime, dp, false) : null,
        m.TwoHandDuration is double d && m.TwoHandError is double e
            ? (reference.Midrank(ScoreMetric.TwoHandDuration, d, true) + reference.Midrank(ScoreMetric.TwoHandError, e, true)) / 2 : null,
        m.ZbaMdt is double t && m.ZbaMdd is double p
            ? (reference.Midrank(ScoreMetric.ZbaMdt, t, true) + reference.Midrank(ScoreMetric.ZbaMdd, p, true)) / 2 : null,
        m.CogAccuracy is double c ? reference.Midrank(ScoreMetric.CogAccuracy, c, false) : null,
    ];
}
