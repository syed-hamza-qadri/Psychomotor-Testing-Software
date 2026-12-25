namespace PsychomotorTesting.Core.Scoring;

public sealed record OverallResult(double Index, string Grade, string Performance);

public static class OverallScoring
{
    public const int ModuleCount = 5;

    // Equal weights. The five scores are the normalised module scores in the order
    // Determination, Signal Detection, Two Hand, Time and Movement, Cognitrone (each 0 to 100).
    // A missing or invalid module gives no result, never a partial grade.
    public static OverallResult? Combine(IReadOnlyList<double?> moduleScores)
    {
        if (moduleScores.Count != ModuleCount) return null;
        double sum = 0;
        foreach (var score in moduleScores)
        {
            if (score is null || !double.IsFinite(score.Value) || score.Value < 0 || score.Value > 100) return null;
            sum += score.Value;
        }
        // Rounded once to two decimals before the grade is looked up.
        double index = Math.Round(sum / ModuleCount, 2, MidpointRounding.AwayFromZero);
        var (grade, performance) = Lookup(index);
        return new OverallResult(index, grade, performance);
    }

    public static (string Grade, string Performance) Lookup(double index) =>
        index >= 90 ? ("A+", "Excellent") :
        index >= 85 ? ("A", "Very Good") :
        index >= 80 ? ("B+", "Good") :
        index >= 70 ? ("B", "Average") :
        index >= 60 ? ("C+", "Below Average") :
        ("C", "Poor");
}
