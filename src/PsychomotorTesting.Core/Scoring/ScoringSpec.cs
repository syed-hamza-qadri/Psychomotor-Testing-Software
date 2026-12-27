namespace PsychomotorTesting.Core.Scoring;

// Scoring and Grading Developer Specification v1.1 (EL-PILOT-2.0).
public static class ScoringSpec
{
    public const string Version = "EL-PILOT-2.0";
    public const string TestForm = "ARSL full assessment";
}

// Percentile P (share of reference results that are worse than the candidate, ties count half) to score S.
public static class Normalisation
{
    private static readonly (double P, double S)[] Anchors = [(0, 0), (20, 60), (35, 70), (60, 80), (75, 85), (90, 90), (100, 100)];

    public static double ToScore(double percentile)
    {
        double p = Math.Clamp(percentile, 0, 100);
        for (int i = 1; i < Anchors.Length; i++)
        {
            var (p1, s1) = Anchors[i];
            if (p > p1) continue;
            var (p0, s0) = Anchors[i - 1];
            return s0 + (s1 - s0) * (p - p0) / (p1 - p0);
        }
        return 100;
    }
}

public static class Grades
{
    // Displayed values are rounded to 2 decimals, half up. The same rounded value is used for the grade lookup.
    public static double Round2(double value) => (double)Math.Round((decimal)value, 2, MidpointRounding.AwayFromZero);

    public static (string Grade, string Performance) Lookup(double score)
    {
        double r = Round2(score);
        return r >= 90 ? ("A+", "Excellent") :
               r >= 85 ? ("A", "Very Good") :
               r >= 80 ? ("B+", "Good") :
               r >= 70 ? ("B", "Average") :
               r >= 60 ? ("C+", "Below Average") :
               ("C", "Poor");
    }
}
