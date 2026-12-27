namespace PsychomotorTesting.Core.Scoring;

public enum ScoreMetric { DtNormal, DtStress, DtRecovery, SignalDPrime, TwoHandDuration, TwoHandError, ZbaMdt, ZbaMdd, CogAccuracy }

// Identity of an approved reference set. Grades are given only for an approved profile that matches
// the scoring version, the input mode and the test form of the assessment.
public sealed record ReferenceProfile(string Version, string NormGroup, string Occupation, string InputMode, string TestForm,
    string ScoringVersion, bool Approved, string ApprovedBy);

// Reference results used to turn a raw measure into a score:
// P = 100 x (reference results worse than the candidate + half of the equal ones) / N, then the anchor table.
public sealed class ReferenceData
{
    public const int MinimumResults = 30;
    private const double TieTolerance = 1e-9;
    private readonly Dictionary<ScoreMetric, double[]> _results;

    public ReferenceProfile Profile { get; }

    private ReferenceData(ReferenceProfile profile, Dictionary<ScoreMetric, double[]> results)
    {
        Profile = profile;
        _results = results;
    }

    public static ReferenceData? Create(ReferenceProfile profile, IReadOnlyDictionary<ScoreMetric, IReadOnlyList<double>> results,
        string inputMode, string testForm, out string problem)
    {
        problem = "";
        if (!profile.Approved) { problem = "The reference profile is not approved."; return null; }
        if (string.IsNullOrWhiteSpace(profile.ApprovedBy) || string.IsNullOrWhiteSpace(profile.Version) ||
            string.IsNullOrWhiteSpace(profile.NormGroup) || string.IsNullOrWhiteSpace(profile.Occupation))
        { problem = "The reference profile must name its version, norm group, occupation and approver."; return null; }
        if (!string.Equals(profile.ScoringVersion, ScoringSpec.Version, StringComparison.OrdinalIgnoreCase))
        { problem = $"The reference profile is for scoring version {profile.ScoringVersion}, not {ScoringSpec.Version}."; return null; }
        if (!string.Equals(profile.InputMode, inputMode, StringComparison.OrdinalIgnoreCase))
        { problem = $"The reference profile is for input mode {profile.InputMode}, not {inputMode}."; return null; }
        if (!string.Equals(profile.TestForm, testForm, StringComparison.OrdinalIgnoreCase))
        { problem = $"The reference profile is for test form {profile.TestForm}, not {testForm}."; return null; }
        var copy = new Dictionary<ScoreMetric, double[]>();
        foreach (var metric in Enum.GetValues<ScoreMetric>())
        {
            if (!results.TryGetValue(metric, out var list) || list.Count < MinimumResults)
            { problem = $"{metric} needs at least {MinimumResults} reference results."; return null; }
            foreach (var value in list)
                if (!double.IsFinite(value)) { problem = $"{metric} has a value that is not a number."; return null; }
            copy[metric] = list.ToArray();
        }
        return new ReferenceData(profile, copy);
    }

    public double Percentile(ScoreMetric metric, double value, bool lowerIsBetter)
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

    public double Score(ScoreMetric metric, double value, bool lowerIsBetter) =>
        Normalisation.ToScore(Percentile(metric, value, lowerIsBetter));
}
