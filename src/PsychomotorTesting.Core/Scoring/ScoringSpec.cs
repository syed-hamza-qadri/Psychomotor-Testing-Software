namespace PsychomotorTesting.Core.Scoring;

// Scoring and Grading Developer Specification v1.3 (EL-PILOT-3.0). Direct module scoring, no reference data.
public static class ScoringSpec
{
    public const string Version = "EL-PILOT-3.0";
    public const string TestForm = "ARSL full assessment";
}

public static class Grades
{
    public static double Clamp(double value) => Math.Clamp(value, 0, 100);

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
